import { readSharedSettings } from '../analysis/environment.ts';
import { readDocumented } from '../analysis/jsdoc.ts';
import { readBlockEdges, readEmptyRuns, readRegions, readRemoval } from '../analysis/regions.ts';
import { registerClaimant } from '../analysis/session.ts';
import { createRule } from '../createRule.ts';

export default createRule<[], 'emptyRegion'>({
	name: 'remove-empty-regions',

	meta: {
		type: 'layout',
		docs: { description: 'Remove a `// #region` and `// #endregion` pair that holds nothing, with the blank lines around it.' },
		fixable: 'whitespace',
		messages: { emptyRegion: 'Remove this empty region.' },
		schema: [],
		defaultOptions: [],
	},

	create(context) {
		const { sourceCode } = context;

		// The rules that judge a region marker read that this rule is on, because it takes the markers of an empty region away.
		const session = registerClaimant(sourceCode, context.id, context.settings, { name: 'remove-empty-regions' });

		return {
			Program() {
				const runs = readEmptyRuns(sourceCode, readRegions(sourceCode));

				if (runs.length === 0) {
					return;
				}

				const joins = session.readRegionJoins();
				const { suppressionBlockPadding } = readSharedSettings(context.settings);

				// The blank lines the region rule and the suppression rule write against the line below a run, which the removal writes as the run goes.
				const padEdits = [
					...(session.isRegistered('separate-region-markers') ? session.readRegionEdits() : []),
					...(session.isRegistered('separate-suppression-blocks') ? session.readSuppressionEdits().filter((edit) => edit.kept !== true) : []),
				];

				const padded = new Set(padEdits.filter((edit) => edit.absorbed).map((edit) => edit.index));

				// A run directly inside a tight suppression block keeps no blank line, which `remove-suppression-block-padding` would remove.
				const tightEdges =
					suppressionBlockPadding === 'tight' && session.isRegistered('remove-suppression-block-padding') ? readBlockEdges(sourceCode) : undefined;

				for (const run of runs) {
					const removal = readRemoval(sourceCode, run, padded, joins.writesBlankAt, tightEdges);
					const { range } = removal;

					// A keeper that owns the gap removes the blank line the removal would keep, in the same pass,
					// and so does a JSDoc block that its rule keeps with the declaration below the run.
					const above = sourceCode.getTokenBefore(run.first, { includeComments: true });

					const meetsDeclaration =
						above !== null &&
						above.type === 'Block' &&
						session.keepsJsdoc(above) &&
						readDocumented(above, sourceCode, session.readSkippedMarkers()) !== undefined;

					const text = meetsDeclaration || joins.ownsBlankRange(range) ? '' : removal.text;

					context.report({
						loc: { start: run.first.loc.start, end: run.last.loc.end },
						messageId: 'emptyRegion',
						fix: (fixer) => fixer.replaceTextRange(range, text),
					});
				}
			},
		};
	},
});
