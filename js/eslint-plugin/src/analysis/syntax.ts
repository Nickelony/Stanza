import type { TSESTree } from '@typescript-eslint/utils';

type Node = TSESTree.Node;

/** Strips the wrappers that change a type or a chain but not what a statement does. */
export function unwrapExpression(node: Node): Node {
	let current = node;

	while (
		current.type === 'ChainExpression' ||
		current.type === 'TSAsExpression' ||
		current.type === 'TSNonNullExpression' ||
		current.type === 'TSTypeAssertion' ||
		current.type === 'TSSatisfiesExpression'
	) {
		current = current.expression;
	}

	return current;
}

/** Reads through awaits and the type and chain wrappers between them. */
export function unwrapAwait(node: Node): Node {
	let current = unwrapExpression(node);

	while (current.type === 'AwaitExpression') {
		current = unwrapExpression(current.argument);
	}

	return current;
}

/** Reads the name of a member key, or undefined when it is computed from something other than a literal. */
export function readKeyName(node: Node, computed: boolean): string | undefined {
	if (node.type === 'Identifier' && !computed) {
		return node.name;
	}

	if (node.type === 'PrivateIdentifier') {
		return `#${node.name}`;
	}

	if (node.type === 'Literal' && (typeof node.value === 'string' || typeof node.value === 'number')) {
		return String(node.value);
	}

	return undefined;
}

interface CalleeReading {
	readonly names: string[];
	readonly path: string;
}

/**
 * Reads the names along a callee from left to right, such as `expect`, `rejects` and `toThrow`, and the path that tells two callees apart.
 * The names skip a call in the chain; the path keeps it, so `a().b` and `a.b` differ.
 * A segment is one key, so `x['a.b']` and `x.a.b` differ, and a private name is tagged, so `this.#x` and `this['#x']` differ.
 * Returns undefined when a link has no name.
 */
function readCallee(callee: Node): CalleeReading | undefined {
	const names: string[] = [];
	const path: (string | string[] | null)[] = [];

	let current: Node = callee;

	for (;;) {
		current = unwrapAwait(current);

		if (current.type === 'Identifier' || current.type === 'ThisExpression' || current.type === 'Super') {
			const name = current.type === 'Identifier' ? current.name : current.type === 'Super' ? 'super' : 'this';

			names.unshift(name);
			path.unshift(name);

			return { names, path: JSON.stringify(path) };
		}

		if (current.type === 'CallExpression') {
			path.unshift(null);
			current = current.callee;

			continue;
		}

		if (current.type !== 'MemberExpression') {
			return undefined;
		}

		const name = readKeyName(current.property, current.computed);

		if (name === undefined) {
			return undefined;
		}

		names.unshift(name);
		path.unshift(current.property.type === 'PrivateIdentifier' ? [name] : name);
		current = current.object;
	}
}

export interface StatementCall {
	/** The names along the callee, without its calls: `expect(x).rejects.toThrow` reads `expect`, `rejects`, `toThrow`. */
	readonly names: readonly string[];

	/**
	 * The callee as one key that keeps its calls and tells `a().b` from `a.b`, `x['a.b']` from `x.a.b` and `this.#x` from `this['#x']`.
	 * `a?.b` and `a['b']` read as `a.b`.
	 */
	readonly path: string;
	readonly isAwaited: boolean;
}

/** Reads the call an expression statement makes, with an `await` in front of it when there is one. */
export function readStatementCall(statement: Node): StatementCall | 'await' | undefined {
	if (statement.type !== 'ExpressionStatement') {
		return undefined;
	}

	const outer = unwrapExpression(statement.expression);
	const isAwaited = outer.type === 'AwaitExpression';
	const expression = isAwaited ? unwrapAwait(outer.argument) : outer;

	if (expression.type !== 'CallExpression') {
		return isAwaited ? 'await' : undefined;
	}

	const callee = readCallee(expression.callee);

	return callee === undefined ? (isAwaited ? 'await' : undefined) : { ...callee, isAwaited };
}

/** Tells whether a statement is a yield statement: `yield value;`, `yield* values;` or a bare `yield;`. */
export function isYieldStatement(node: Node): boolean {
	return node.type === 'ExpressionStatement' && unwrapExpression(node.expression).type === 'YieldExpression';
}

/** Tells whether a statement is a call, awaited or not, through a chain that starts at `super`, such as `super(a)` and `super.load()`. */
export function isSuperCall(node: Node | undefined): boolean {
	const call = node === undefined ? undefined : readStatementCall(node);
	return typeof call === 'object' && call.names[0] === 'super';
}

