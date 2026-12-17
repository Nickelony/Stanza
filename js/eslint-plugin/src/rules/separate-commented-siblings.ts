import { hasJsDocBlock, isToolDirective } from '../analysis/comments.ts';
import { memberKinds, statementKinds } from '../analysis/kinds.ts';
import { createAddRule } from '../createAddRule.ts';

export default createAddRule({
	name: 'separate-commented-siblings',
	description: 'Separate a plain comment that leads a single-line statement or member from the sibling above it.',
	message: 'Add a blank line above this comment.',

	createClaim: () => (container, gapIndex, reading) => {
		const previous = container.units[gapIndex];
		const next = container.units[gapIndex + 1];
		const gap = container.gaps[gapIndex];

		if (!statementKinds.has(container.kind) && !memberKinds.has(container.kind)) {
			return false;
		}

		// The gap below the file header is `separate-file-header`'s, which judges a comment that leads a suppression block there.
		if (previous === undefined || next === undefined || gap === undefined || previous.isHeader || previous.isMultiLine || next.isMultiLine) {
			return false;
		}

		// A run of comments that holds a JSDoc block belongs to `separate-documented-siblings`,
		// and a region marker is no heading while a region rule judges it, so the gap is that rule's.
		return (
			!hasJsDocBlock(gap.leadingComments) &&
			gap.leadingComments.some((comment) => !isToolDirective(comment.value) && !reading.isRegionMarker(comment))
		);
	},
});
