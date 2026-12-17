import type { TSESLint, TSESTree } from '@typescript-eslint/utils';

import { isFileDirective, isFileLevelComment, isJsDocBlock, isToolDirective } from './comments.ts';
import { readRegions, readSuppressions } from './regions.ts';
import { isDirective, isImport, unwrapExport } from './syntax.ts';

type Comment = TSESTree.Comment;
type Node = TSESTree.Node;

/** The lines of the comments that open a file and stand directly above its first statement. */
export interface FileHeader {
	readonly firstLine: number;
	readonly lastLine: number;
}

/** Tells whether a statement imports a module or re-exports one, which a header above it never describes. */
function linksModule(node: Node): boolean {
	return isImport(node) || node.type === 'ExportAllDeclaration' || (node.type === 'ExportNamedDeclaration' && node.source !== null);
}

function isDeclaration(node: Node): boolean {
	switch (unwrapExport(node).type) {
		case 'FunctionDeclaration':
		case 'TSDeclareFunction':
		case 'ClassDeclaration':
		case 'VariableDeclaration':
		case 'TSInterfaceDeclaration':
		case 'TSTypeAliasDeclaration':
		case 'TSEnumDeclaration':
		case 'TSModuleDeclaration':
			return true;

		default:
			return false;
	}
}

/** Tells whether a comment above the first statement belongs to that statement: a directive for its line, or the JSDoc block of a declaration. */
function belongsToStatement(comment: Comment, first: Node): boolean {
	if (isToolDirective(comment.value) && !isFileDirective(comment)) {
		return true;
	}

	return isJsDocBlock(comment) && !isFileLevelComment(comment) && isDeclaration(first);
}

/**
 * Reads the header of a file: the first run of comments above its first statement, whatever the gap below it holds.
 *
 * A blank line ends the run. A run that touches the statement gives up the comments that belong to it:
 * a tool directive for its line, and the JSDoc block of a declaration.
 * Plain comments are a header above an import, a re-export or a directive of the prologue; above any other statement they may describe it,
 * so the header there ends at the last comment that names the file, as `isFileLevelComment` reads it.
 * The header ends above the first comment of the run that opens a suppression block, whether or not a blank line stands below it.
 * A run that holds a paired region marker above that block is no header: its comments lead the statement, and the region rules judge the marker.
 * The `gone` lines are the empty regions a fix removes, so the header is read as the removal leaves it.
 */
export function readFileHeader(
	program: TSESTree.Program,
	sourceCode: Readonly<TSESLint.SourceCode>,
	gone: ReadonlySet<number> = new Set(),
): FileHeader | undefined {
	const first = program.body[0];

	if (first === undefined) {
		return undefined;
	}

	const comments = sourceCode
		.getCommentsBefore(first)
		.filter((comment) => (comment.type === 'Block' || comment.type === 'Line') && !gone.has(comment.loc.start.line));

	// The lines between two comments are blank or gone, so any line that stays is a blank line.
	const isApart = (upper: number, lower: number): boolean =>
		Array.from({ length: lower - upper - 1 }, (_, offset) => upper + 1 + offset).some((line) => !gone.has(line));

	const breakAt = comments.findIndex((comment, index) => {
		const next = comments[index + 1];
		return next !== undefined && isApart(comment.loc.end.line, next.loc.start.line);
	});

	const run = breakAt === -1 ? comments : comments.slice(0, breakAt + 1);
	const lastOfRun = run.at(-1);

	if (lastOfRun === undefined) {
		return undefined;
	}

	const openers = new Set(readSuppressions(sourceCode).regions.map((block) => block.start.comment));

	// The comment that opens a block stays with the block, and so do the comments below it, so the header ends above the first opening comment of the run.
	const cut = run.findIndex((comment) => openers.has(comment));

	let count = cut === -1 ? run.length : cut;

	// A run that holds a paired region marker above the block is no header, so its gap stays as written, as ZA0022 keeps one with a `#region`.
	if (run.slice(0, count).some((comment) => readRegions(sourceCode).paired.has(comment))) {
		return undefined;
	}

	if (cut === -1 && breakAt === -1 && !isApart(lastOfRun.loc.end.line, first.loc.start.line)) {
		while (count > 0 && belongsToStatement(run[count - 1] as Comment, first)) {
			count -= 1;
		}
	}

	if (!linksModule(first) && !isDirective(first)) {
		count = run.slice(0, count).findLastIndex(isFileLevelComment) + 1;
	}

	const last = run[count - 1];

	if (last === undefined) {
		return undefined;
	}

	return { firstLine: (run[0] as Comment).loc.start.line, lastLine: last.loc.end.line };
}
