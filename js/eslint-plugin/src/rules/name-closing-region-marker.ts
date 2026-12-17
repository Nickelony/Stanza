import { readSharedSettings } from '../analysis/environment.ts';
import { readClosingName, readRegions } from '../analysis/regions.ts';
import { createRule } from '../createRule.ts';

export default createRule<[], 'unnamed'>({
	name: 'name-closing-region-marker',

	meta: {
		type: 'layout',
		docs: { description: 'Copy the name of a `// #region` marker to its `// #endregion` marker.' },
		fixable: 'code',
		messages: { unnamed: 'Write the name of the region after this closing marker.' },
		schema: [],
		defaultOptions: [],
	},

	create(context) {
		const { sourceCode } = context;

		// The shared settings are read by every rule, so a misspelled setting fails the run whichever rule is on.
		readSharedSettings(context.settings);

		return {
			Program() {
				for (const region of readRegions(sourceCode).regions) {
					const name = readClosingName(region);

					if (name !== undefined) {
						context.report({
							loc: region.end.comment.loc,
							messageId: 'unnamed',
							fix: (fixer) => fixer.replaceTextRange([region.end.keywordEnd, region.end.comment.range[1]], ` ${name}`),
						});
					}
				}
			},
		};
	},
});
