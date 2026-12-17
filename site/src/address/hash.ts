import { hasEditorConfigTools, hasLevels, hasStylelintConfig, ruleSettingsOf, type Language } from '../languages/language.ts';
import { applyImportedOption, applyImportedRule, checkOption, emptyConfig, readsOption, severities, type Config } from '../state/config.ts';
import { defaultFormatter, defaultLevel, formatters, levels } from '../state/levels.ts';
import { optionId, type Catalog, type Severity } from '../state/model.ts';
import { firstSelection, selectionOf, type Selection } from '../state/selection.ts';
import { defaultThreshold, opening, reachableView, surveyViews, type AppState, type SurveyView } from '../state/store.ts';

const letters: Record<Severity, string> = {
	error: 'e',
	warning: 'w',
	suggestion: 's',
	silent: 'i',
	none: 'n',
};

const bySeverity = new Map<string, Severity>(severities.map((severity) => [letters[severity], severity]));

export interface HashState {
	config: Config;
	selection: Selection | null;

	/** The survey screen in view; a missing view is the form. */
	view?: SurveyView;
}

/** The key that names the survey screen, which only a page with a survey writes. */
const viewKey = 'survey';

/** Writes the configuration as a hash such as `ZA0018=w&stanza_max_line_length=120`, which a link can carry. */
export function encodeHash<S>(catalog: Catalog<S>, state: HashState, language: Language): string {
	const params = new URLSearchParams();

	for (const rule of catalog.rules) {
		const severity = state.config.rules[rule.id];

		if (severity) {
			params.set(rule.id, letters[severity]);
		}
	}

	for (const option of catalog.options) {
		const value = state.config.options[optionId(option)];

		if (value !== undefined) {
			params.set(optionId(option), value);
		}
	}

	// The hash writes `everySetting` as the short key `all`, which keeps a link short.
	if (hasEditorConfigTools(language) && state.config.everySetting) {
		params.set('all', '1');
	}

	if (hasEditorConfigTools(language) && !state.config.markupSection) {
		params.set('markup', '0');
	}

	if (hasEditorConfigTools(language) && state.config.markupExtensions) {
		params.set('extensions', state.config.markupExtensions.join(','));
	}

	if (hasEditorConfigTools(language)) {
		for (const [id, { section, value }] of Object.entries(state.config.imported ?? {})) {
			// A markup literal can coincide with the picker temporarily. Keep it distinct from a line that follows the picker.
			const fixed = section === 'markup' && hasLevels(language) && value === state.config.severity && catalog.rules.some((rule) => rule.id === id);
			params.set(`${section}.${id}`, fixed ? `fixed-${value}` : (state.config.rules[id] ?? value ?? 'level'));
		}
	}

	// The JS page writes the `stylelint.config.mjs` as `css`, a key no rule or option of it takes.
	if (hasStylelintConfig(language) && state.config.stylelintConfig) {
		params.set('css', '1');
	}

	if (hasLevels(language) && state.config.level !== defaultLevel) {
		params.set('level', state.config.level);
	}

	if (language.formatterPicker && state.config.formatter !== defaultFormatter) {
		params.set('formatter', state.config.formatter);
	}

	if (state.config.severity !== language.defaultSeverity) {
		params.set('severity', state.config.severity);
	}

	if (state.selection) {
		params.set('sel', state.selection.id);
	}

	if (language.survey !== undefined && state.view !== undefined && state.view !== 'form') {
		params.set(viewKey, state.view);
	}

	return params.toString();
}

