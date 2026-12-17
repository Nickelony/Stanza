import type { TSESLint, TSESTree } from '@typescript-eslint/utils';

import { isGluedPair } from './gluing.ts';
import { readFileHeader } from './header.ts';
import { readDecoratorAboveExport, readDocumented } from './jsdoc.ts';
import { readSuppressions } from './regions.ts';
import type { Container, ContainerKind, Gap, Unit } from './types.ts';

type Node = TSESTree.Node;
type SourceCode = Readonly<TSESLint.SourceCode>;

/** Reads the first line of a unit: a decorator written above `export` starts the unit, though the export node's own range leaves it out. */
function readFirstLine(node: Node): number {
	return readDecoratorAboveExport(node)?.loc.start.line ?? node.loc.start.line;
}

function createUnit(node: Node, overrides: Partial<Unit> = {}): Unit {
	const { end } = node.loc;
	const firstLine = readFirstLine(node);

	return {
		node,
		firstLine,
		lastLine: end.line,
		isMultiLine: firstLine !== end.line,
		isShebang: false,
		isHeader: false,
		isText: false,
		jsxLeadLine: undefined,
		jsxLeadTexts: [],
		...overrides,
	};
}

/** Tells whether a JSX child is a `{/* note *\/}` comment. */
function isJsxComment(node: Node): boolean {
	return node.type === 'JSXExpressionContainer' && node.expression.type === 'JSXEmptyExpression';
}

/** Tells whether a JSX child is `{' '}`, which Prettier reads as a space of the text. */
function isJsxSpace(node: Node): boolean {
	return node.type === 'JSXExpressionContainer' && node.expression.type === 'Literal' && node.expression.value === ' ';
}

/** A parser can decode an entity to whitespace, so only physical line breaks and indentation in the source count as layout. */
export function isJsxLayout(child: TSESTree.JSXChild, sourceCode: SourceCode): boolean {
	return child.type === 'JSXText' && /^[ \t]*(?:\r?\n[ \t]*)+$/.test(sourceCode.text.slice(child.range[0], child.range[1]));
}

/** Builds the units of a JSX element: line breaks between children are insignificant, text is content. */
function createJsxUnits(children: readonly TSESTree.JSXChild[], sourceCode: SourceCode): Unit[] {
	const units: Unit[] = [];

	for (const child of children) {
		if (isJsxLayout(child, sourceCode)) {
			continue;
		}

		units.push(createUnit(child, { isText: child.type === 'JSXText' || isJsxSpace(child) }));
	}

	const merged: Unit[] = [];

	for (const unit of units.toReversed()) {
		const following = merged.at(-1);

		if (
			isJsxComment(unit.node) &&
			following !== undefined &&
			!following.isText &&
			(following.jsxLeadLine ?? following.firstLine) - unit.lastLine <= 1
		) {
			merged[merged.length - 1] = {
				...following,
				jsxLeadLine: unit.firstLine,
				jsxLeadTexts: [...sourceCode.getCommentsInside(unit.node).map((comment) => comment.value), ...following.jsxLeadTexts],
			};

			continue;
		}

		merged.push(unit);
	}

	return merged.reverse();
}

/** Reads the text of the shebang line, which is no node and so needs a unit of its own. */
function createShebangUnit(program: TSESTree.Program, sourceCode: SourceCode): Unit | undefined {
	if (!sourceCode.text.startsWith('#!')) {
		return undefined;
	}

	return createUnit(program, { firstLine: 1, lastLine: 1, isMultiLine: false, isShebang: true });
}

/** Reads the comments that open a file above its first statement, as a unit of their own, or undefined when the file has no header. */
function createHeaderUnit(program: TSESTree.Program, sourceCode: SourceCode, gone: ReadonlySet<number>): Unit | undefined {
	const header = readFileHeader(program, sourceCode, gone);
	return header && createUnit(program, { firstLine: header.firstLine, lastLine: header.lastLine, isMultiLine: false, isHeader: true });
}

