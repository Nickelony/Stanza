import { createRequire } from 'node:module';

import type { ESLint, Linter } from 'eslint';

import { prettierRules, readLevelRules, type Level } from './presets.ts';

import collapseExtraBlankLines from './rules/collapse-extra-blank-lines.ts';
import gatherLooseMembers from './rules/gather-loose-members.ts';
import gatherLooseStatements from './rules/gather-loose-statements.ts';
import keepAccumulatorWithLoop from './rules/keep-accumulator-with-loop.ts';
import keepAssertionWithBinding from './rules/keep-assertion-with-binding.ts';
import keepBackingFieldWithProperty from './rules/keep-backing-field-with-property.ts';
import keepDecoratorWithDeclaration from './rules/keep-decorator-with-declaration.ts';
import keepDependentBindingsTogether from './rules/keep-dependent-bindings-together.ts';
import keepGuardClausesTogether from './rules/keep-guard-clauses-together.ts';
import keepGuardWithBinding from './rules/keep-guard-with-binding.ts';
import keepInitializationWithCalls from './rules/keep-initialization-with-calls.ts';
import keepJsdocBlockWithDeclaration from './rules/keep-jsdoc-block-with-declaration.ts';
import keepJumpWithBinding from './rules/keep-jump-with-binding.ts';
import keepMemberRunsTogether from './rules/keep-member-runs-together.ts';
import keepMultiLineDeclaratorsTogether from './rules/keep-multi-line-declarators-together.ts';
import keepMultiLineJsxChildrenTogether from './rules/keep-multi-line-jsx-children-together.ts';
import keepMultiLineSwitchCasesTogether from './rules/keep-multi-line-switch-cases-together.ts';
import keepReceiverGroupsTogether from './rules/keep-receiver-groups-together.ts';
import keepSingleLineArgumentsTogether from './rules/keep-single-line-arguments-together.ts';
import keepSingleLineArrayElementsTogether from './rules/keep-single-line-array-elements-together.ts';
import keepSingleLineDeclaratorsTogether from './rules/keep-single-line-declarators-together.ts';
import keepSingleLineEnumMembersTogether from './rules/keep-single-line-enum-members-together.ts';
import keepSingleLineJsxChildrenTogether from './rules/keep-single-line-jsx-children-together.ts';
import keepSingleLineObjectMembersTogether from './rules/keep-single-line-object-members-together.ts';
import keepSingleLineParametersTogether from './rules/keep-single-line-parameters-together.ts';
import keepSingleLineSwitchCasesTogether from './rules/keep-single-line-switch-cases-together.ts';
import keepStackedCaseLabelsTogether from './rules/keep-stacked-case-labels-together.ts';
import keepStatementRunsTogether from './rules/keep-statement-runs-together.ts';
import keepTwoUnitsTogether from './rules/keep-two-units-together.ts';
import nameClosingRegionMarker from './rules/name-closing-region-marker.ts';
import removeEmptyRegions from './rules/remove-empty-regions.ts';
import removeJsxElementPadding from './rules/remove-jsx-element-padding.ts';
import removeSuppressionBlockPadding from './rules/remove-suppression-block-padding.ts';
import separateAssertionRuns from './rules/separate-assertion-runs.ts';
import separateAssignmentRuns from './rules/separate-assignment-runs.ts';
import separateAwaitRuns from './rules/separate-await-runs.ts';
import separateBaseCall from './rules/separate-base-call.ts';
import separateCheckedStanzas from './rules/separate-checked-stanzas.ts';
import separateCommentedJsxChildren from './rules/separate-commented-jsx-children.ts';
import separateCommentedSiblings from './rules/separate-commented-siblings.ts';
import separateDeclarationRuns from './rules/separate-declaration-runs.ts';
import separateDirectives from './rules/separate-directives.ts';
import separateDocumentedSiblings from './rules/separate-documented-siblings.ts';
import separateFileHeader from './rules/separate-file-header.ts';
import separateGuardClauses from './rules/separate-guard-clauses.ts';
import separateImportGroups from './rules/separate-import-groups.ts';
import separateImportSection from './rules/separate-import-section.ts';
import separateInvocationRuns from './rules/separate-invocation-runs.ts';
import separateJumpStatements from './rules/separate-jump-statements.ts';
import separateMemberGroups from './rules/separate-member-groups.ts';
import separateModifierGroups from './rules/separate-modifier-groups.ts';
import separateMultiLineArguments from './rules/separate-multi-line-arguments.ts';
import separateMultiLineArrayElements from './rules/separate-multi-line-array-elements.ts';
import separateMultiLineConstructs from './rules/separate-multi-line-constructs.ts';
import separateMultiLineDeclarators from './rules/separate-multi-line-declarators.ts';
import separateMultiLineEnumMembers from './rules/separate-multi-line-enum-members.ts';
import separateMultiLineJsxChildren from './rules/separate-multi-line-jsx-children.ts';
import separateMultiLineObjectMembers from './rules/separate-multi-line-object-members.ts';
import separateMultiLineParameters from './rules/separate-multi-line-parameters.ts';
import separateMultiLineSwitchCases from './rules/separate-multi-line-switch-cases.ts';
import separateNarrowingAssertionStanzas from './rules/separate-narrowing-assertion-stanzas.ts';
import separateReceiverGroups from './rules/separate-receiver-groups.ts';
import separateRegionMarkers from './rules/separate-region-markers.ts';
import separateSuppressionBlocks from './rules/separate-suppression-blocks.ts';
import separateTestBlocks from './rules/separate-test-blocks.ts';
import separateYieldRuns from './rules/separate-yield-runs.ts';

const packageInfo = createRequire(import.meta.url)('../package.json') as { name: string; version: string };

