import { isElementName } from './element-name.ts';
import {
	addsPresetFile,
	defaultFormatter,
	defaultLevel,
	defaultPackageSeverity,
	enabledAt,
	type Formatter,
	type Level,
	type PackageSeverity,
} from './levels.ts';
import { audienceOf, isStylelintRule, optionId, wordsOf, type Catalog, type Option, type Rule, type RuleSetting, type Severity } from './model.ts';

/** The selected preset, formatter and severity, with explicit rule and option choices. */
export interface Config {
	/** The `StanzaLevel` the project sets: the rules the form starts from. */
	level: Level;

	/** The `StanzaFormatter` the project sets; `csharpier` also hides the rules CSharpier undoes and warns about one that is enabled. */
	formatter: Formatter;

	/** The `StanzaSeverity` the project sets: the severity of the rules the level enables. */
	severity: PackageSeverity;

	/** Explicit rule settings, including both halves of a pair when a file or the rule list sets both. */
	rules: Record<string, Severity>;

	/** The options the visitor set, by `optionId`. */
	options: Record<string, string>;

	/** Write every setting, the ones at their default included. */
	everySetting: boolean;

	/** Write the section that `stanza-markup` reads. */
	markupSection: boolean;

	/** The extensions an imported section covers, absent for the full set of profiles. */
	markupExtensions?: string[];

	/** An imported rule takes its severity from the row or the level. A literal keeps a reset or a default that can override a parent file. */
	imported?: Record<string, { section: Context | 'both'; value?: string }>;

	/** Write the `stylelint.config.mjs` of the JS page, which turns off the core rules of Stylelint that the form turns off. */
	stylelintConfig: boolean;
}

export const severities: readonly Severity[] = ['error', 'warning', 'suggestion', 'silent', 'none'];

/** The configuration that follows the pickers' defaults; a language whose severity default differs from the C# one passes its own, and a language with no levels the none level. */
export function emptyConfig(severity: PackageSeverity = defaultPackageSeverity, level: Level = defaultLevel): Config {
	return {
		level,
		formatter: defaultFormatter,
		severity,
		rules: {},
		options: {},
		everySetting: false,
		markupSection: true,
		stylelintConfig: false,
	};
}

/** What the visitor set for the rule, or `default` for a rule left to the level. */
export function settingOf(config: Config, rule: { id: string }): RuleSetting {
	return config.rules[rule.id] ?? (config.imported?.[rule.id]?.value === 'none' ? 'none' : 'default');
}

/**
 * Whether the rule page hides the rule from a user who runs CSharpier.
 * A rule the configuration sets stays in view, so the visitor can see what the page writes and change it.
 */
export function hiddenByCSharpier<S>(rule: Rule<S>, config: Config): boolean {
	return (
		config.formatter === 'csharpier' &&
		rule.csharp?.undoneByCSharpier === true &&
		settingOf(config, rule) === 'default' &&
		!resetsAnalyzer(config, rule.id)
	);
}

export type EffectiveState = Severity | 'off';

/** Whether a rule in this state reports: neither the level leaves it off nor a line of `none` disables it. */
export function isReporting(state: EffectiveState): boolean {
	return state !== 'off' && state !== 'none';
}

/** The tool whose section of an `.editorconfig` a line goes under. */
export type Context = 'analyzer' | 'markup';

const contexts: readonly Context[] = ['analyzer', 'markup'];

/** Whether the tool for the context reads the rule: the analyzer reads each one, `stanza-markup` the ones it declares. */
function readsRule<S>(rule: Rule<S>, context: Context): boolean {
	return context === 'analyzer' || rule.csharp?.readByMarkup === true;
}

/** The severity `stanza-markup` applies to a rule with no line, or `off`. */
function toolDefault<S>(rule: Rule<S>): EffectiveState {
	return rule.csharp?.markupOnByDefault ? rule.tier : 'off';
}

/**
 * Whether two states are the same for the tool of the context.
 * `none` and `off` both report nothing, so a comparison does not tell them apart.
 * `stanza-markup` applies any severity but `none` alike, so for it only on and off differ.
 */
function sameIn(a: EffectiveState, b: EffectiveState, context: Context): boolean {
	const first = a === 'none' ? 'off' : a;
	const second = b === 'none' ? 'off' : b;

	return context === 'markup' ? (first === 'off') === (second === 'off') : first === second;
}

