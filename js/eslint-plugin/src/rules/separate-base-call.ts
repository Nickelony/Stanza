import { countLeadingGuards } from '../analysis/leading.ts';
import { isSuperCall } from '../analysis/syntax.ts';
import type { Container } from '../analysis/types.ts';
import { createAddRule } from '../createAddRule.ts';

/** Tells whether a block is the body of a constructor, a method, a getter or a setter, which a `super` call extends. */
function isMemberBody(container: Container): boolean {
	if (container.kind !== 'block') {
		return false;
	}

	const fn = container.node.parent;
	const owner = fn?.parent;

	if (fn?.type !== 'FunctionExpression' || owner === undefined) {
		return false;
	}

	return owner.type === 'MethodDefinition' || (owner.type === 'Property' && owner.value === fn && (owner.method || owner.kind !== 'init'));
}

interface BaseCallOptions {
	baseCallGaps: 'both' | 'opening' | 'closing';
}

export default createAddRule<[BaseCallOptions]>({
	name: 'separate-base-call',
	description: 'Separate a call of super that opens or closes a member body from the statements beside it.',
	message: 'Add a blank line beside this call of super.',

	schema: [
		{
			type: 'object',
			properties: { baseCallGaps: { type: 'string', enum: ['both', 'opening', 'closing'] } },
			additionalProperties: false,
		},
	],

	defaultOptions: [{ baseCallGaps: 'both' }],

	createClaim:
		([{ baseCallGaps }]) =>
		(container, gapIndex, context) => {
			if (!isMemberBody(container)) {
				return false;
			}

			const isOpening =
				baseCallGaps !== 'closing' &&
				gapIndex === countLeadingGuards(container, context.environment.guardRoots) &&
				isSuperCall(container.units[gapIndex]?.node);

			const isClosing = baseCallGaps !== 'opening' && gapIndex + 2 === container.units.length && isSuperCall(container.units[gapIndex + 1]?.node);

			return isOpening || isClosing;
		},
});
