import { readSharedSettings } from '../analysis/environment.ts';
import { readPaddingRemovals, readSuppressions } from '../analysis/regions.ts';
import { registerClaimant } from '../analysis/session.ts';
import { createRule } from '../createRule.ts';

export default createRule<[], 'padding' | 'paddingBelowOpening'>({
	name: 'remove-suppression-block-padding',

	meta: {
		type: 'layout',
		docs: { description: 'Remove the blank lines inside a tight `/* eslint-disable */` and `/* eslint-enable */` block.' },
		fixable: 'whitespace',

		messages: {
			padding: 'Remove the blank lines inside this suppression block.',
			paddingBelowOpening: 'Remove the blank lines below the opening comment of this suppression block.',
		},

		schema: [],
		defaultOptions: [],
	},

	create(context) {
		const { sourceCode } = context;
		const { suppressionBlockPadding } = readSharedSettings(context.settings);

		// The rules that read the comments of a gap read that this rule is on, because it ends a block at its closing comment.
		const session = registerClaimant(sourceCode, context.id, context.settings, { name: 'remove-suppression-block-padding' });

		return {
			Program() {
				if (suppressionBlockPadding !== 'tight') {
					return;
				}

				const suppressions = readSuppressions(sourceCode);
				const closers = new Map(suppressions.regions.map((block) => [block.start, block.end]));

				for (const removal of readPaddingRemovals(sourceCode, suppressions)) {
					// An `eslint-disable` that names no rule silences a report at itself, so the report moves to the `eslint-enable` that ends the block.
					// Any other directive that silences this rule at the opener silences the report as written.
					const closer = closers.get(removal.marker);

					const moves =
						closer !== undefined &&
						removal.marker.label === '' &&
						session.silences('remove-suppression-block-padding', removal.marker.comment.loc.start);

					context.report({
						loc: moves ? closer.comment.loc : removal.marker.comment.loc,
						messageId: moves ? 'paddingBelowOpening' : 'padding',
						fix: (fixer) => fixer.removeRange(removal.range),
					});
				}
			},
		};
	},
});
