import { readJumpAsks } from '../analysis/jumps.ts';
import type { Container } from '../analysis/types.ts';
import { createAddRule } from '../createAddRule.ts';

export default createAddRule({
	name: 'separate-jump-statements',
	description: 'Separate a return, throw, break or continue from the stanza above it.',
	message: 'Add a blank line above this jump.',
	readsOthers: true,
	judgesTwoUnits: true,

	createClaim: () => {
		const asking = new WeakMap<Container, boolean[]>();

		return (container, gapIndex, context) => {
			let asks = asking.get(container);

			if (asks === undefined) {
				// A blank line a keep rule removes is read as gone already, so the stanza above a jump is the one the fixed text holds.
				asks = readJumpAsks(container, context, context.isKept, context.isClaimedByOthers);
				asking.set(container, asks);
			}

			return asks[gapIndex + 1] === true;
		};
	},
});
