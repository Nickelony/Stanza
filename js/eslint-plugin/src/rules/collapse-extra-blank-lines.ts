import type { TSESTree } from '@typescript-eslint/utils';

import { readJsdocRemovals, readJsxPaddingRemovals, type BlankRemoval } from '../analysis/blankRemovals.ts';
import { walkNodes } from '../analysis/containers.ts';
import { collapseRuleName, decoratorRuleName, jsdocRuleName, jsxPaddingRuleName, type RuleName } from '../analysis/ruleNames.ts';
import { registerClaimant, type Session } from '../analysis/session.ts';
import { createRule } from '../createRule.ts';

/** A run of two or more blank lines: the line break that ends the line above it, then each blank line with its own line break. */
const runPattern = /\n((?:[ \t\f\v\u00a0\ufeff]*\r?\n){2,})/g;

// JSX text can hold nonbreaking spaces and other characters that count as whitespace between tokens.
const jsxRunPattern = /\n((?:[ \t]*\r?\n){2,})/g;

/** Reads the ranges of the extra blank lines of each run in a stretch of whitespace, which are all of a run's lines but the last. */
function readExtraLines(text: string, start: number, end: number, jsx: boolean): [number, number][] {
	// The start of the file is the start of a line, as a line break before it would make it.
	const stretch = start === 0 ? `\n${text.slice(start, end)}` : text.slice(start, end);
	const shift = start === 0 ? start - 1 : start;

	return [...stretch.matchAll(jsx ? jsxRunPattern : runPattern)].map((match) => {
		const run = match[1] ?? '';
		const runStart = (match.index ?? 0) + 1;
		const lastLine = run.lastIndexOf('\n', run.length - 2) + 1;

		return [shift + runStart, shift + runStart + lastLine];
	});
}

/** Reads the ranges of the JSX text that stands among the children of an element or a fragment; the parsers type an attribute string as JSX text too. */
function readChildTexts(sourceCode: Parameters<typeof walkNodes>[0]): Set<number> {
	const starts = new Set<number>();

	for (const node of walkNodes(sourceCode)) {
		if (node.type === 'JSXText' && (node.parent.type === 'JSXElement' || node.parent.type === 'JSXFragment')) {
			starts.add(node.range[0]);
		}
	}

	return starts;
}

/**
 * Reads the blank lines that another enabled rule removes in its own fix: a rule of the remove or keep order, the pair rule,
 * or a rule that removes the blank lines below a JSDoc block or a decorator or the padding of a JSX element, where no directive silences it.
 */
function readOthersRemovals(session: Session, sourceCode: Parameters<typeof walkNodes>[0]): (readonly [number, number])[] {
	const readers: [RuleName, () => readonly BlankRemoval[]][] = [
		[jsdocRuleName, () => readJsdocRemovals(sourceCode, session.readSkippedMarkers())],
		[decoratorRuleName, () => session.getDecoratorRemovals()],
		[jsxPaddingRuleName, () => readJsxPaddingRemovals(sourceCode)],
	];

	const outside = readers.flatMap(([name, read]) =>
		session.isRegistered(name) ? read().flatMap(({ range, loc }) => (session.silences(name, loc.start) ? [] : [range])) : [],
	);

	return [...session.readOwnedRemovals(), ...outside];
}

export default createRule<[], 'extraBlankLines'>({
	name: collapseRuleName,

	meta: {
		type: 'layout',
		docs: { description: 'Remove the blank lines of a run past the first, wherever the run stands.' },
		fixable: 'whitespace',
		messages: { extraBlankLines: 'Remove the extra blank lines of this run, so one blank line is left.' },
		schema: [],
		defaultOptions: [],
	},

	create(context) {
		const { sourceCode } = context;
		const session = registerClaimant(sourceCode, context.id, context.settings, { name: collapseRuleName });

		return {
			// Every rule has registered once the traversal starts, so the run reads which of them remove its lines.
			Program() {
				const { text } = sourceCode;

				const items: (TSESTree.Token | TSESTree.Comment)[] = [...(sourceCode.ast.tokens ?? []), ...sourceCode.getAllComments()];
				const childTexts = readChildTexts(sourceCode);
				const removed = readOthersRemovals(session, sourceCode).sort((first, second) => first[0] - second[0]);

				items.sort((first, second) => first.range[0] - second.range[0]);

				// The text between two tokens is layout, and so is a run of blank lines inside JSX text among children, which JSX drops.
				// A string, a template, an attribute value and a comment hold text, so their blank lines stay.
				const stretches: [number, number][] = [];
				let previousEnd = 0;

				for (const item of items) {
					stretches.push([previousEnd, item.range[0]]);

					if (item.type === 'JSXText' && childTexts.has(item.range[0])) {
						stretches.push([item.range[0], item.range[1]]);
					}

					previousEnd = item.range[1];
				}

				stretches.push([previousEnd, text.length]);

				// The runs come in the order of the text, so one sweep over the removals, sorted by their starts, reads the furthest end of those that start before each run.
				let next = 0;
				let reach = -1;

				for (const [start, end] of stretches) {
					for (const range of readExtraLines(text, start, end, childTexts.has(start))) {
						for (let removal = removed[next]; removal !== undefined && removal[0] <= range[0]; removal = removed[next]) {
							reach = Math.max(reach, removal[1]);
							next += 1;
						}

						// Another rule removes every line of this run in its own fix, so the gap gets one report.
						if (range[1] <= reach) {
							continue;
						}

						context.report({
							loc: { start: sourceCode.getLocFromIndex(range[0]), end: sourceCode.getLocFromIndex(range[1]) },
							messageId: 'extraBlankLines',
							fix: (fixer) => fixer.removeRange(range),
						});
					}
				}
			},
		};
	},
});
