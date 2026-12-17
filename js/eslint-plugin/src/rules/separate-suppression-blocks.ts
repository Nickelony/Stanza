import { readSuppressions } from '../analysis/regions.ts';
import { registerClaimant } from '../analysis/session.ts';
import { createRule } from '../createRule.ts';

export default createRule<[], 'missingAbove' | 'missingBelow' | 'missingAboveOpening' | 'missingBelowOpening'>({
	name: 'separate-suppression-blocks',

	meta: {
		type: 'layout',
		docs: { description: 'Separate an `/* eslint-disable */` and `/* eslint-enable */` block from the code and the comments around it.' },
		fixable: 'whitespace',

		messages: {
			missingAbove: 'Add a blank line above this suppression comment.',
			missingBelow: 'Add a blank line below this suppression comment.',
			missingAboveOpening: 'Add a blank line above the opening comment of this suppression block.',
			missingBelowOpening: 'Add a blank line below the opening comment of this suppression block.',
		},

		schema: [],
		defaultOptions: [],
	},

	create(context) {
		const { sourceCode } = context;

		// The session reads the lines this rule writes, so the gaps the other rules judge count them as written and no other rule asks for them.
		// No blank line goes between a block and a region marker, and the markers of an empty region are left to the rule that takes the region away.
		const session = registerClaimant(sourceCode, context.id, context.settings, { name: 'separate-suppression-blocks' });

		return {
			Program() {
				const closers = new Map(readSuppressions(sourceCode).regions.map((block) => [block.start, block.end]));

				// A blank line beside an empty region is written by the rule that removes the region, in the same fix.
				for (const edit of session.readSuppressionEdits().filter((candidate) => !candidate.absorbed && candidate.kept !== true)) {
					// An `eslint-disable` that names no rule silences a report at itself, so the report moves to the `eslint-enable` that ends the block.
					// Any other directive that silences this rule at the opener silences the report as written.
					const closer = closers.get(edit.marker);

					const moves =
						closer !== undefined && edit.marker.label === '' && session.silences('separate-suppression-blocks', edit.marker.comment.loc.start);

					const loc = moves ? closer.comment.loc : edit.marker.comment.loc;

					if (!session.canReportInsertion('separate-suppression-blocks', edit.index, loc.start)) {
						continue;
					}

					const side = edit.side === 'above' ? 'missingAbove' : 'missingBelow';

					context.report({
						loc,
						messageId: moves ? `${side}Opening` : side,
						fix: (fixer) => fixer.insertTextBeforeRange([edit.index, edit.index], edit.eol),
					});
				}
			},
		};
	},
});
