import { countLeadingUnits } from '../analysis/leading.ts';
import { readOncePerContainer } from '../analysis/memo.ts';
import { isDirective } from '../analysis/syntax.ts';
import type { Container } from '../analysis/types.ts';
import { createAddRule } from '../createAddRule.ts';

/** Reads the index of the last directive of the prologue, which the shebang and the comments of the file header may precede, or -1 when there is none. */
function findLastDirective(container: Container): number {
	const start = countLeadingUnits(container, 0, (unit) => unit.isShebang || unit.isHeader);
	const directives = countLeadingUnits(container, start, (unit) => isDirective(unit.node));

	return directives > 0 ? start + directives - 1 : -1;
}

export default createAddRule({
	name: 'separate-directives',
	description: 'Separate the shebang and the directive prologue of a file or function from the statements below them.',
	message: 'Add a blank line below the shebang or the directives.',

	createClaim: () => {
		const readLast = readOncePerContainer(findLastDirective);

		return (container, gapIndex) => {
			if (container.kind !== 'program' && container.kind !== 'block') {
				return false;
			}

			return gapIndex === readLast(container) || (gapIndex === 0 && container.units[0]?.isShebang === true);
		};
	},
});