/** Tells whether a statement assigns: `=`, a compound assignment such as `+=`, or an increment or decrement. */
export function isAssignment(node: Node): boolean {
	if (node.type !== 'ExpressionStatement') {
		return false;
	}

	const { type } = unwrapExpression(node.expression);

	return type === 'AssignmentExpression' || type === 'UpdateExpression';
}

export type JumpStatement = TSESTree.ReturnStatement | TSESTree.ThrowStatement | TSESTree.BreakStatement | TSESTree.ContinueStatement;

/** Tells whether a statement leaves its block: `return`, `throw`, `break` or `continue`. */
export function isJump(node: Node): node is JumpStatement {
	return node.type === 'ReturnStatement' || node.type === 'ThrowStatement' || node.type === 'BreakStatement' || node.type === 'ContinueStatement';
}

/** Tells whether a statement is a lone jump, written with braces or without. */
function isLoneJump(node: Node): boolean {
	if (node.type === 'BlockStatement') {
		const [only] = node.body;
		return node.body.length === 1 && only !== undefined && isJump(only);
	}

	return isJump(node);
}

/** Tells whether a statement is an `if` with no `else` that leaves the block, or a call of one of the listed helpers. */
export function isGuard(node: Node, helpers: ReadonlySet<string>): boolean {
	if (node.type === 'IfStatement') {
		return node.alternate === null && isLoneJump(node.consequent);
	}

	const call = readStatementCall(node);

	return typeof call === 'object' && call.names.some((name) => helpers.has(name));
}

/** Tells whether a statement is a directive of the prologue, such as `'use strict'`. */
export function isDirective(node: Node): boolean {
	return node.type === 'ExpressionStatement' && typeof node.directive === 'string';
}

/** Tells whether a statement imports, which is what the import section of a file holds. */
export function isImport(node: Node): boolean {
	return node.type === 'ImportDeclaration' || node.type === 'TSImportEqualsDeclaration';
}

/** Reads the declaration an `export` statement carries, or the statement itself. */
export function unwrapExport(node: Node): Node {
	if (node.type === 'ExportNamedDeclaration' && node.declaration) {
		return node.declaration;
	}

	if (node.type === 'ExportDefaultDeclaration') {
		return node.declaration;
	}

	return node;
}

/** Reads the owner path of a direct call or, when requested, a member write. */
export function readDirectReceiver(statement: Node, includeWrites = false): readonly string[] | undefined {
	if (statement.type !== 'ExpressionStatement') {
		return undefined;
	}

	const expression = unwrapAwait(statement.expression);
	let target: Node;

	if (expression.type === 'CallExpression' && !expression.optional) {
		target = unwrapExpression(expression.callee);
	} else if (includeWrites && expression.type === 'AssignmentExpression') {
		target = unwrapExpression(expression.left);
	} else if (includeWrites && expression.type === 'UpdateExpression') {
		target = unwrapExpression(expression.argument);
	} else {
		return undefined;
	}

	if (target.type !== 'MemberExpression' || target.computed || target.optional) {
		return undefined;
	}

	let receiver: Node = target.object;
	const names: string[] = [];

	for (;;) {
		receiver = unwrapExpression(receiver);

		if (receiver.type !== 'MemberExpression') {
			break;
		}

		if (receiver.computed || receiver.optional) {
			return undefined;
		}

		const name = readKeyName(receiver.property, false);

		if (name === undefined) {
			return undefined;
		}

		names.push(name);
		receiver = receiver.object;
	}

	if (receiver.type === 'Identifier') {
		names.push(receiver.name);
	} else if (receiver.type === 'ThisExpression' || receiver.type === 'Super') {
		names.push(receiver.type === 'ThisExpression' ? 'this' : 'super');
	} else {
		return undefined;
	}

	return names.reverse();
}

/**
 * Reads the name a statement's call chain starts from and the names it calls, last first, awaited or not:
 * `item.open().write(id);` reads `item` and `write`, `open`.
 * Only calls link the chain, so a `?.`, a computed member or a member such as `item.child.call()` ends it without a name.
 */
export function readChainRoot(statement: Node): { readonly root: string; readonly called: readonly string[] } | undefined {
	if (statement.type !== 'ExpressionStatement') {
		return undefined;
	}

	let current = unwrapAwait(statement.expression);
	const called: string[] = [];

	for (;;) {
		if (current.type !== 'CallExpression' || current.optional) {
			break;
		}

		const callee = unwrapExpression(current.callee);

		if (callee.type !== 'MemberExpression' || callee.computed || callee.optional) {
			return undefined;
		}

		called.push(readKeyName(callee.property, false) ?? '');
		current = unwrapAwait(callee.object);
	}

	return called.length > 0 && current.type === 'Identifier' ? { root: current.name, called } : undefined;
}