/** The hash without the survey screen, which is what the form alone is written as. */
export function withoutView(hash: string): string {
	const params = new URLSearchParams(hash.replace(/^#/, ''));

	params.delete(viewKey);

	return params.toString();
}

/** Reads a hash back; a key the catalog does not know and a value its page does not allow are dropped. */
export function decodeHash<S>(catalog: Catalog<S>, hash: string, language: Language): HashState {
	const params = new URLSearchParams(hash.replace(/^#/, ''));
	const config = emptyConfig(language.defaultSeverity, hasLevels(language) ? defaultLevel : 'none');

	for (const rule of catalog.rules) {
		const severity = bySeverity.get(params.get(rule.id) ?? '');

		if (severity && ruleSettingsOf(language, rule).includes(severity)) {
			config.rules[rule.id] = severity;
		}
	}

	for (const option of catalog.options) {
		const raw = params.get(optionId(option));
		const checked = raw === null ? null : checkOption(option, raw);

		if (checked?.ok && checked.value !== null) {
			config.options[optionId(option)] = checked.value;
		}
	}

	config.everySetting = hasEditorConfigTools(language) && params.get('all') === '1';
	config.markupSection = !hasEditorConfigTools(language) || params.get('markup') !== '0';

	if (hasEditorConfigTools(language) && params.has('extensions')) {
		const requested = new Set(params.get('extensions')!.split(','));
		const extensions = catalog.markupExtensions.filter((extension) => requested.has(extension));

		if (extensions.length) {
			config.markupExtensions = extensions;
		} else {
			config.markupSection = false;
		}
	}

	config.stylelintConfig = hasStylelintConfig(language) && params.get('css') === '1';
	config.level = hasLevels(language) ? (levels.find((level) => level === params.get('level')) ?? defaultLevel) : 'none';
	config.severity = language.severities.find((severity) => severity === params.get('severity')) ?? language.defaultSeverity;

	config.formatter = language.formatterPicker
		? (formatters.find((formatter) => formatter === params.get('formatter')) ?? defaultFormatter)
		: defaultFormatter;

	if (hasEditorConfigTools(language)) {
		for (const [key, raw] of params) {
			const [section, id, extra] = key.split('.');

			if (!id || extra !== undefined || (section !== 'analyzer' && section !== 'markup' && section !== 'both')) {
				continue;
			}

			const rule = catalog.rules.find((candidate) => candidate.id === id && (section === 'analyzer' || candidate.csharp?.readByMarkup));
			const option = catalog.options.find((candidate) => candidate.key === id && (section === 'analyzer' || readsOption(candidate, 'markup')));

			// A scoped assignment wins over a contradictory row in a hand-edited link.
			if (rule && raw === 'level' && rule.level !== 'no-level') {
				delete config.rules[id];
				(config.imported ??= {})[id] = { section };
			} else if (rule) {
				const fixed = section === 'markup' ? language.severities.find((severity) => raw === `fixed-${severity}`) : undefined;
				const value = fixed ?? (raw === 'default' ? raw : severities.find((severity) => severity === raw));

				if (value) {
					applyImportedRule(config, rule, section, value, fixed ? 'literal' : config.rules[id] === value ? 'explicit' : 'infer');
				}
			} else if (option) {
				const checked = checkOption(option, raw);

				if (checked.ok && checked.value !== null) {
					applyImportedOption(config, option, section, checked.value);
				}
			}
		}
	}

	const selected = params.get('sel') ?? '';
	const named = params.get(viewKey);
	const view = language.survey === undefined ? undefined : surveyViews.find((candidate) => candidate === named && candidate !== 'form');

	return { config, selection: selectionOf(catalog, selected), ...(view === undefined ? {} : { view }) };
}

/**
 * The state a page opens in: the form and the selection the hash names, or the first rule, with no filter.
 * A link from the analyzer readme names only its rule, so the rule shows in the list and the preview whether or not the level enables it.
 */
export function openingState<S>(catalog: Catalog<S>, hash: string, language: Language): AppState {
	const fromHash = decodeHash(catalog, hash, language);

	return {
		config: fromHash.config,
		selection: fromHash.selection ?? firstSelection(catalog, 'rule'),
		query: '',
		changedOnly: false,
		variant: 0,

		// No survey is loaded on a fresh page, so a screen that reads one opens at the screen that loads it.
		view: reachableView(fromHash.view ?? 'form', false),
		survey: null,
		threshold: defaultThreshold,
	};
}

/**
 * The change a hash the visitor typed makes to the state; a selection it names opens on its first variant, in view under the filters.
 * A hash that differs from the current form by its survey screen alone changes the screen and nothing else.
 */
export function patchFromHash<S>(catalog: Catalog<S>, hash: string, language: Language, current?: AppState): Partial<AppState> {
	const next = decodeHash(catalog, hash, language);
	const view = reachableView(next.view ?? 'form', (current?.survey ?? null) !== null);

	if (current !== undefined && withoutView(hash) === withoutView(encodeHash(catalog, current, language))) {
		return { view };
	}

	return next.selection ? { config: next.config, view, ...opening(catalog, next.config, next.selection) } : { config: next.config, view };
}