export const rules = {
	'collapse-extra-blank-lines': collapseExtraBlankLines,
	'gather-loose-members': gatherLooseMembers,
	'gather-loose-statements': gatherLooseStatements,
	'keep-accumulator-with-loop': keepAccumulatorWithLoop,
	'keep-assertion-with-binding': keepAssertionWithBinding,
	'keep-backing-field-with-property': keepBackingFieldWithProperty,
	'keep-decorator-with-declaration': keepDecoratorWithDeclaration,
	'keep-dependent-bindings-together': keepDependentBindingsTogether,
	'keep-guard-clauses-together': keepGuardClausesTogether,
	'keep-guard-with-binding': keepGuardWithBinding,
	'keep-initialization-with-calls': keepInitializationWithCalls,
	'keep-jsdoc-block-with-declaration': keepJsdocBlockWithDeclaration,
	'keep-jump-with-binding': keepJumpWithBinding,
	'keep-member-runs-together': keepMemberRunsTogether,
	'keep-multi-line-declarators-together': keepMultiLineDeclaratorsTogether,
	'keep-multi-line-jsx-children-together': keepMultiLineJsxChildrenTogether,
	'keep-multi-line-switch-cases-together': keepMultiLineSwitchCasesTogether,
	'keep-receiver-groups-together': keepReceiverGroupsTogether,
	'keep-single-line-declarators-together': keepSingleLineDeclaratorsTogether,
	'keep-single-line-object-members-together': keepSingleLineObjectMembersTogether,
	'keep-single-line-array-elements-together': keepSingleLineArrayElementsTogether,
	'keep-single-line-enum-members-together': keepSingleLineEnumMembersTogether,
	'keep-single-line-arguments-together': keepSingleLineArgumentsTogether,
	'keep-single-line-parameters-together': keepSingleLineParametersTogether,
	'keep-single-line-jsx-children-together': keepSingleLineJsxChildrenTogether,
	'keep-single-line-switch-cases-together': keepSingleLineSwitchCasesTogether,
	'keep-stacked-case-labels-together': keepStackedCaseLabelsTogether,
	'keep-statement-runs-together': keepStatementRunsTogether,
	'keep-two-units-together': keepTwoUnitsTogether,
	'name-closing-region-marker': nameClosingRegionMarker,
	'remove-empty-regions': removeEmptyRegions,
	'remove-jsx-element-padding': removeJsxElementPadding,
	'remove-suppression-block-padding': removeSuppressionBlockPadding,
	'separate-assertion-runs': separateAssertionRuns,
	'separate-assignment-runs': separateAssignmentRuns,
	'separate-await-runs': separateAwaitRuns,
	'separate-base-call': separateBaseCall,
	'separate-checked-stanzas': separateCheckedStanzas,
	'separate-narrowing-assertion-stanzas': separateNarrowingAssertionStanzas,
	'separate-commented-jsx-children': separateCommentedJsxChildren,
	'separate-commented-siblings': separateCommentedSiblings,
	'separate-declaration-runs': separateDeclarationRuns,
	'separate-directives': separateDirectives,
	'separate-documented-siblings': separateDocumentedSiblings,
	'separate-file-header': separateFileHeader,
	'separate-guard-clauses': separateGuardClauses,
	'separate-import-groups': separateImportGroups,
	'separate-import-section': separateImportSection,
	'separate-invocation-runs': separateInvocationRuns,
	'separate-jump-statements': separateJumpStatements,
	'separate-member-groups': separateMemberGroups,
	'separate-modifier-groups': separateModifierGroups,
	'separate-multi-line-constructs': separateMultiLineConstructs,
	'separate-multi-line-declarators': separateMultiLineDeclarators,
	'separate-multi-line-object-members': separateMultiLineObjectMembers,
	'separate-multi-line-array-elements': separateMultiLineArrayElements,
	'separate-multi-line-enum-members': separateMultiLineEnumMembers,
	'separate-multi-line-arguments': separateMultiLineArguments,
	'separate-multi-line-parameters': separateMultiLineParameters,
	'separate-multi-line-jsx-children': separateMultiLineJsxChildren,
	'separate-multi-line-switch-cases': separateMultiLineSwitchCases,
	'separate-receiver-groups': separateReceiverGroups,
	'separate-region-markers': separateRegionMarkers,
	'separate-suppression-blocks': separateSuppressionBlocks,
	'separate-test-blocks': separateTestBlocks,
	'separate-yield-runs': separateYieldRuns,
};

const plugin: ESLint.Plugin = {
	meta: { name: packageInfo.name, version: packageInfo.version },
	rules: rules as unknown as ESLint.Plugin['rules'],
};

function createPreset(level: Level): Linter.Config {
	return { name: `stanza/${level}`, plugins: { stanza: plugin }, rules: readLevelRules(level) };
}

/** The flat-config presets; load one after `eslint-config-prettier`, and `recommended` is the one to start from. */
export const configs = {
	none: createPreset('none'),
	minimal: createPreset('minimal'),
	recommended: createPreset('recommended'),
	stanza: createPreset('stanza'),

	/** Gives Prettier the last word, the way `eslint-config-prettier` does: load it after a preset, and run Prettier after `eslint --fix`. */
	prettier: {
		name: 'stanza/prettier',
		plugins: { stanza: plugin },
		rules: Object.fromEntries(Object.entries(prettierRules).map(([rule, entry]) => [`stanza/${rule}`, entry])),
	},
} satisfies Record<Level | 'prettier', Linter.Config>;

plugin.configs = configs;

export type { Level };

export default plugin as ESLint.Plugin & { configs: typeof configs; rules: typeof rules };
