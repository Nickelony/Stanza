import { readJsxPaddingRemovals } from '../analysis/blankRemovals.ts';
import { jsxPaddingRuleName } from '../analysis/ruleNames.ts';
import { registerClaimant } from '../analysis/session.ts';
import { createRule } from '../createRule.ts';

export default createRule<[], 'padding'>({
	name: jsxPaddingRuleName,

	meta: {
		type: 'layout',

		docs: {
			description:
				'Remove the blank lines between the opening tag of a JSX element and its first child, and between its last child and the closing tag.',
		},

		fixable: 'whitespace',
		messages: { padding: 'Remove the blank lines between this tag and the child beside it.' },
		schema: [],
		defaultOptions: [],
	},

	create(context) {
		const { sourceCode } = context;

		// It asks for no gap, but `collapse-extra-blank-lines` reads that it is on and leaves the lines it removes to it.
		registerClaimant(sourceCode, context.id, context.settings, { name: jsxPaddingRuleName });

		return {
			Program() {
				for (const { range, loc } of readJsxPaddingRemovals(sourceCode)) {
					context.report({ loc, messageId: 'padding', fix: (fixer) => fixer.removeRange(range) });
				}
			},
		};
	},
});
