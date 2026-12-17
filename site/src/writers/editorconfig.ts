import {
	defaultIn,
	differsFromDefault,
	differsFromDefaultIn,
	isReporting,
	isRuleChanged,
	readsOption,
	ruleAssignmentIn,
	ruleDeltaIn,
	ruleStateIn,
	type Config,
	type Context,
} from '../state/config.ts';
import type { Catalog, Option, Rule } from '../state/model.ts';

const ruleLine = (id: string, severity: string): string => `dotnet_diagnostic.${id}.severity = ${severity}`;

/** The note that stands where the markup section would have been, so a changed key does not vanish without a word. */
const leftOutNote = '# stanza-markup settings are left out because Markup section is off.';

function ruleLineIn<S>(rule: Rule<S>, config: Config, context: Context): string | null {
	const assignment = ruleAssignmentIn(rule, config, context);

	if (assignment !== null) {
		return ruleLine(rule.id, assignment);
	}

	if (!config.everySetting || (context === 'markup' && !rule.csharp?.readByMarkup) || isReporting(ruleStateIn(rule, config, context))) {
		return null;
	}

	return `# ${ruleLine(rule.id, config.severity)}`;
}

function ruleLines<S>(catalog: Catalog<S>, config: Config, context: Context): string[] {
	const lines: string[] = [];
	let group = '';

	for (const rule of catalog.rules) {
		const line = ruleLineIn(rule, config, context);

		if (line === null) {
			continue;
		}

		// The group names are the analyzer's, so the markup section, which lists the few rules the tool reads, goes without them.
		if (config.everySetting && context === 'analyzer' && rule.group !== group) {
			if (lines.length > 0) {
				lines.push('');
			}

			lines.push(`# ${rule.group}.`);
			group = rule.group;
		}

		lines.push(line);
	}

	return lines;
}

/** The line the configuration writes for an option in the section of a tool, or `null` when it writes none. */
function optionLineIn<S>(option: Option<S>, config: Config, context: Context): string | null {
	// An imported profile can tell stanza-markup to read files outside the usual markup extensions.
	const imported = config.imported?.[option.key];

	if (imported) {
		return imported.section === context || imported.section === 'both' ? `${option.key} = ${imported.value}` : null;
	}

	if (!readsOption(option, context)) {
		return null;
	}

	const value = config.options[option.key];
	const fallback = defaultIn(option, context);

	if (differsFromDefaultIn(option, value, context)) {
		return `${option.key} = ${value}`;
	}

	// Adding an experimental default in [*.cs] would outrank the global config that turns it on for a survey.
	return config.everySetting && fallback !== null && option.experimental !== true ? `${option.key} = ${fallback}` : null;
}

/** Every distinct line the configuration writes for a rule, across the sections it writes. */
export function writtenRuleLines<S>(rule: Rule<S>, config: Config): string[] {
	return distinct(writtenContexts(config).map((context) => ruleLineIn(rule, config, context)));
}

/** Every distinct line the configuration writes for an option, across the sections it writes. */
export function writtenOptionLines<S>(option: Option<S>, config: Config): string[] {
	return distinct(writtenContexts(config).map((context) => optionLineIn(option, config, context)));
}

function distinct(lines: Array<string | null>): string[] {
	return [...new Set(lines.filter((line): line is string => line !== null))];
}

function writtenContexts(config: Config): Context[] {
	return config.markupSection ? ['analyzer', 'markup'] : ['analyzer'];
}

function optionLines<S>(catalog: Catalog<S>, config: Config, context: Context): string[] {
	const lines: string[] = [];

	for (const option of catalog.options) {
		const line = optionLineIn(option, config, context);

		if (line === null) {
			continue;
		}

		// A section matches many files, and a key that picks something per file would give every one of them the same pick.
		if (option.csharp?.perFile && differsFromDefault(option, config.options[option.key])) {
			lines.push(`# ${option.key} applies to every file this section matches, so narrow the glob to the files that need it.`);
		}

		lines.push(line);
	}

	return lines;
}

function section(header: string, comment: string | null, rules: string[], options: string[]): string[] {
	if (rules.length === 0 && options.length === 0) {
		return [];
	}

	const lines = [header];

	if (comment) {
		lines.push(comment);
	}

	lines.push(...rules);

	if (rules.length > 0 && options.length > 0) {
		lines.push('');
	}

	lines.push(...options);

	return lines;
}

/** Whether a rule or option is changed only for `stanza-markup`, so it reaches no line while the markup section is off. */
function leavesOutMarkup<S>(catalog: Catalog<S>, config: Config): boolean {
	if (
		catalog.rules.some(
			(rule) => rule.csharp?.readByMarkup && config.rules[rule.id] && isRuleChanged(rule, config) && ruleDeltaIn(rule, config, 'analyzer') === null,
		)
	) {
		return true;
	}

	return catalog.options.some(
		(option) => differsFromDefault(option, config.options[option.key]) && optionLineIn(option, config, 'analyzer') === null,
	);
}

/**
 * Writes the `.editorconfig` text for a configuration.
 * A severity that matches the preset still gets a line on import, for an explicit pair choice or with Every setting on.
 * The markup section repeats the level's rules that `stanza-markup` reads, because the tool cannot see the package.
 */
export function generateEditorConfig<S>(catalog: Catalog<S>, config: Config): string {
	const analyzer = section('[*.cs]', null, ruleLines(catalog, config, 'analyzer'), optionLines(catalog, config, 'analyzer'));
	const extensions = config.markupExtensions ?? catalog.markupExtensions;

	const markup = config.markupSection
		? section(
				extensions.length === 1 ? `[*.${extensions[0]}]` : `[*.{${extensions.join(',')}}]`,
				'# The section stanza-markup reads for markup files.',
				ruleLines(catalog, config, 'markup'),
				optionLines(catalog, config, 'markup'),
			)
		: [];

	const note = !config.markupSection && leavesOutMarkup(catalog, config) ? [[leftOutNote]] : [];
	const sections = [...note, analyzer, markup].filter((lines) => lines.length > 0);

	if (sections.length === 0) {
		return '# Every rule and option is what Stanza applies without a line, so nothing is written.\n';
	}

	return `${sections.map((lines) => lines.join('\n')).join('\n\n')}\n`;
}