interface Members {
	readonly kind: ContainerKind;
	readonly units: Unit[];
}

/** Tells whether a declaration opens the head of a loop, as the `init` of a `for` or the `left` of a `for-in` or `for-of`, where no blank line may stand. */
function isLoopHead(node: TSESTree.VariableDeclaration): boolean {
	const { parent } = node;

	return (
		(parent.type === 'ForStatement' && parent.init === node) ||
		((parent.type === 'ForInStatement' || parent.type === 'ForOfStatement') && parent.left === node)
	);
}

/** Reads the units of the declarators of a declaration that declares more than one, or undefined for any other node and for the head of a loop. */
function readDeclarators(node: Node): Members | undefined {
	return node.type === 'VariableDeclaration' && !isLoopHead(node)
		? { kind: 'declarators', units: node.declarations.map((child) => createUnit(child)) }
		: undefined;
}

/** Reads the units of the nodes that hold the elements of a list, or undefined for any other node. */
function readElements(node: Node): Members | undefined {
	switch (node.type) {
		case 'ObjectExpression':
			return { kind: 'object', units: node.properties.map((child) => createUnit(child)) };

		case 'ArrayExpression':
			return { kind: 'array', units: node.elements.flatMap((child) => (child === null ? [] : [createUnit(child)])) };

		case 'TSEnumDeclaration':
			// A parser older than the enum body node keeps the members on the declaration.
			return {
				kind: 'enum',
				units: (node.body?.members ?? (node as { members?: TSESTree.TSEnumMember[] }).members ?? []).map((child) => createUnit(child)),
			};

		case 'CallExpression':
		case 'NewExpression':
			return { kind: 'arguments', units: node.arguments.map((child) => createUnit(child)) };

		case 'FunctionDeclaration':
		case 'FunctionExpression':
		case 'ArrowFunctionExpression':
		case 'TSDeclareFunction':
		case 'TSEmptyBodyFunctionExpression':
		case 'TSFunctionType':
		case 'TSConstructorType':
		case 'TSMethodSignature':
		case 'TSCallSignatureDeclaration':
		case 'TSConstructSignatureDeclaration':
			return { kind: 'parameters', units: node.params.map((child) => createUnit(child)) };

		default:
			return undefined;
	}
}

/** Reads the units of the nodes that hold siblings, or undefined for any other node; the `gone` lines are left out of the file header. */
function readMembers(node: Node, sourceCode: SourceCode, gone: ReadonlySet<number>): Members | undefined {
	switch (node.type) {
		case 'Program': {
			const shebang = createShebangUnit(node, sourceCode);
			const header = createHeaderUnit(node, sourceCode, gone);

			return { kind: 'program', units: [...(shebang ? [shebang] : []), ...(header ? [header] : []), ...node.body.map((child) => createUnit(child))] };
		}

		case 'BlockStatement':
			return { kind: 'block', units: node.body.map((child) => createUnit(child)) };

		case 'StaticBlock':
			return { kind: 'static-block', units: node.body.map((child) => createUnit(child)) };

		case 'TSModuleBlock':
			return { kind: 'module-block', units: node.body.map((child) => createUnit(child)) };

		case 'ClassBody':
			return { kind: 'class-body', units: node.body.map((child) => createUnit(child)) };

		case 'TSInterfaceBody':
			return { kind: 'interface-body', units: node.body.map((child) => createUnit(child)) };

		case 'TSTypeLiteral':
			return { kind: 'type-literal', units: node.members.map((child) => createUnit(child)) };

		case 'SwitchStatement':
			return { kind: 'switch', units: node.cases.map((child) => createUnit(child)) };

		case 'SwitchCase':
			return { kind: 'switch-case', units: node.consequent.map((child) => createUnit(child)) };

		case 'JSXElement':
		case 'JSXFragment':
			return { kind: 'jsx', units: createJsxUnits(node.children, sourceCode) };

		default:
			return undefined;
	}
}

