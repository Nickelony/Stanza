import { decoratorRuleName } from '../analysis/ruleNames.ts';
import { registerClaimant } from '../analysis/session.ts';
import { createRule } from '../createRule.ts';

export default createRule<[], 'blankLine'>({
	name: decoratorRuleName,

	meta: {
		type: 'layout',
		docs: { description: 'Remove the blank lines between two decorators, and between the last decorator and what it decorates.' },
		fixable: 'whitespace',
		messages: { blankLine: 'Remove the blank lines below this decorator.' },
		schema: [],
		defaultOptions: [],
	},

	create(context) {
		const { sourceCode } = context;

		// It asks for no gap, but `collapse-extra-blank-lines` reads that it is on and leaves the lines it removes to it.
		const session = registerClaimant(sourceCode, context.id, context.settings, { name: decoratorRuleName });

		return {
			Program() {
				for (const { range, loc } of session.getDecoratorRemovals()) {
					context.report({ loc, messageId: 'blankLine', fix: (fixer) => fixer.removeRange(range) });
				}
			},
		};
	},
});
