import type { TSESLint, TSESTree } from '@typescript-eslint/utils';

import { isFileLevelComment, isJsDocBlock } from './comments.ts';

type Comment = TSESTree.Comment;
type Node = TSESTree.Node;
type SourceCode = Readonly<TSESLint.SourceCode>;

/** Tells whether a unit of a container is a declaration that can carry a JSDoc block: a statement, a member of a type or a property of an object. */
export function isDocumentable(node: Node): boolean {
	switch (node.type) {
		case 'FunctionDeclaration':
		case 'TSDeclareFunction':
		case 'ClassDeclaration':
		case 'TSInterfaceDeclaration':
		case 'TSTypeAliasDeclaration':
		case 'TSEnumDeclaration':
		case 'TSModuleDeclaration':
		case 'ExportDefaultDeclaration':
		case 'MethodDefinition':
		case 'TSAbstractMethodDefinition':
		case 'PropertyDefinition':
		case 'TSAbstractPropertyDefinition':
		case 'AccessorProperty':
		case 'TSAbstractAccessorProperty':
		case 'TSIndexSignature':
		case 'TSPropertySignature':
		case 'TSMethodSignature':
		case 'TSCallSignatureDeclaration':
		case 'TSConstructSignatureDeclaration':
		case 'TSEnumMember':
			return true;

		case 'VariableDeclaration':
			// No documentation tool reads a block in the head of a loop.
			return node.parent.type !== 'ForStatement' && node.parent.type !== 'ForInStatement' && node.parent.type !== 'ForOfStatement';

		case 'ExportNamedDeclaration':
			return node.declaration !== null;

		case 'Property':
			return node.parent.type === 'ObjectExpression';

		default:
			return false;
	}
}

/** Reads the first decorator written above `export`, as in `@Component() export class A {}`, or undefined for any other node. */
export function readDecoratorAboveExport(node: Node): TSESTree.Decorator | undefined {
	if ((node.type === 'ExportNamedDeclaration' || node.type === 'ExportDefaultDeclaration') && node.declaration?.type === 'ClassDeclaration') {
		return node.declaration.decorators?.find((decorator) => decorator.range[0] < node.range[0]);
	}

	return undefined;
}

/** Reads the export that a decorator written above `export` opens, as in `@Component() export class A {}`, which the export node's own range leaves out. */
function readExportOfDecorator(container: Node, index: number, sourceCode: SourceCode): Node | undefined {
	for (const key of sourceCode.visitorKeys[container.type] ?? []) {
		const child: unknown = (container as unknown as Record<string, unknown>)[key];

		for (const item of Array.isArray(child) ? child : [child]) {
			const node = item as Node | null;

			if (
				(node?.type === 'ExportNamedDeclaration' || node?.type === 'ExportDefaultDeclaration') &&
				node.declaration?.type === 'ClassDeclaration' &&
				node.declaration.decorators?.some((decorator) => decorator.range[0] === index)
			) {
				return node;
			}
		}
	}

	return undefined;
}

/** Climbs from the deepest node at an index to the outermost node that starts there, which is the unit of its container. */
function readOutermostNodeAt(sourceCode: SourceCode, index: number): Node | undefined {
	let node: Node | null | undefined = sourceCode.getNodeByRangeIndex(index);

	if (node !== null && node.range[0] !== index) {
		return readExportOfDecorator(node, index, sourceCode);
	}

	while (node?.parent !== undefined && node.parent !== null && node.parent.type !== 'Program' && node.parent.range[0] === index) {
		node = node.parent;
	}

	return node ?? undefined;
}

/** A declaration with the first token that follows its JSDoc block, which a decorator above `export` puts before the node's own start. */
export interface Documented {
	readonly node: Node;
	readonly firstToken: TSESTree.Token;
}

/**
 * Reads the declaration a JSDoc block documents, or undefined when the block documents none.
 * A block documents the declaration whose first token follows it with only whitespace between them.
 * A block that trails code on its first line, one that another comment follows, a block that names the file, a tool directive such as `@ts-ignore` behind the two stars
 * and one above anything but a declaration, a member or a property document nothing.
 * `skipped` names the comments that a fix removes, such as the markers of an empty region, which the block then documents across.
 */
export function readDocumented(comment: Comment, sourceCode: SourceCode, skipped: ReadonlySet<Comment> = new Set()): Documented | undefined {
	if (!isJsDocBlock(comment) || isFileLevelComment(comment)) {
		return undefined;
	}

	const before = sourceCode.getTokenBefore(comment);

	if (before !== null && before.loc.end.line === comment.loc.start.line) {
		return undefined;
	}

	let next = sourceCode.getTokenAfter(comment, { includeComments: true });

	while (next !== null && (next.type === 'Block' || next.type === 'Line') && skipped.has(next)) {
		next = sourceCode.getTokenAfter(next, { includeComments: true });
	}

	if (next === null || next.type === 'Block' || next.type === 'Line') {
		return undefined;
	}

	const node = readOutermostNodeAt(sourceCode, next.range[0]);

	if (node === undefined || !isDocumentable(node)) {
		return undefined;
	}

	// A block below a decorator is left alone, as it is above a class without `export`.
	if ((readDecoratorAboveExport(node)?.range[0] ?? Infinity) < comment.range[0]) {
		return undefined;
	}

	return { node, firstToken: next };
}