/**
 * The opposite that takes a rule out of what is applied without a line, or `null`.
 * Where the tool replaces a half of a pair, a rule the level enables is off once the form enables its opposite.
 * A markup rule that `stanza-markup` applies by default is off in the same way while the form leaves it alone,
 * so the file holds the half the visitor chose and not both.
 */
export function replacedBy<S>(rule: Rule<S>, config: Config, context: Context = 'analyzer'): string | null {
	// The analyzer has no implicit markup rules. Only the markup section can replace a default in stanza-markup.
	const named = rule.opposite && (context === 'analyzer' || inSection(config, rule.opposite, context)) ? config.rules[rule.opposite] : undefined;

	if (named === undefined || !isReporting(named)) {
		return null;
	}

	if (rule.csharp === undefined) {
		return enabledAt(rule, config.level, config.formatter, config.options['last-word']) ? rule.opposite! : null;
	}

	const set = inSection(config, rule.id, context) && config.rules[rule.id] !== undefined;

	return rule.level === 'no-level' && rule.csharp.markupOnByDefault && !set ? rule.opposite! : null;
}

/**
 * What the package applies to the rule when no line sets it: the level at the picked severity, apart from a half the form's other half replaces.
 * A configuration check is outside the levels, so it keeps its own tier whatever severity is picked.
 */
function packageState<S>(rule: Rule<S>, config: Config): EffectiveState {
	if (!enabledAt(rule, config.level, config.formatter, config.options['last-word']) || replacedBy(rule, config) !== null) {
		return 'off';
	}

	return rule.level === 'always' ? rule.tier : config.severity;
}

/**
 * What a tool applies to the rule when the form sets nothing for it: what the pickers give.
 * The analyzer takes the level at the picked severity, apart from a half the form's other half replaces.
 * `stanza-markup` never reads the level, so a level can only add rules to it; a rule it applies by default stays on.
 * A markup rule has no level, so the page treats it alike for both tools and gives the tool's default: the page writes the line the analyzer needs.
 * That default is off once the form enables the other half of the rule's pair.
 */
export function levelState<S>(rule: Rule<S>, config: Config, context: Context = 'analyzer'): EffectiveState {
	if (enabledAt(rule, config.level, config.formatter, config.options['last-word'])) {
		return packageState(rule, config);
	}

	if (context !== 'markup' && rule.level !== 'no-level') {
		return 'off';
	}

	return replacedBy(rule, config, context) === null ? toolDefault(rule) : 'off';
}

function inSection(config: Config, id: string, context: Context): boolean {
	const section = config.imported?.[id]?.section;
	return section === undefined || section === 'both' || section === context;
}

export function markupEnabled(config: Config): boolean {
	return config.markupSection && (!inSection(config, 'stanza_markup_enabled', 'markup') || config.options.stanza_markup_enabled !== 'false');
}

/** Retain a literal only where neither the row nor the picked level supplies it. */
export function applyImportedRule<S>(
	config: Config,
	rule: Rule<S>,
	section: Context | 'both',
	value: RuleSetting,
	source: 'explicit' | 'literal' | 'infer',
): void {
	if (value === 'default') {
		delete config.rules[rule.id];
	} else {
		config.rules[rule.id] = value;

		// A pair choice or an explicit row in a link stays explicit even when the picker gives the same severity.
		const matches = (context: Context) => sameIn(value, levelState(rule, config, context), context);

		if (source !== 'explicit' && (section === 'both' ? contexts.every(matches) : matches(section))) {
			delete config.rules[rule.id];
		}
	}

	const followsLevel = source !== 'literal' && rule.level !== 'no-level' && value === packageState(rule, config);
	(config.imported ??= {})[rule.id] = config.rules[rule.id] || followsLevel ? { section } : { section, value };
}

/** A tree reset selects the descriptor's shipped setting even when a global preset enables the rule. */
export function resetsAnalyzer(config: Config, id: string): boolean {
	return config.imported?.[id]?.value === 'default' && inSection(config, id, 'analyzer');
}

