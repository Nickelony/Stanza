import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import { createConfig, fixOneByOne, lines, readSilencedRuleIds, reporters, settled, stable } from '../helpers.ts';

const rule = { 'separate-narrowing-assertion-stanzas': 'error' } as const;
const guards = { 'separate-checked-stanzas': 'error' } as const;

describe('separate-narrowing-assertion-stanzas', () => {
	it('separates only above a narrowing assertion stanza', () => {
		const code = lines('function ship() {', '  prepare();', '  const x = find();', '  assert(x != null);', '  use(x);', '}');
		assert.equal(stable(code, rule), lines('function ship() {', '  prepare();', '', '  const x = find();', '  assert(x != null);', '  use(x);', '}'));
	});

	it('keeps a mixed narrowing and result assertion run in its test phase', () => {
		const code = lines(
			'function test() {',
			'  log();',
			'  const product = get();',
			'  assert(product != null);',
			'  assert(product.id === 1);',
			'  cleanup();',
			'}',
		);

		assert.equal(stable(code, rule), code);
	});

	it('sets an all-narrowing assertion chain apart above only', () => {
		const code = lines(
			'function test() {',
			'  prepare();',
			'  const x = find();',
			'  const y = other();',
			'  assert(x != null);',
			'  assert(y != null);',
			'  use(x, y);',
			'}',
		);

		const expected = lines(
			'function test() {',
			'  prepare();',
			'',
			'  const x = find();',
			'  const y = other();',
			'  assert(x != null);',
			'  assert(y != null);',
			'  use(x, y);',
			'}',
		);

		assert.equal(stable(code, rule), expected);
	});

	it('keeps a checked narrowing-assertion binding group whole without the keep-run rule', () => {
		const code = lines(
			'function test() {',
			'  prepare();',
			'  const x = find();',
			'  const y = other();',
			'',
			'  assert(x != null);',
			'  assert(y != null);',
			'  use(x, y);',
			'}',
		);

		const expected = lines(
			'function test() {',
			'  prepare();',
			'',
			'  const x = find();',
			'  const y = other();',
			'  assert(x != null);',
			'  assert(y != null);',
			'  use(x, y);',
			'}',
		);

		const rules = { ...rule, 'separate-declaration-runs': 'error', 'keep-assertion-with-binding': 'error' } as const;

		assert.equal(stable(code, rules), expected);
	});

	it('leaves a plain result assertion alone', () => {
		const code = lines('function test() {', '  const result = run();', '  assert(result.status === 200);', '  cleanup();', '}');
		assert.equal(stable(code, rule), code);
	});

	for (const comment of ['// Verification phase.', '// @ts-expect-error', '// eslint-disable-next-line no-console']) {
		it(`ends a narrowing-assertion stanza at the comment ${comment}`, () => {
			const source = lines('function f() {', ' log();', ' const value = get();', ' assert(value != null);', comment, ' assert(value.id === 1);', '}');
			assert.equal(stable(source, rule), source.replace(' log();\n', ' log();\n\n'));
		});
	}

	it('ends a narrowing-assertion stanza at a multi-line assertion, and keeps the stanza above it', () => {
		const source = lines(
			'function f() {',
			' log();',
			' const value = get();',
			' assert(value);',
			' assert(',
			'  value.id === 1,',
			' );',
			' done();',
			'}',
		);

		assert.equal(stable(source, rule), source.replace(' log();\n', ' log();\n\n'));
	});

	it('reads a call of an assertionRoots name that narrows as an assertion, which gets no blank line below', () => {
		const source = lines('function f(id) {', 'log(id);', 'const a = load(id);', 'assert(a);', 'use(a);', '}');
		assert.equal(settled(source, rule), source.replace('log(id);\n', 'log(id);\n\n'));
	});

	it('leaves a chain with a guard to the guard rule', () => {
		const source = lines('function f() {', 'audit();', 'const x = get();', 'assert(x);', 'if (!x.ready) return;', 'use(x);', '}');
		const expected = source.replace('audit();\n', 'audit();\n\n').replace('\nuse(x);', '\n\nuse(x);');

		assert.equal(stable(source, rule), source);
		assert.equal(stable(source, guards), expected);
		assert.equal(stable(source, { ...rule, ...guards }), expected);
	});

	it('shares the gap below a guard with the guard rule in either registration order', () => {
		const source = lines('function f(y) {', 'if (!y) return;', 'const x = get(y);', 'assert(x);', 'use(x);', '}');
		const expected = source.replace('return;\n', 'return;\n\n');

		assert.deepEqual(reporters(source, rule), ['stanza/separate-narrowing-assertion-stanzas']);

		for (const rules of [
			{ ...rule, ...guards },
			{ ...guards, ...rule },
		]) {
			assert.deepEqual(reporters(source, rules), ['stanza/separate-checked-stanzas']);
			assert.equal(stable(source, rules), expected);

			for (const pick of ['first', 'last'] as const) {
				assert.equal(fixOneByOne(source, createConfig(rules), pick), expected);
			}
		}
	});

	it('silences just the assertion rule at an assertion stanza', () => {
		const source = lines('/* eslint-disable stanza/separate-narrowing-assertion-stanzas */', 'log();', 'assert(x);', 'use(x);');

		assert.deepEqual(readSilencedRuleIds(source, { ...rule, ...guards }), ['stanza/separate-narrowing-assertion-stanzas']);
		assert.equal(stable(source, guards), source);
	});
});
