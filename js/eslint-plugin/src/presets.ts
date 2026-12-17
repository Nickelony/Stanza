import type { Linter } from 'eslint';

/** The levels in the order each adds to the one before it. */
const levels = ['none', 'minimal', 'recommended', 'stanza'] as const;

export type Level = (typeof levels)[number];

type RuleEntry = Linter.RuleEntry;

/** The rules each level adds to the level before it, with the options the level sets. */
const additions = {
	none: {},

	minimal: {
		'keep-single-line-declarators-together': 'error',
		'keep-stacked-case-labels-together': 'error',
		'keep-jsdoc-block-with-declaration': 'error',
		'keep-decorator-with-declaration': 'error',
		'collapse-extra-blank-lines': 'error',
	},

	recommended: {
		'separate-file-header': 'error',
		'separate-import-section': 'error',
	},

	stanza: {
		'separate-directives': 'error',
		'separate-region-markers': 'error',
		'keep-single-line-object-members-together': 'error',
		'keep-single-line-array-elements-together': 'error',
		'keep-single-line-enum-members-together': 'error',
		'keep-single-line-arguments-together': 'error',
		'keep-single-line-parameters-together': 'error',
		'keep-single-line-switch-cases-together': 'error',
		'separate-multi-line-constructs': 'error',
		'separate-multi-line-switch-cases': 'error',
		'separate-declaration-runs': 'error',
		'separate-invocation-runs': 'error',
		'separate-assertion-runs': 'error',
		'separate-member-groups': 'error',
		'separate-test-blocks': 'error',
		'separate-documented-siblings': 'error',
		'separate-suppression-blocks': 'error',
		'remove-suppression-block-padding': 'error',
		'remove-empty-regions': 'error',
		'keep-two-units-together': 'error',
		'separate-import-groups': 'error',
		'separate-await-runs': 'error',
		'separate-yield-runs': 'error',
		'separate-assignment-runs': 'error',
		'separate-guard-clauses': 'error',
		'separate-base-call': 'error',
		'separate-jump-statements': 'error',
		'separate-commented-siblings': 'error',
		'name-closing-region-marker': 'error',
		'separate-commented-jsx-children': 'error',
		'separate-modifier-groups': 'error',
		'separate-multi-line-object-members': 'error',
		'separate-multi-line-array-elements': 'error',
		'separate-multi-line-enum-members': 'error',
		'separate-multi-line-arguments': 'error',
		'separate-multi-line-parameters': 'error',
		'separate-multi-line-declarators': 'error',
		'separate-multi-line-jsx-children': 'error',
		'keep-single-line-jsx-children-together': 'error',
		'gather-loose-statements': 'error',
		'gather-loose-members': 'error',
	},
} satisfies Record<Level, Record<string, RuleEntry>>;

/** The rules that belong to no level, so an entry of a project's own enables one. `prettierRules` also enables one of them. */
export const optInRules = [
	'separate-checked-stanzas',
	'separate-narrowing-assertion-stanzas',
	'keep-statement-runs-together',
	'keep-member-runs-together',
	'keep-multi-line-switch-cases-together',
	'keep-multi-line-jsx-children-together',
	'keep-guard-clauses-together',
	'keep-guard-with-binding',
	'keep-accumulator-with-loop',
	'keep-jump-with-binding',
	'keep-assertion-with-binding',
	'keep-initialization-with-calls',
	'separate-receiver-groups',
	'keep-receiver-groups-together',
	'keep-dependent-bindings-together',
	'keep-backing-field-with-property',
	'keep-multi-line-declarators-together',
	'remove-jsx-element-padding',
] as const;

/**
 * The rules that give Prettier the last word: each rule of a preset whose blank line Prettier removes is off, and its tight half is on,
 * so no run of Prettier undoes a fix. Load the entries after a preset.
 */
export const prettierRules = {
	'separate-multi-line-declarators': 'off',
	'keep-multi-line-declarators-together': 'error',
} satisfies Record<string, RuleEntry>;

/** Reads the rules of a level: those of every level up to it, with the later level's entry winning. */
export function readLevelRules(level: Level): Record<string, RuleEntry> {
	const rules: Record<string, RuleEntry> = {};

	for (const name of levels.slice(0, levels.indexOf(level) + 1)) {
		for (const [rule, entry] of Object.entries<RuleEntry>(additions[name])) {
			rules[`stanza/${rule}`] = entry;
		}
	}

	return rules;
}