/** What a tool applies to the rule once the form's own setting, if any, is in. */
export function ruleStateIn<S>(rule: Rule<S>, config: Config, context: Context): EffectiveState {
	if (context === 'analyzer' && resetsAnalyzer(config, rule.id)) {
		return rule.onByDefault ? rule.tier : 'off';
	}

	const literal = config.imported?.[rule.id]?.value;

	if (!inSection(config, rule.id, context) || literal === 'default') {
		if (context === 'analyzer') {
			return packageState(rule, config);
		}

		return replacedBy(rule, config, context) === null ? toolDefault(rule) : 'off';
	}

	const setting = config.rules[rule.id] ?? (literal && severities.find((severity) => severity === literal));
	return setting || levelState(rule, config, context);
}

/** The severity the analyzer reports at, `off` when the level leaves the rule off and nothing enables it, or `none` when a line disables it. */
export function effectiveState<S>(rule: Rule<S>, config: Config): EffectiveState {
	return ruleStateIn(rule, config, 'analyzer');
}

/** Whether a tool needs an override or an explicit pair choice instead of following the pickers. */
export function isRuleChanged<S>(rule: Rule<S>, config: Config): boolean {
	return contexts.some((context) => isRuleChangedIn(rule, config, context));
}

/** Whether the tool needs this override or explicit pair choice. */
export function isRuleChangedIn<S>(rule: Rule<S>, config: Config, context: Context): boolean {
	if (!readsRule(rule, context) || !inSection(config, rule.id, context)) {
		return false;
	}

	// A child file can reset or suppress a parent warning even when the level leaves the rule off.
	if (context === 'analyzer' && config.imported?.[rule.id]) {
		// Every setting already writes none for a rule the package ships on and the level leaves off.
		const suppression = settingOf(config, rule) === 'none' && !(config.everySetting && rule.onByDefault);

		if (resetsAnalyzer(config, rule.id) || suppression) {
			return true;
		}
	}

	return (
		config.rules[rule.id] !== undefined &&
		(hasExplicitPairSetting(rule, config) || !sameIn(ruleStateIn(rule, config, context), levelState(rule, config, context), context))
	);
}

/**
 * The severity that differs from the tool's default, before accounting for imported lines.
 * Explicit pair choices retain both lines; otherwise the analyzer needs only differences from the package and enabled markup rules.
 * `stanza-markup` reads only the file, so its section holds whatever differs from the tool's own default, the rules of the level included.
 */
export function ruleDeltaIn<S>(rule: Rule<S>, config: Config, context: Context): Severity | null {
	if (!readsRule(rule, context) || !inSection(config, rule.id, context)) {
		return null;
	}

	if (hasExplicitPairSetting(rule, config)) {
		return config.rules[rule.id]!;
	}

	const state = ruleStateIn(rule, config, context);
	const reference = context === 'analyzer' ? packageState(rule, config) : toolDefault(rule);

	if (sameIn(state, reference, context)) {
		return null;
	}

	return state === 'off' ? 'none' : state;
}

/** Whether both halves of the rule's pair are set explicitly, so both lines are written and read back. */
export function hasExplicitPairSetting(rule: { id: string; opposite?: string }, config: Config): boolean {
	return rule.opposite !== undefined && config.rules[rule.id] !== undefined && config.rules[rule.opposite] !== undefined;
}

/** The assignment a section writes, excluding comments. A scoped line can override an inherited value even when it matches the default. */
export function ruleAssignmentIn<S>(rule: Rule<S>, config: Config, context: Context): RuleSetting | null {
	if (!readsRule(rule, context) || !inSection(config, rule.id, context)) {
		return null;
	}

	const imported = config.imported?.[rule.id];
	const state = ruleStateIn(rule, config, context);

	if (imported?.value === 'default') {
		return 'default';
	}

	if (imported && state !== 'off') {
		return state;
	}

	// An imported markup choice replaces the tool default on its own. A new suppression would also override a parent file.
	if (context === 'markup' && state === 'off' && rule.opposite && config.imported?.[rule.opposite]?.section === 'markup') {
		return null;
	}

	// Without a markup section the analyzer line is the only record of disabling a rule the form starts with on.
	if (!config.markupSection && rule.level === 'no-level' && rule.csharp?.markupOnByDefault && state === 'none') {
		return 'none';
	}

	if (!config.everySetting) {
		return ruleDeltaIn(rule, config, context);
	}

	const onByDefault = context === 'markup' ? rule.csharp?.markupOnByDefault : rule.onByDefault;
	return state === 'off' ? (onByDefault ? 'none' : null) : state;
}

