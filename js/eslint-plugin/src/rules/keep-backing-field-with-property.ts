import type { TSESTree } from '@typescript-eslint/utils';

import { readChildren, type ValueReferences } from '../analysis/bindings.ts';
import { readKeyName, unwrapExpression } from '../analysis/syntax.ts';
import { createKeepRule } from '../createKeepRule.ts';

type Node = TSESTree.Node;

interface Candidate {
	readonly index: number;
	readonly first: TSESTree.MethodDefinition;
	readonly second: TSESTree.MethodDefinition | undefined;

	usesFirst: boolean;
	usesSecond: boolean;
}

/** A literal '#x' names an ordinary property, distinct from the private name #x. */
function keyOf(node: Node, computed: boolean): string | undefined {
	const name = readKeyName(node, computed);
	return name === undefined || node.type === 'PrivateIdentifier' ? name : '.' + name;
}

function isAccessor(node: Node | undefined): node is TSESTree.MethodDefinition {
	return node?.type === 'MethodDefinition' && (node.kind === 'get' || node.kind === 'set') && node.value.body !== null;
}

function readCandidates(body: TSESTree.ClassBody): Map<string, Candidate> {
	const candidates = new Map<string, Candidate>();

	body.body.forEach((field, index) => {
		const first = body.body[index + 1];

		if (
			field.type !== 'PropertyDefinition' ||
			field.declare ||
			field.computed ||
			(field.key.type !== 'PrivateIdentifier' && field.accessibility !== 'private') ||
			!isAccessor(first) ||
			field.static !== first.static
		) {
			return;
		}

		const name = keyOf(field.key, field.computed);
		const key = keyOf(first.key, first.computed);

		if (name === undefined || key === undefined || key === name) {
			return;
		}

		const next = body.body[index + 2];

		const second =
			isAccessor(next) && next.kind !== first.kind && next.static === first.static && keyOf(next.key, next.computed) === key ? next : undefined;

		candidates.set(name, { index, first, second, usesFirst: false, usesSecond: false });
	});

	return candidates;
}

/** A nested function or class can rebind this, so a matching access there can only rule a field out. */
function* walkMember(member: Node): Generator<readonly [Node, boolean]> {
	const body = isAccessor(member) ? member.value.body : undefined;
	const pending: [Node, boolean][] = [[member, false]];

	while (pending.length > 0) {
		const [node, inside] = pending.pop()!;
		yield [node, inside];

		const keepsThis = inside && node.type !== 'FunctionExpression' && node.type !== 'FunctionDeclaration' && node.type !== 'ClassBody';

		for (const child of readChildren(node)) {
			pending.push([child, child === body || keepsThis]);
		}
	}
}

/** Indexes the uses once for all the gaps of a class, including reads from initializers and writes from constructors. */
function readBackingFields(body: TSESTree.ClassBody, references: ValueReferences): ReadonlyMap<number, number> {
	const candidates = readCandidates(body);
	const gaps = new Map<number, number>();
	const classId = body.parent.id;

	let dynamic = false;

	for (const member of body.body) {
		if (candidates.size === 0) {
			break;
		}

		for (const [node, inside] of walkMember(member)) {
			if (node.type === 'PrivateIdentifier' && node.parent.type === 'BinaryExpression') {
				candidates.delete('#' + node.name);
			}

			if (node.type === 'JSXMemberExpression') {
				candidates.delete('.' + node.property.name);
			}

			if (node.type === 'Property' && node.parent.type === 'ObjectPattern') {
				const key = keyOf(node.key, node.computed);

				if (key === undefined) {
					dynamic = true;
				} else {
					candidates.delete(key);
				}
			}

			if (node.type !== 'MemberExpression') {
				continue;
			}

			const key = keyOf(node.property, node.computed);

			if (key === undefined) {
				dynamic = true;
				continue;
			}

			const candidate = candidates.get(key);

			if (candidate === undefined) {
				continue;
			}

			const receiver = unwrapExpression(node.object);

			const onClass =
				candidate.first.static &&
				classId != null &&
				receiver.type === 'Identifier' &&
				references.bindingOf(classId) !== undefined &&
				references.bindingOf(classId) === references.bindingOf(receiver);

			if (!inside || (receiver.type !== 'ThisExpression' && !onClass)) {
				candidates.delete(key);
			} else if (member === candidate.first) {
				candidate.usesFirst = true;
			} else if (member === candidate.second) {
				candidate.usesSecond = true;
			} else {
				candidates.delete(key);
			}
		}
	}

	for (const [key, candidate] of candidates) {
		if (!candidate.usesFirst || (dynamic && key.startsWith('.'))) {
			continue;
		}

		gaps.set(candidate.index, candidate.index);

		if (candidate.usesSecond) {
			gaps.set(candidate.index + 1, candidate.index);
		}
	}

	return gaps;
}

const byClass = new WeakMap<TSESTree.ClassBody, ReadonlyMap<number, number>>();

export default createKeepRule({
	name: 'keep-backing-field-with-property',
	description: 'Keep a private field directly above the adjacent accessors that alone use it.',
	message: 'Remove the blank line inside this backing field and accessor group.',

	claim: (container, gapIndex, context) => {
		const body = container.node;

		if (body.type !== 'ClassBody' || container.gaps[gapIndex]?.hasComment !== false) {
			return false;
		}

		let gaps = byClass.get(body);

		if (gaps === undefined) {
			gaps = readBackingFields(body, context.valueReferences);
			byClass.set(body, gaps);
		}

		const start = gaps.get(gapIndex);

		return start !== undefined && container.gaps[start]?.hasComment === false;
	},
});
