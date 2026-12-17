import type { RegionPadding } from '../analysis/regions.ts';
import { registerClaimant } from '../analysis/session.ts';
import { createRule } from '../createRule.ts';

export interface RegionMarkerOptions {
	/** Whether the lines inside a region take a blank line below the opening marker and above the closing one. */
	regionPadding: RegionPadding;
}

export default createRule<[RegionMarkerOptions], 'missingAbove' | 'missingBelow'>({
	name: 'separate-region-markers',

	meta: {
		type: 'layout',
		docs: { description: 'Separate a `// #region` or `// #endregion` marker from the code and the comments beside it.' },
		fixable: 'whitespace',

		messages: {
			missingAbove: 'Add a blank line above this region marker.',
			missingBelow: 'Add a blank line below this region marker.',
		},

		schema: [
			{
				type: 'object',
				properties: { regionPadding: { type: 'string', enum: ['padded', 'tight'] } },
				additionalProperties: false,
			},
		],

		defaultOptions: [{ regionPadding: 'padded' }],
	},

	create(context, [options]) {
		const { sourceCode } = context;

		// The session reads the lines this rule writes, so the gaps the other rules judge count them as written and no other rule asks for them.
		const session = registerClaimant(sourceCode, context.id, context.settings, {
			name: 'separate-region-markers',
			regionPadding: options.regionPadding,
		});

		return {
			Program() {
				// A blank line beside an empty region is written by the rule that removes the region, in the same fix.
				for (const edit of session.readRegionEdits().filter((candidate) => !candidate.absorbed)) {
					if (!session.canReportInsertion('separate-region-markers', edit.index, edit.marker.comment.loc.start)) {
						continue;
					}

					context.report({
						loc: edit.marker.comment.loc,
						messageId: edit.side === 'above' ? 'missingAbove' : 'missingBelow',
						fix: (fixer) => fixer.insertTextBeforeRange([edit.index, edit.index], edit.eol),
					});
				}
			},
		};
	},
});