export function isEnabledByLine<S>(rule: Rule<S>, config: Config, context: Context): boolean {
	const assignment = ruleAssignmentIn(rule, config, context);
	return assignment !== null && assignment !== 'default' && isReporting(assignment);
}

/** Whether a tree line or a preset file enables the rule for the analyzer. */
export function isEnabledByFile<S>(rule: Rule<S>, config: Config): boolean {
	return (
		!resetsAnalyzer(config, rule.id) &&
		(isEnabledByLine(rule, config, 'analyzer') || (isReporting(effectiveState(rule, config)) && addsPresetFile(config.level, config.severity)))
	);
}

/** The value of a list option that holds an explicit empty list, which differs from no value at all: the tool's own default list stays. */
export const emptyList = '[]';

/** Whether a list option writes an empty list as `[]`, as JS and TOML do; the C# readers have no such value, and `none` is theirs. */
export function takesEmptyList<S>(option: Option<S>): boolean {
	return option.kind === 'list' && option.csharp === undefined;
}

/** A comma keeps a lone name from clearing the list or resetting the key in an .editorconfig. */
export function csharpListValue(items: readonly string[]): string {
	const value = items.join(', ');
	return /^(?:none|unset)$/i.test(value) ? `${value},` : value;
}

/** The .NET checks read UTF-16 units, so a surrogate pair cannot be a letter in a root or word. */
function listProblem(key: string, items: readonly string[]): string | null {
	switch (key) {
		case 'stanza_assertion_roots':
		case 'stanza_guard_roots':
		case 'stanza_receiver_roots':
			return items.every(
				(item) =>
					(key === 'stanza_receiver_roots' && item === '*') ||
					(!/[\uD800-\uDFFF]/.test(item) && /^[_\p{L}\p{Nl}][\p{L}\p{Nl}\p{Mn}\p{Mc}\p{Nd}\p{Pc}\p{Cf}]*$/u.test(item)),
			)
				? null
				: 'Use single names separated by commas.';

		case 'stanza_format_report_only':
			return items.every((item) => /^[A-Za-z][A-Za-z_]*[0-9]+$/.test(item)) ? null : 'Use diagnostic IDs such as ZA0206 or CA1822.';

		case 'stanza_doc_lowercase_words':
			return items.every(canKeepLowercase) ? null : 'Use words that start with a lowercase letter and contain only letters, digits and underscores.';

		case 'stanza_markup_separated_elements':
			return items.every(isElementName) ? null : 'Use element names such as Separator or ui:Separator.';

		default:
			return null;
	}
}

/** Invariant casing leaves the dotless i alone and uses the single titlecase form where Greek capitals expand. */
function canKeepLowercase(word: string): boolean {
	const first = word[0]!;
	const upper = first.toUpperCase();
	const hasCapital = (upper.length === 1 && upper !== first && first !== '\u0131') || /\p{Lt}/iu.test(first);

	return hasCapital && !/[\uD800-\uDFFF]/.test(word) && /^\p{Ll}[\p{L}\p{Nd}_]*$/u.test(word);
}

/** Only horizontal space can pad a value on one line. A byte order mark inside a file belongs to the value. */
export function trimHorizontal(text: string): string {
	const first = text.search(/[^\t\p{Zs}]/u);

	if (first < 0) {
		return '';
	}

	let end = text.length;

	while (end > first && /[\t\p{Zs}]/u.test(text[end - 1]!)) {
		end--;
	}

	return text.slice(first, end);
}

export type OptionCheck = { ok: true; value: string | null } | { ok: false; reason: string };

/**
 * Checks what was typed for an option against the values its page allows; empty input leaves the option at its default.
 * A list in JS or TOML also takes `[]`, an explicit empty list, which is a value of its own.
 */
