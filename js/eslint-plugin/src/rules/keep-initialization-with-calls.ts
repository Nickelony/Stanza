import type { Claim } from '../analysis/claimTypes.ts';
import { statementKinds } from '../analysis/kinds.ts';
import { readChainRoot, readDirectReceiver, unwrapAwait } from '../analysis/syntax.ts';
import { createKeepRule } from '../createKeepRule.ts';

/** Tells whether a single-line initialization stands directly above a single-line call or call chain on the initialized name. */
const pairs: Claim = (container, gapIndex, context) => {
	const previous = container.units[gapIndex];
	const next = container.units[gapIndex + 1];

	if (
		!statementKinds.has(container.kind) ||
		previous === undefined ||
		next === undefined ||
		previous.isMultiLine ||
		next.isMultiLine ||
		container.gaps[gapIndex]?.hasComment !== false
	) {
		return false;
	}

	if (previous.node.type !== 'VariableDeclaration' || previous.node.declarations.length !== 1) {
		return false;
	}

	const [declaration] = previous.node.declarations;
	const value = declaration?.init ? unwrapAwait(declaration.init) : undefined;

	if (declaration?.id.type !== 'Identifier' || (value?.type !== 'CallExpression' && value?.type !== 'NewExpression')) {
		return false;
	}

	const { name } = declaration.id;
	const receiver = readDirectReceiver(next.node);

	// A direct call joins even when it asserts or guards, and a longer chain that calls either keeps its gap.
	if (receiver?.length === 1 && receiver[0] === name) {
		return true;
	}

	const chain = readChainRoot(next.node);
	const { assertionRoots, guardRoots } = context.environment;

	return chain?.root === name && (chain.called.length === 1 || !chain.called.some((called) => assertionRoots.has(called) || guardRoots.has(called)));
};

export default createKeepRule({
	name: 'keep-initialization-with-calls',
	readsOthers: true,
	description: 'Remove the blank line between a single-line initialization that opens a stanza and a call or call chain on the initialized name.',
	message: 'Remove the blank line between this initialization and its call.',
	pairs,

	claim: (container, gapIndex, context) => {
		const above = container.gaps[gapIndex - 1];

		if (
			above !== undefined &&
			(((!above.isBlank || above.blankRange === undefined) && !context.isPlannedSeparation(gapIndex - 1)) ||
				above.hasComment ||
				context.isKept(gapIndex - 1) ||
				context.isHeldByRun(gapIndex - 1))
		) {
			return false;
		}

		return pairs(container, gapIndex, context);
	},
});