/** Reads the line ending the file uses at an index, so a fix keeps a CRLF file CRLF. */
function readLineEnding(text: string, lineStart: number): string {
	return text.slice(lineStart - 2, lineStart) === '\r\n' ? '\r\n' : '\n';
}

/**
 * Reads every comment between two siblings, including one before the separating comma.
 * The parser puts a `,` or `;` inside the previous node for a type member, a class property and a statement,
 * so the comments before that last token are read too.
 */
function readCommentsBetween(sourceCode: SourceCode, previous: Unit, next: Unit): TSESTree.Comment[] {
	// The comments of the header are the header, so no gap holds them.
	if (next.isHeader) {
		return [];
	}

	if (previous.isHeader) {
		return sourceCode.getCommentsBefore(next.node).filter((comment) => comment.loc.start.line > previous.lastLine);
	}

	if (previous.isShebang) {
		return sourceCode.getCommentsBefore(next.node);
	}

	const lastToken = sourceCode.getLastToken(previous.node);

	// A lone `;` is a unit of its own, so the comments before it stand in the gap above it, not in this one.
	const isLoneToken = lastToken === sourceCode.getFirstToken(previous.node);
	const hasSeparator = lastToken !== null && !isLoneToken && (lastToken.value === ',' || lastToken.value === ';');
	const separatorComments = hasSeparator ? sourceCode.getCommentsBefore(lastToken) : [];

	// A comment among the decorators above an export belongs to the unit, whose range leaves them out.
	const unitStart = readDecoratorAboveExport(next.node)?.range[0] ?? Infinity;

	return [
		...separatorComments,

		...sourceCode
			.getTokensBetween(previous.node, next.node, { includeComments: true })
			.filter((token): token is TSESTree.Comment => (token.type === 'Block' || token.type === 'Line') && token.range[0] < unitStart),
	];
}

/** Tells whether a comment leads the declaration of the unit below it whatever blank lines stand between them, as a JSDoc block that the rule of its gap keeps there does. */
export type KeptJsdoc = (comment: TSESTree.Comment) => boolean;

/**
 * Reads the facts of the gap between two neighbors; comments that start on the previous unit's last line trail it.
 * A JSDoc block that `isKept` names leads its declaration across the blank lines below it, as the text its rule writes does,
 * and across the `skipped` comments that a fix removes.
 */
function createGap(
	sourceCode: SourceCode,
	container: Container,
	previous: Unit,
	next: Unit,
	isKept: KeptJsdoc | undefined,
	skipped: ReadonlySet<TSESTree.Comment>,
): Gap {
	const between = container.kind === 'jsx' ? [] : readCommentsBetween(sourceCode, previous, next);
	let leadingComments: TSESTree.Comment[] = [];

	const last = between.filter((comment) => !skipped.has(comment)).at(-1);
	const documented = isKept !== undefined && last !== undefined && isKept(last) ? readDocumented(last, sourceCode, skipped) : undefined;

	const keptComment =
		documented?.node === next.node && documented.firstToken.loc.start.line === (next.jsxLeadLine ?? next.firstLine) ? last : undefined;

	let leadLine = next.jsxLeadLine ?? next.firstLine;

	for (const comment of between.toReversed()) {
		// A removed comment below a kept block goes with the block, whatever blank lines stand beside it.
		const leadsAcross = comment === keptComment || (keptComment !== undefined && skipped.has(comment));

		if (comment.loc.start.line <= previous.lastLine || (leadLine - comment.loc.end.line > 1 && !leadsAcross)) {
			break;
		}

		leadingComments.unshift(comment);
		leadLine = comment.loc.start.line;
	}

	let previousEnd = previous.lastLine;

	for (const comment of between) {
		if (comment.loc.start.line <= previous.lastLine) {
			previousEnd = Math.max(previousEnd, comment.loc.end.line);
		}
	}

	// A header that ends above the run of comments that opens a suppression block takes its blank line directly below it,
	// whatever blank line stands inside the block, and the run leads the unit below as a whole.
	const openingRun = previous.isHeader ? readOpeningRun(sourceCode, between, previousEnd) : undefined;

	if (openingRun !== undefined) {
		leadingComments = openingRun;
		leadLine = previousEnd + 1;
	}

	const insertAt = sourceCode.getIndexFromLoc({ line: leadLine, column: 0 });
	const isBlank = leadLine - previousEnd >= 2;
	const blankStart = isBlank ? sourceCode.getIndexFromLoc({ line: previousEnd + 1, column: 0 }) : insertAt;

	return {
		leadingComments,
		comments: between,
		hasComment: between.length > 0,
		isBlank,
		isJoined: leadLine - previousEnd <= 0 || isGluedPair(container, previous, next),
		insertAt,
		blankRange: isBlank && /^\s*$/.test(sourceCode.text.slice(blankStart, insertAt)) ? [blankStart, insertAt] : undefined,
		eol: readLineEnding(sourceCode.text, insertAt),
	};
}

