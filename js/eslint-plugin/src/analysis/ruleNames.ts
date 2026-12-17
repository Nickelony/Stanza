const listSeparators = [
	'separate-multi-line-object-members',
	'separate-multi-line-array-elements',
	'separate-multi-line-enum-members',
	'separate-multi-line-arguments',
	'separate-multi-line-parameters',
] as const;

const listRemovers = [
	'keep-single-line-object-members-together',
	'keep-single-line-array-elements-together',
	'keep-single-line-enum-members-together',
	'keep-single-line-arguments-together',
	'keep-single-line-parameters-together',
] as const;

export const listRuleNames = [...listSeparators, ...listRemovers];

/** The rules that add a blank line, in the order that decides which of them reports a gap several of them ask for. */
export const addOrder = [
	'separate-region-markers',
	'separate-suppression-blocks',
	'separate-directives',
	'separate-file-header',
	'separate-import-section',
	'separate-import-groups',
	'separate-multi-line-constructs',
	'separate-multi-line-switch-cases',
	'separate-multi-line-jsx-children',
	...listSeparators,
	'separate-multi-line-declarators',
	'separate-commented-siblings',
	'separate-documented-siblings',
	'separate-commented-jsx-children',
	'separate-test-blocks',
	'separate-base-call',
	'separate-guard-clauses',
	'separate-checked-stanzas',
	'separate-narrowing-assertion-stanzas',
	'separate-jump-statements',
	'separate-member-groups',
	'separate-modifier-groups',
	'separate-declaration-runs',
	'separate-invocation-runs',
	'separate-assertion-runs',
	'separate-await-runs',
	'separate-yield-runs',
	'separate-assignment-runs',
	'separate-receiver-groups',
] as const;

/** The rules that remove a blank line a rule of the other list would not write back, in the order that decides which of them reports a gap. */
export const removeOrder = [
	...listRemovers,
	'keep-single-line-declarators-together',
	'keep-multi-line-declarators-together',
	'keep-single-line-jsx-children-together',
	'keep-multi-line-jsx-children-together',
	'keep-single-line-switch-cases-together',
	'keep-multi-line-switch-cases-together',
	'keep-stacked-case-labels-together',
	'keep-statement-runs-together',
	'keep-member-runs-together',
	'gather-loose-statements',
	'gather-loose-members',
] as const;

/**
 * The rules that keep a pair of siblings together, in the order that decides which of them reports a gap several of them ask for.
 * Each removes the blank line of a gap it asks for, and no rule of the add order asks for that gap.
 * Sorting by ID would change which rule reports a shared gap.
 */
export const keepOrder = [
	'keep-guard-clauses-together',
	'keep-guard-with-binding',
	'keep-accumulator-with-loop',
	'keep-jump-with-binding',
	'keep-assertion-with-binding',
	'keep-initialization-with-calls',
	'keep-receiver-groups-together',
	'keep-dependent-bindings-together',
	'keep-backing-field-with-property',
] as const;

/** The rules that judge the declarators of a declaration, which the analysis reads only while one of them is enabled. */
export const declaratorRuleNames = [
	'separate-multi-line-declarators',
	'keep-single-line-declarators-together',
	'keep-multi-line-declarators-together',
] as const;

/** The rule that removes the blank line of a container whose two units are both single-line. */
export const pairRuleName = 'keep-two-units-together';

/** The rule that removes the blank lines between a JSDoc block and its declaration, so the rules of the other lists read the block as leading the declaration. */
export const jsdocRuleName = 'keep-jsdoc-block-with-declaration';

/** The rule that removes the blank lines inside a tight suppression block; it asks for no gap, but the rules that read a gap's comments need to know it is on. */
export const suppressionPaddingRuleName = 'remove-suppression-block-padding';

/** The rule that removes a region that holds nothing; it asks for no gap, but the rules that read region markers need to know it is on. */
export const emptyRegionsRuleName = 'remove-empty-regions';

/** The rule that removes the blank lines of a run past the first; it asks for no gap, and leaves a run that a rule of another list removes to that rule. */
export const collapseRuleName = 'collapse-extra-blank-lines';

/** The rule that removes the blank lines below a decorator; it asks for no gap, but the collapse rule leaves the lines it removes to it. */
export const decoratorRuleName = 'keep-decorator-with-declaration';

/** The rule that removes the padding of a JSX element; it asks for no gap, but the collapse rule leaves the lines it removes to it. */
export const jsxPaddingRuleName = 'remove-jsx-element-padding';

export type AddRuleName = (typeof addOrder)[number];
export type RemoveRuleName = (typeof removeOrder)[number];
export type KeepRuleName = (typeof keepOrder)[number];

export type RuleName =
	| AddRuleName
	| RemoveRuleName
	| KeepRuleName
	| typeof pairRuleName
	| typeof jsdocRuleName
	| typeof emptyRegionsRuleName
	| typeof suppressionPaddingRuleName
	| typeof collapseRuleName
	| typeof decoratorRuleName
	| typeof jsxPaddingRuleName;
