import type { TSESTree } from '@typescript-eslint/utils';

import type { Reading } from './claimTypes.ts';
import { range } from './range.ts';
import { sharesReturnValue } from './returnValues.ts';
import { isImport, isJump, readDirectReceiver, unwrapExpression } from './syntax.ts';
import { holdsTwoSingleLineUnits } from './twoUnits.ts';
import type { Container, ContainerKind } from './types.ts';

const judgedKinds: ReadonlySet<ContainerKind> = new Set(['program', 'block', 'switch-case']);

/** Tells whether a `break` closes a `case`, which ends the section and not the logic above it. */
function closesCase(container: Container, gapIndex: number, node: TSESTree.BreakStatement): boolean {
	if (node.label !== null || gapIndex + 2 !== container.units.length) {
		return false;
	}

	if (container.kind === 'switch-case') {
		return true;
	}

	const parent = container.node.parent;

	return container.kind === 'block' && parent?.type === 'SwitchCase' && parent.consequent.length === 1;
}

/** Tells whether the unit below a gap is a jump that `separate-jump-statements` judges: a labeled jump and the `break` that closes a case are not. */
function isJudgedJump(container: Container, gapIndex: number): boolean {
	const next = container.units[gapIndex + 1];

	if (!judgedKinds.has(container.kind) || next === undefined || !isJump(next.node)) {
		return false;
	}

	const jump = next.node;
	const isLabeled = (jump.type === 'BreakStatement' || jump.type === 'ContinueStatement') && jump.label !== null;

	return !isLabeled && !(jump.type === 'BreakStatement' && closesCase(container, gapIndex, jump));
}

/** The receiver and the return are siblings in one scope, so the same direct name denotes the same binding. */
function asksAboveReturn(
	container: Container,
	reading: Reading,
	start: number,
	end: number,
	value: TSESTree.Expression,
	multiline: boolean,
): boolean {
	const { environment, valueReferences } = reading;

	if (multiline) {
		const result = unwrapExpression(value);

		return (
			environment.returnGaps !== 'unrelated' ||
			result.type !== 'Identifier' ||
			!container.units.slice(start, end).every((unit) => {
				const receiver = readDirectReceiver(unit.node);
				return !unit.isMultiLine && receiver?.length === 1 && receiver[0] === result.name;
			})
		);
	}

	return !sharesReturnValue(
		container.units.slice(start, end).map((unit) => unit.node),
		value,
		valueReferences,
	);
}

/**
 * Reads, for each unit, whether a judged jump asks for a blank line above it.
 * A stanza ends at a gap the caller sets apart, at an import and at a jump that asks for a blank line itself.
 * A gap in `gathered` counts as tight, and it puts the unit below it on a line of its own.
 */
export function readAskingJumps(
	container: Container,
	reading: Reading,
	isSetApart: (gapIndex: number) => boolean,
	gathered: ReadonlySet<number>,
): boolean[] {
	const asks: boolean[] = [];
	const starts: number[] = [];

	container.units.forEach(({ node }, index) => {
		const gapIndex = index - 1;
		const previous = container.units[gapIndex];
		const previousStart = starts[gapIndex];

		asks.push(false);

		if (
			previous === undefined ||
			previousStart === undefined ||
			(previous.isHeader && holdsTwoSingleLineUnits(container)) ||
			isImport(previous.node) ||
			isSetApart(gapIndex)
		) {
			starts.push(index);
			return;
		}

		if (!isJudgedJump(container, gapIndex)) {
			starts.push(previousStart);
			return;
		}

		const first = container.units[previousStart];

		const spansTwoLines =
			first !== undefined && (previous.lastLine > first.firstLine || range(previousStart, gapIndex).some((gap) => gathered.has(gap)));

		if (spansTwoLines || !container.gaps[gapIndex]?.isJoined) {
			asks[index] =
				reading.environment.returnGaps !== 'multiline' && node.type === 'ReturnStatement' && node.argument !== null
					? asksAboveReturn(container, reading, previousStart, index, node.argument, spansTwoLines)
					: spansTwoLines;
		}

		starts.push(asks[index] ? index : previousStart);
	});

	return asks;
}

/**
 * Reads the jumps `separate-jump-statements` asks above, as that rule reads them:
 * a blank line a keep rule removes reads as gone already, and a gap another rule asks for ends the stanza.
 */
export function readJumpAsks(
	container: Container,
	reading: Reading,
	isKept: (gapIndex: number) => boolean,
	isClaimed: (gapIndex: number) => boolean,
): boolean[] {
	const kept = new Set(container.gaps.flatMap((gap, index) => (gap.isBlank && isKept(index) ? [index] : [])));
	return readAskingJumps(container, reading, (index) => (container.gaps[index]?.isBlank === true && !kept.has(index)) || isClaimed(index), kept);
}