/** Reads the run of comments that starts directly below `end` when it holds the opening comment of a suppression block. */
function readOpeningRun(sourceCode: SourceCode, comments: readonly TSESTree.Comment[], end: number): TSESTree.Comment[] | undefined {
	const openers = new Set(readSuppressions(sourceCode).regions.map((block) => block.start.comment));
	const run: TSESTree.Comment[] = [];

	let line = end;

	for (const comment of comments) {
		if (comment.loc.start.line <= end) {
			continue;
		}

		if (comment.loc.start.line !== line + 1) {
			break;
		}

		run.push(comment);
		line = comment.loc.end.line;
	}

	return run.some((comment) => openers.has(comment)) ? run : undefined;
}

export function* walkNodes(sourceCode: SourceCode): Generator<Node> {
	const pending: Node[] = [sourceCode.ast];

	for (let node = pending.pop(); node !== undefined; node = pending.pop()) {
		yield node;

		for (const key of sourceCode.visitorKeys[node.type] ?? []) {
			const child: unknown = (node as unknown as Record<string, unknown>)[key];

			for (const item of Array.isArray(child) ? child : [child]) {
				if (typeof item === 'object' && item !== null && typeof (item as Node).type === 'string') {
					pending.push(item as Node);
				}
			}
		}
	}
}

/**
 * Reads every container of a file with at least two units, and the gaps between those units; the lists and the declarators are read only when asked for.
 * `isKept` names the JSDoc blocks that lead their declaration, so a gap reads the text the rule that keeps them writes;
 * `skipped` names the comments a fix removes, which such a block leads across, and `gone` the lines of the empty regions a fix removes, which the file header is read without.
 */
export function collectContainers(
	sourceCode: SourceCode,
	includeLists: boolean,
	isKept?: KeptJsdoc,
	skipped: ReadonlySet<TSESTree.Comment> = new Set(),
	gone: ReadonlySet<number> = new Set(),
	includeDeclarators = false,
): Container[] {
	const containers: Container[] = [];

	for (const node of walkNodes(sourceCode)) {
		const members =
			readMembers(node, sourceCode, gone) ??
			(includeLists ? readElements(node) : undefined) ??
			(includeDeclarators ? readDeclarators(node) : undefined);

		if (members === undefined || members.units.length < 2) {
			continue;
		}

		const gaps: Gap[] = [];
		const container: Container = { kind: members.kind, node, units: members.units, gaps };

		members.units.forEach((next, index) => {
			const previous = members.units[index - 1];

			if (previous !== undefined) {
				gaps.push(createGap(sourceCode, container, previous, next, isKept, skipped));
			}
		});

		containers.push(container);
	}

	return containers;
}
