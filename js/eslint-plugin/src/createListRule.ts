import { createAddRule } from './createAddRule.ts';
import { createRemoveRule } from './createRemoveRule.ts';

import { readTightGaps } from './analysis/tightGaps.ts';

const lists = {
	object: 'object-members',
	array: 'array-elements',
	enum: 'enum-members',
	arguments: 'arguments',
	parameters: 'parameters',
} as const;

export function createListSeparator(kind: keyof typeof lists) {
	const name = lists[kind];
	const plural = name.replace('-', ' ');

	return createAddRule({
		name: `separate-multi-line-${name}`,
		description: `Separate neighboring ${plural} when either spans more than one line.`,
		message: `Add a blank line between this multi-line ${plural.slice(0, -1)} and its neighbor.`,

		createClaim: () => (container, gapIndex) =>
			container.kind === kind && (container.units[gapIndex]?.isMultiLine === true || container.units[gapIndex + 1]?.isMultiLine === true),
	});
}

export function createListRemover(kind: keyof typeof lists) {
	const name = lists[kind];
	const plural = name.replace('-', ' ');

	return createRemoveRule({
		name: `keep-single-line-${name}-together`,
		description: `Remove the blank line between two single-line ${plural}.`,
		message: `Remove this blank line between two single-line ${plural}.`,
		createRemoval: () => (container, context) => (container.kind === kind ? readTightGaps(container, context, 'single-line') : []),
	});
}
