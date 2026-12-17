import { readTightGaps } from '../analysis/tightGaps.ts';
import { createRemoveRule } from '../createRemoveRule.ts';

export default createRemoveRule({
	name: 'keep-single-line-declarators-together',
	description: 'Remove the blank line between two declarators of one declaration when each spans a single line.',
	message: 'Remove this blank line between two single-line declarators.',
	createRemoval: () => (container, context) => (container.kind === 'declarators' ? readTightGaps(container, context, 'single-line') : []),
});
