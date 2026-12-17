import { readTightGaps } from '../analysis/tightGaps.ts';
import { createRemoveRule } from '../createRemoveRule.ts';

export default createRemoveRule({
	name: 'keep-multi-line-declarators-together',
	description: 'Remove the blank line between two declarators of one declaration when either spans more than one line.',
	message: 'Remove this blank line between two declarators.',
	createRemoval: () => (container, context) => (container.kind === 'declarators' ? readTightGaps(container, context, 'multi-line') : []),
});
