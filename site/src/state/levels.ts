import type { Rule, RuleLevel } from './model.ts';

/** The values of the `StanzaLevel` property. */
export const levels = ['none', 'minimal', 'recommended', 'stanza'] as const;

export type Level = (typeof levels)[number];

export const levelLabels: Record<Level, string> = {
	minimal: 'Minimal',
	recommended: 'Recommended',
	stanza: 'Stanza',
	none: 'None',
};

/** The values of the `StanzaFormatter` property. */
export const formatters = ['stanza-format', 'csharpier'] as const;

export type Formatter = (typeof formatters)[number];

/** The values of the `StanzaSeverity` property. */
export const packageSeverities = ['suggestion', 'warning', 'error'] as const;

export type PackageSeverity = (typeof packageSeverities)[number];

/** What each property is while the project sets none, which is the preset the analyzers ship. */
export const defaultLevel: Level = 'recommended';
export const defaultFormatter: Formatter = 'stanza-format';
export const defaultPackageSeverity: PackageSeverity = 'suggestion';

/** How far into the levels a rule's own level reaches: a level holds the rules of the levels before it. */
const reach: Record<RuleLevel, number> = {
	always: 0,
	minimal: 1,
	recommended: 2,
	stanza: 3,
	'opt-in': Number.POSITIVE_INFINITY,
	'no-level': Number.POSITIVE_INFINITY,
};

/** How many levels a level holds. */
const depth: Record<Level, number> = { none: 0, minimal: 1, recommended: 2, stanza: 3 };

/**
 * Whether the preset of the level and the formatter enables the rule.
 * The `csharpier` formatter changes only the Stanza level: it disables each rule marked `csharpier-off` and enables each marked `csharpier-on`.
 */
export function enabledAt<S>(
	rule: Pick<Rule<S>, 'level' | 'csharp' | 'formatterLevel'>,
	level: Level,
	formatter: Formatter,
	lastWord?: string,
): boolean {
	const mark = rule.csharp?.csharpier ?? null;

	if (level === 'stanza' && formatter === 'csharpier' && mark !== null) {
		return mark === 'on';
	}

	const first = lastWord === 'formatter' ? (rule.formatterLevel ?? rule.level) : rule.level;

	return reach[first] <= depth[level];
}

/** The sentence that says which level enables the rule, and what the picked formatter does to it at the Stanza level. */
export function enabledNote<S>(rule: Pick<Rule<S>, 'level' | 'csharp' | 'formatterLevel'>, formatter: Formatter, lastWord?: string): string {
	const mark = formatter === 'csharpier' ? (rule.csharp?.csharpier ?? null) : null;

	if (mark === 'on') {
		return ' No level enables it; the csharpier formatter enables it at the Stanza level.';
	}

	const adjusted = lastWord === 'formatter' && rule.formatterLevel !== undefined;
	const first = adjusted ? rule.formatterLevel! : rule.level;

	if (first === 'always') {
		return ' It is outside the levels, so every level leaves it on at its own severity.';
	}

	const lead = first === 'opt-in' || first === 'no-level' ? 'No level enables it' : `Enabled from the ${levelLabels[first]} level`;

	if (adjusted) {
		return ` ${lead} when the formatter has the last word.`;
	}

	return mark === 'off' ? ` ${lead}; the csharpier formatter turns it off at the Stanza level.` : ` ${lead}.`;
}

/** Whether a project that sets these properties gets a preset file; the Recommended level at suggestion is what ships, so it adds none. */
export function addsPresetFile(level: Level, severity: PackageSeverity): boolean {
	return !(level === defaultLevel && severity === defaultPackageSeverity);
}