export function checkOption<S>(option: Option<S>, raw: string): OptionCheck {
	const csharpList = option.kind === 'list' && option.csharp !== undefined;
	const value = csharpList ? trimHorizontal(raw) : raw.trim();

	if (value === '') {
		return { ok: true, value: null };
	}

	// Trim each C# list entry before checking for controls so a tab beside a comma never reaches the writer.
	const entries = csharpList
		? option.key === 'stanza_format_report_only'
			? value.split(/[, \t]/)
			: value.split(',').map(trimHorizontal)
		: undefined;

	const control = /[\p{Cc}\p{Zl}\p{Zp}]/u;

	if (entries ? entries.some((item) => control.test(item)) : control.test(value)) {
		return { ok: false, reason: 'A value cannot hold a control character or a line break.' };
	}

	if (option.csharp !== undefined && /[#;]/u.test(value)) {
		return { ok: false, reason: 'An .editorconfig value cannot hold "#" or ";".' };
	}

	if (takesEmptyList(option) && value.startsWith('[') && value.endsWith(']') && value.slice(1, -1).trim() === '') {
		return { ok: true, value: emptyList };
	}

	switch (option.kind) {
		case 'enum':
			return option.choices.includes(value) ? { ok: true, value } : { ok: false, reason: `Use ${option.choices.join(', ')}.` };

		case 'number': {
			const accepted = wordsOf(option);

			if (accepted.includes(value)) {
				return { ok: true, value };
			}

			const words = accepted.length > 0 ? ` or ${accepted.join(', ')}` : '';

			if (!/^\d+$/.test(value)) {
				return { ok: false, reason: `Use a whole number from ${option.min} to ${option.max}${words}.` };
			}

			const number = Number(value);

			return number >= (option.min ?? 0) && number <= (option.max ?? Number.MAX_SAFE_INTEGER)
				? { ok: true, value: String(number) }
				: { ok: false, reason: `Use a whole number from ${option.min} to ${option.max}${words}.` };
		}

		case 'list': {
			if (option.csharp && /^(?:none|unset)$/i.test(value)) {
				return { ok: true, value: value.toLowerCase() };
			}

			const parts = entries ?? value.split(',').map((item) => item.trim());

			if (
				option.receiverNames &&
				value !== '*' &&
				parts.some((item) => item === '_' || !/^[\p{Alphabetic}_][\p{Alphabetic}\p{Number}_]*$/u.test(item))
			) {
				return { ok: false, reason: 'Use receiver names separated by commas, or * alone.' };
			}

			const items = parts.filter((item) => item !== '');
			const problem = option.csharp ? listProblem(option.key, items) : null;

			if (problem !== null) {
				return { ok: false, reason: problem };
			}

			if (option.key === 'receiver-roots' && !option.receiverNames && items.some((item) => item === 'self.' || item === 'cls.')) {
				return { ok: false, reason: 'Give a receiver pattern after self. or cls.' };
			}

			const reportOnly = option.key === 'report-only';

			const unknown = items.find(
				(item) => option.choices.length > 0 && !option.choices.includes(option.csharp || reportOnly ? item.toLowerCase() : item),
			);

			if (unknown !== undefined && reportOnly) {
				return { ok: false, reason: 'Use Python rule codes or names separated by commas.' };
			}

			if (unknown !== undefined) {
				return { ok: false, reason: `Use ${option.choices.join(', ')}, separated by commas.` };
			}

			if (items.length === 0) {
				return { ok: true, value: null };
			}

			return { ok: true, value: option.csharp && value.includes(',') ? csharpListValue(items) : items.join(', ') };
		}
	}
}

/** Whether the tool for the context reads the key. */
export function readsOption<S>(option: Option<S>, context: Context): boolean {
	return context === 'analyzer' ? audienceOf(option) !== 'markup' : audienceOf(option) !== 'analyzer';
}

/** The value the tool for the context uses when no line sets the key, when the docs give one. */
export function defaultIn<S>(option: Option<S>, context: Context): string | null {
	return context === 'analyzer' ? option.defaultValue : (option.csharp?.markupDefaultValue ?? null);
}

/** Whether the value is what the tool for the context uses when no line sets the key; `[]` is the default of a list whose default is empty. */
function isDefaultIn<S>(option: Option<S>, value: string, context: Context): boolean {
	const fallback = defaultIn(option, context);
	return value === fallback || (value === emptyList && takesEmptyList(option) && (fallback ?? '') === '');
}

/** Whether the value is the analyzer default of the option, so a line for it adds nothing; the JS and TOML writers leave such a line out. */
export function isDefaultValue<S>(option: Option<S>, value: string): boolean {
	return isDefaultIn(option, value, 'analyzer');
}

/** Whether a line for the key would change what the tool for the context does. */
export function differsFromDefaultIn<S>(option: Option<S>, value: string | undefined, context: Context): boolean {
	return value !== undefined && readsOption(option, context) && !isDefaultIn(option, value, context);
}

/** A markup-only key takes its tool default even if the line comes from a C# section. */
export function applyImportedOption<S>(config: Config, option: Option<S>, section: Context | 'both', value: string): void {
	const analyzer = section !== 'markup' && differsFromDefaultIn(option, value, 'analyzer');
	const markup = (section !== 'analyzer' || !readsOption(option, 'analyzer')) && differsFromDefaultIn(option, value, 'markup');

	if (analyzer || markup) {
		config.options[option.key] = value;
	} else {
		delete config.options[option.key];
	}

	// An analyzer-only override already has a row. Its default needs a literal to keep a parent value out.
	if (!analyzer || readsOption(option, 'markup')) {
		(config.imported ??= {})[option.key] = { section, value };
	}
}

/** Whether a line for the key would change what either tool does. */
export function differsFromDefault<S>(option: Option<S>, value: string | undefined): boolean {
	return contexts.some((context) => differsFromDefaultIn(option, value, context));
}

/** A fresh choice replaces the imported line for that setting. */
function withoutImported(config: Config, ids: string[]): Config {
	if (!config.imported) {
		return config;
	}

	const imported = { ...config.imported };

	for (const id of ids) {
		delete imported[id];
	}

	return { ...config, imported };
}

/**
 * Picks a level: the form is filled from it, with its rules on at the picked severity and the others off.
 * The rules the visitor set for another level are dropped, because they were changes against that one.
 * A core rule of Stylelint follows no level, so what the visitor set for one stays.
 */
export function withLevel<S>(config: Config, level: Level, catalog: Catalog<S>): Config {
	const kept = catalog.rules.filter((rule) => isStylelintRule(rule) && config.rules[rule.id] !== undefined);

	return {
		...withoutImported(
			config,
			catalog.rules.map((rule) => rule.id),
		),

		level,
		rules: Object.fromEntries(kept.map((rule) => [rule.id, config.rules[rule.id]!])),
	};
}

/** The rules a level pick drops: the ones the visitor set, apart from the core rules of Stylelint, which follow no level. */
export function rulesSetAgainstLevel<S>(catalog: Catalog<S>, config: Config): Rule<S>[] {
	return catalog.rules.filter((rule) => !isStylelintRule(rule) && isRuleChanged(rule, config));
}

/**
 * Sets a rule from its row in the list. A core rule of Stylelint set to anything but its default also adds the `stylelint.config.mjs`,
 * because only that block writes the change.
 */
export function withRowSetting<S>(config: Config, rule: Rule<S>, setting: RuleSetting): Config {
	const next = withRule(config, rule.id, setting);
	return isStylelintRule(rule) && setting !== 'default' ? { ...next, stylelintConfig: true } : next;
}

/** Sets the rule to the severity, or back to the level with `default`. */
export function withRule(config: Config, id: string, setting: RuleSetting): Config {
	const rules = { ...config.rules };

	if (setting === 'default') {
		delete rules[id];
	} else {
		rules[id] = setting;
	}

	return { ...withoutImported(config, [id]), rules };
}

/** Sets the option with this identity to the value, or back to its default with `null`. */
export function withOption(config: Config, id: string, value: string | null): Config {
	const options = { ...config.options };

	if (value === null) {
		delete options[id];
	} else {
		options[id] = value;
	}

	return { ...withoutImported(config, [id]), options };
}

/** Drops every rule and option the visitor set, and keeps the pickers and the checkboxes. */
export function withoutChanges(config: Config): Config {
	return { ...config, rules: {}, options: {}, imported: undefined };
}

/** Overrides, including imported resets and suppressions, count once across both sections. */
export function changedCount<S>(catalog: Catalog<S>, config: Config): number {
	const rules = catalog.rules.filter((rule) => isRuleChanged(rule, config)).length;
	const options = catalog.options.filter((option) => isOptionChanged(option, config)).length;

	return rules + options;
}

/** The items of a list option, which `checkOption` stores joined by a comma and a space, or `[]` for none. */
export const listItems = (value: string): string[] => (value === emptyList ? [] : value.split(', '));

/** The value the tool uses for an option of a preset language: the visitor's, else the default. */
export function optionValueAt<S>(option: Option<S>, config: Config): string | null {
	return config.options[optionId(option)] ?? option.defaultValue;
}

/** Whether the form holds a value for the option that differs from its default. */
export function isOptionChanged<S>(option: Option<S>, config: Config): boolean {
	return differsFromDefault(option, config.options[optionId(option)]);
}
