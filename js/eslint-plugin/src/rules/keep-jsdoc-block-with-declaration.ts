import { readJsdocRemovals } from '../analysis/blankRemovals.ts';
import { jsdocRuleName } from '../analysis/ruleNames.ts';
import { registerClaimant } from '../analysis/session.ts';
import { createRule } from '../createRule.ts';

export default createRule<[], 'separated'>({
	name: jsdocRuleName,

	meta: {
		type: 'layout',
		docs: { description: 'Remove the blank lines between a JSDoc block and the declaration it documents.' },
		fixable: 'whitespace',
		messages: { separated: 'Remove the blank lines between this JSDoc block and the declaration it documents.' },
		schema: [],
		defaultOptions: [],
	},

	create(context) {
		const { sourceCode } = context;

		// The rules that add or remove a blank line read each block this rule keeps as leading its declaration, so every fix agrees.
		const session = registerClaimant(sourceCode, context.id, context.settings, { name: jsdocRuleName });

		return {
			Program() {
				for (const { range, loc } of readJsdocRemovals(sourceCode, session.readSkippedMarkers())) {
					context.report({ loc, messageId: 'separated', fix: (fixer) => fixer.removeRange(range) });
				}
			},
		};
	},
});
