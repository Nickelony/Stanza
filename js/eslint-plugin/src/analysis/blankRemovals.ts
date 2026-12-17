import type { TSESLint, TSESTree } from '@typescript-eslint/utils';

import { readBlankLinesBetween } from './blankLines.ts';
import { isJsxLayout, walkNodes } from './containers.ts';
import { readDocumented } from './jsdoc.ts';

type SourceCode = Readonly<TSESLint.SourceCode>;

/** A directive that names the line below it, as ESLint and oxlint read it in either kind of comment: the word, then whitespace or the comment's end. */
const nextLineDirective = /^\s*(?:eslint|oxlint)-disable-next-line(?:\s|$)/u;

/** Deno reads its directive for the line below only in a line comment. */
const denoDirective = /^\s*deno-lint-ignore(?:\s|$)/u;

function isNextLineDirective(comment: TSESTree.Comment): boolean {
	return nextLineDirective.test(comment.value) || (comment.type === 'Line' && denoDirective.test(comment.value));
}

/** The blank lines a rule that stands outside the owner order removes, with the position its report stands at. */
export interface BlankRemoval {
	readonly range: readonly [number, number];
	readonly loc: TSESTree.SourceLocation;
}

/** Reads the blank lines between two decorators, and between the last decorator and what follows it, where no comment stands. */
export function readDecoratorRemovals(sourceCode: SourceCode): BlankRemoval[] {
	return [...walkNodes(sourceCode)].flatMap((node) => {
		const decorators = 'decorators' in node ? (node.decorators as TSESTree.Decorator[] | undefined) : undefined;

		return (decorators ?? []).flatMap((decorator, index): BlankRemoval[] => {
			// A comment between the decorator and what follows it stays where the author wrote it, with its blank lines.
			// A comment that trails the decorator on its line is not in the gap, as in the Python port,
			// except a directive for the next line, which would move onto the declaration with the gap gone.
			const next = decorators?.[index + 1] ?? sourceCode.getTokenAfter(decorator);
			const line = decorator.loc.end.line;

			let start = decorator.range[1];
			let after = sourceCode.getTokenAfter(decorator, { includeComments: true });

			while (
				after !== null &&
				(after.type === 'Line' || after.type === 'Block') &&
				after.loc.start.line === line &&
				after.loc.end.line === line &&
				!isNextLineDirective(after)
			) {
				start = after.range[1];
				after = sourceCode.getTokenAfter(after, { includeComments: true });
			}

			if (next === null || after === null || after.range[0] !== next.range[0]) {
				return [];
			}

			// The report starts at the decorator, so a directive above it or on its first line silences it, as ESLint users write one.
			const range = readBlankLinesBetween(sourceCode.text, start, next.range[0]);
			return range === undefined ? [] : [{ range, loc: decorator.loc }];
		});
	});
}

/** Reads the blank lines between the tags of a JSX element without text and its first and last child. */
export function readJsxPaddingRemovals(sourceCode: SourceCode): BlankRemoval[] {
	return [...walkNodes(sourceCode)].flatMap((node) => {
		if (node.type !== 'JSXElement' && node.type !== 'JSXFragment') {
			return [];
		}

		const { children } = node;

		// Text of the element's own keeps its whitespace as part of its content, and an element of whitespace alone has no child to pad.
		if (
			children.some((child) => child.type === 'JSXText' && !isJsxLayout(child, sourceCode)) ||
			children.every((child) => child.type === 'JSXText')
		) {
			return [];
		}

		return [...new Set([children[0], children.at(-1)])].flatMap((edge): BlankRemoval[] => {
			const range =
				edge !== undefined && isJsxLayout(edge, sourceCode) ? readBlankLinesBetween(sourceCode.text, edge.range[0], edge.range[1]) : undefined;

			return range === undefined ? [] : [{ range, loc: { start: sourceCode.getLocFromIndex(range[0]), end: sourceCode.getLocFromIndex(range[1]) } }];
		});
	});
}

/** Reads the blank lines between a JSDoc block and the declaration it documents; `skipped` names the comments a fix removes, which the block leads across. */
export function readJsdocRemovals(sourceCode: SourceCode, skipped: ReadonlySet<TSESTree.Comment>): BlankRemoval[] {
	return sourceCode.getAllComments().flatMap((comment): BlankRemoval[] => {
		const documented = readDocumented(comment, sourceCode, skipped);

		if (documented === undefined || documented.firstToken.loc.start.line - comment.loc.end.line < 2) {
			return [];
		}

		// The removal of an empty region between them takes the blank lines too, so the block meets its declaration in that one fix.
		if (sourceCode.getCommentsAfter(comment).some((after) => skipped.has(after))) {
			return [];
		}

		const start = sourceCode.getIndexFromLoc({ line: comment.loc.end.line + 1, column: 0 });
		const end = sourceCode.getIndexFromLoc({ line: documented.firstToken.loc.start.line, column: 0 });

		return [{ range: [start, end], loc: comment.loc }];
	});
}
