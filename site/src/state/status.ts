import { pairOwners } from '../editorconfig/conflicts.ts';
import { hasLevels, type Language } from '../languages/language.ts';

import {
	effectiveState,
	isOptionChanged,
	isReporting,
	listItems,
	markupEnabled,
	replacedBy,
	resetsAnalyzer,
	ruleStateIn,
	settingOf,
	type Config,
} from './config.ts';
import { enabledNote } from './levels.ts';
import { isStylelintRule, optionId, type Option, type Rule, type SiteCatalog, type Snippet } from './model.ts';

export interface RuleStatus {
	text: string;
	line: string | null;
	off: boolean;
}

/** What the status box says of a core rule of Stylelint, which follows no level and is on until the `stylelint.config.mjs` turns it off. */
function stylelintSentence(reporting: boolean, config: Config): string {
	if (reporting) {
		return 'On: stylelint-config-stanza sets it, and Stylelint reports it as an error. No level of JS Stanza changes it.';
	}

	const unwritten = config.stylelintConfig ? '' : ' Tick Stylelint config to write that file.';

	return `Off: the stylelint.config.mjs sets it to null, so Stylelint reports nothing.${unwritten}`;
}

/** What a rule's status box says: the sentence, the line the configuration writes for it, and whether it reports nothing. */
export function ruleStatus(language: Language, catalog: SiteCatalog, rule: Rule<Snippet>, config: Config): RuleStatus {
	const setting = settingOf(config, rule);
	const effective = effectiveState(rule, config);
	const line = language.ruleLines(catalog, rule, config).join('\n') || null;

	if (isStylelintRule(rule)) {
		return { text: stylelintSentence(isReporting(effective), config), line, off: !isReporting(effective) };
	}

	if (rule.csharp?.readByMarkup && (language.id === 'markup' || config.imported?.[rule.id] || rule.opposite)) {
		const pair = rule.opposite && catalog.pairs.find((candidate) => candidate.first === rule.id || candidate.second === rule.id);
		const opposite = pair && catalog.rules.find((candidate) => candidate.id === rule.opposite);
		const owners = pair && opposite ? pairOwners(pair, rule, opposite, config) : {};
		const applies = rule.csharp.markupOnByDefault;
		const enabled = owners.analyzer ? owners.analyzer === rule.id : isReporting(effective);

		const analyzer = owners.analyzer
			? `${owners.analyzer} owns the construct in the analyzer.`
			: enabled
				? `${language.stateLabels[effective]} in the analyzer.`
				: 'Off in the analyzer.';

		if (owners.markup) {
			const active = owners.markup === rule.id;
			return { text: `${analyzer} ${owners.markup} owns the construct in stanza-markup.`, line, off: !enabled && !active };
		}

		if (config.markupSection && !markupEnabled(config)) {
			const outside = config.markupExtensions && applies;
			const note = outside ? ' It still applies the rule to other extensions.' : '';

			return { text: `${analyzer} stanza-markup skips the files in the markup section.${note}`, line, off: !enabled && !outside };
		}

		const active = config.markupSection && isReporting(ruleStateIn(rule, config, 'markup'));

		if (language.id === 'csharp' && config.markupSection && active !== enabled) {
			const tool = active ? 'enables this rule' : 'leaves this rule off';
			return { text: `${analyzer} The markup section ${tool} for documentation reprints.`, line, off: false };
		}

		if (config.markupSection && active !== enabled) {
			const tool = active ? 'stanza-markup still applies the rule' : 'stanza-markup leaves the rule off';
			return { text: `${analyzer} ${tool} in the imported section.`, line, off: false };
		}

		if (owners.analyzer) {
			return { text: analyzer, line, off: !enabled && !active };
		}

		if (language.id === 'markup' && applies !== enabled && (!config.markupSection || config.markupExtensions)) {
			const scope = config.markupSection ? 'outside the imported extensions' : 'because Markup section is off';
			const tool = applies ? 'stanza-markup still applies the rule' : 'stanza-markup leaves the rule off';

			return { text: `${analyzer} ${tool} ${scope}.`, line, off: !enabled && !applies };
		}
	}

	if (language.id === 'csharp' && resetsAnalyzer(config, rule.id)) {
		const analyzer = `${language.stateLabels[effective]} in the analyzer.`;
		return { text: `${analyzer} The default line restores the rule's shipped setting.`, line, off: !isReporting(effective) };
	}

	const opposite = replacedBy(rule, config);

	const markupNote =
		rule.csharp?.markupOnByDefault && setting === 'default' && opposite === null ? ' stanza-markup applies it unless a file disables it.' : '';

	const formatterNote = rule.csharp?.undoneByCSharpier ? ' CSharpier undoes the layout this rule writes.' : '';
	const lead = isReporting(effective) ? `${language.stateLabels[effective]}. ` : '';

	const reportOnly =
		language.id === 'python' &&
		isReporting(effective) &&
		listItems(config.options['report-only'] ?? '').some((item) => item.toUpperCase() === rule.id || item.toLowerCase() === rule.title);

	const sentence = reportOnly
		? 'stanza-py reports what the rule finds. Because report-only lists it, fix leaves it unchanged.'
		: ((opposite !== null && effective === 'off' ? language.replacedText?.(opposite) : undefined) ?? language.statusText[effective]);

	const levelNote = hasLevels(language) ? enabledNote(rule, config.formatter, config.options['last-word']) : '';

	return {
		text: `${lead}${sentence}${levelNote}${markupNote}${formatterNote}`,
		line,
		off: !isReporting(effective),
	};
}

/** What the status box says of the value the form holds for the option. */
export function statusSentence(option: Option<Snippet>, config: Config, line: string | null): string {
	const imported = config.imported?.[option.key];

	if (imported && line !== null) {
		const scope =
			!config.markupSection || imported.section === 'analyzer'
				? 'the C# section'
				: imported.section === 'both'
					? 'both sections'
					: 'the markup section';

		return `The file sets this value in ${scope}.`;
	}

	const stands = line === null ? 'no line is written' : 'Every setting is on, so it is written';

	if (config.options[optionId(option)] === undefined) {
		return `Left at its default; ${stands}.`;
	}

	return isOptionChanged(option, config) ? 'Set to a value other than the default.' : `Set to the default value; ${stands}.`;
}
