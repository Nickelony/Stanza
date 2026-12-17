import type { TSESTree } from '@typescript-eslint/utils';

import { readChildren, type ValueReferences } from './bindings.ts';
import { unwrapExpression } from './syntax.ts';

type Node = TSESTree.Node;
type Binding = object | string;
type ValuePath = readonly [binding: Binding, ...members: Binding[]];

/** The nearest enclosing class that declares a private name owns it, even on a receiver captured from outside that class. */
function privateKey(property: TSESTree.PrivateIdentifier): Binding {
	for (let node: Node | undefined = property.parent; node !== undefined; node = node.parent) {
		if (node.type === 'ClassBody') {
			const declaration = node.body.find((member) => 'key' in member && member.key.type === 'PrivateIdentifier' && member.key.name === property.name);

			if (declaration !== undefined) {
				return declaration;
			}
		}
	}

	return '#' + property.name;
}

/** ESLint marks a variable target as write-only but gives a member target no reference. */
function isWriteOnly(member: TSESTree.MemberExpression): boolean {
	let target: Node = member;

	for (;;) {
		const parent: Node | undefined = target.parent;

		if (parent === undefined) {
			return false;
		}

		if (parent.type === 'ForInStatement' || parent.type === 'ForOfStatement') {
			return parent.left === target;
		}

		if (parent.type === 'AssignmentExpression') {
			return parent.left === target && parent.operator === '=';
		}

		if (
			parent.type === 'ArrayPattern' ||
			parent.type === 'ObjectPattern' ||
			parent.type === 'RestElement' ||
			(parent.type === 'Property' && parent.parent.type === 'ObjectPattern' && parent.value === target) ||
			(parent.type === 'AssignmentPattern' && parent.left === target) ||
			unwrapExpression(parent) === member
		) {
			target = parent;
			continue;
		}

		return false;
	}
}

/** A nested function or class can rebind this, but an arrow captures it. */
function* valuesOf(root: Node, references: ValueReferences, includeWrites: boolean): Generator<ValuePath> {
	const pending: [Node, boolean][] = [[root, true]];

	while (pending.length > 0) {
		const [outer, sameThis] = pending.pop()!;
		let node = unwrapExpression(outer);

		if (
			node.type === 'TSInterfaceDeclaration' ||
			node.type === 'TSTypeAliasDeclaration' ||
			node.type === 'TSDeclareFunction' ||
			node.type === 'TSClassImplements'
		) {
			continue;
		}

		// Consume a named path as a whole. A call or an index ends it, but its own operands still supply reads.
		const writeOnly = !includeWrites && node.type === 'MemberExpression' && isWriteOnly(node);
		const members: Binding[] = [];

		while (node.type === 'JSXMemberExpression' || (node.type === 'MemberExpression' && !node.computed)) {
			const property = node.property;
			members.push(property.type === 'PrivateIdentifier' ? privateKey(property) : property.name);
			node = unwrapExpression(node.object);
		}

		if (node.type === 'ThisExpression' || (node.type === 'JSXIdentifier' && node.name === 'this' && members.length > 0)) {
			if (sameThis && !writeOnly) {
				yield ['this', ...members.reverse()];
			}

			continue;
		}

		if (node.type === 'Identifier' || node.type === 'JSXIdentifier') {
			const binding = references.returnBindingOf(node, includeWrites);

			if (binding !== undefined && !writeOnly) {
				yield [binding, ...members.reverse()];
			}

			continue;
		}

		const keepsThis = sameThis && node.type !== 'FunctionExpression' && node.type !== 'FunctionDeclaration' && node.type !== 'StaticBlock';

		for (const child of readChildren(node)) {
			// Computed class keys run in the outer scope. Field initializers have the class or instance as their receiver.
			const initializer = (node.type === 'PropertyDefinition' || node.type === 'AccessorProperty') && node.value === child;
			pending.push([child, keepsThis && !initializer]);
		}
	}
}

/** Index the return once so paths on the line need only one lookup per segment, even when many start at the same binding. */
class ReadPaths {
	private readonly children = new Map<Binding, ReadPaths>();
	private complete = false;

	public add(value: ValuePath): void {
		let path: ReadPaths = this;

		for (const key of value) {
			let next = path.children.get(key);

			if (next === undefined) {
				next = new ReadPaths();
				path.children.set(key, next);
			}

			path = next;
		}

		path.complete = true;
	}

	public matches(value: ValuePath): boolean {
		let path: ReadPaths = this;

		for (const key of value) {
			const next = path.children.get(key);

			if (next === undefined) {
				return false;
			}

			if (next.complete) {
				return true;
			}

			path = next;
		}

		// The statement's path ended first, so the return reads one of its members.
		return true;
	}
}

export function sharesReturnValue(statements: readonly Node[], value: Node, references: ValueReferences): boolean {
	const reads = new ReadPaths();

	for (const path of valuesOf(value, references, false)) {
		reads.add(path);
	}

	for (const statement of statements) {
		for (const path of valuesOf(statement, references, true)) {
			if (reads.matches(path)) {
				return true;
			}
		}
	}

	return false;
}
