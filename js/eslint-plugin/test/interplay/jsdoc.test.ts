import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import { Linter } from 'eslint';

import { createConfig, fix, fixWithPreset, lines, readPresetRules, settled, stable, type Entries } from '../helpers.ts';

const jsdoc = 'keep-jsdoc-block-with-declaration';

/** The rules that ask for a blank line beside a unit with a block above it, or that remove the blank line above it. */
const others = [
	'separate-directives',
	'separate-import-section',
	'separate-multi-line-constructs',
	'separate-documented-siblings',
	'separate-member-groups',
	'separate-declaration-runs',
	'separate-multi-line-object-members',
	'separate-multi-line-enum-members',
	'keep-two-units-together',
	'keep-single-line-object-members-together',
	'keep-single-line-enum-members-together',
	'gather-loose-statements',
	'keep-statement-runs-together',
];

/** The rules whose every subset a sample runs with, a count that keeps the sweep short; the other tests enable all of them. */
const swept = [
	'separate-directives',
	'separate-multi-line-constructs',
	'separate-documented-siblings',
	'separate-member-groups',
	'separate-multi-line-object-members',
	'keep-two-units-together',
	'keep-single-line-object-members-together',
];

/** Source texts that hold a JSDoc block with blank lines below it, in the places the rules above judge. */
const samples: [label: string, code: string][] = [
	[
		'statements below an import and a directive',
		lines("'use strict';", "import a from 'a';", '/** Runs it. */', '', 'export function f() {}', '/** Counts. */', '', 'const x = a;', 'run(x);'),
	],

	[
		'statements around a multi-line construct',
		lines('function g() {', '  run();', '}', '/** Counts. */', '', 'const x = 1;', '/** Sizes. */', '', 'const y = {', '  a: 1,', '};', 'run(x, y);'),
	],

	[
		'members of a class',

		lines(
			'class A {',
			'  a = 1;',
			'  /** Names b. */',
			'',
			'  b = 2;',
			'  /** Runs. */',
			'',
			'  m() {}',
			'  /** Names c. */',
			'',
			'  private c = 3;',
			'}',
		),
	],

	[
		'members of an interface and a type literal',

		lines(
			'interface I {',
			'  a: string;',
			'  /** Names b. */',
			'',
			'  b: number;',
			'}',
			'type T = {',
			'  a: string;',
			'  /** Names b. */',
			'',
			'  b(): void;',
			'};',
		),
	],

	[
		'properties of an object and members of an enum',

		lines(
			'const o = {',
			'  a: 1,',
			'  /** Names b. */',
			'',
			'  b: 2,',
			'  /** Names c. */',
			'',
			'  c() {},',
			'};',
			'enum E {',
			'  A,',
			'  /** Names B. */',
			'',
			'  B,',
			'}',
		),
	],

	[
		'blank lines above and below a block',
		lines('const a = 1;', '', '/** Names b. */', '', 'const b = 2;', '', '', '/** Names c. */', '', '', 'const c = 3;', 'run(a, b, c);'),
	],

	[
		'a block that leads the only two units of a container',

		lines(
			'function f() {',
			'  run();',
			'  /** Names a. */',
			'',
			'  const a = 1;',
			'}',
			'class A {',
			'  /** Names a. */',
			'',
			'  a = 1;',
			'  /** Names b. */',
			'',
			'  b = 2;',
			'}',
		),
	],

	[
		'a block above a decorated export',
		lines('const a = 1;', '/** e */', '@dec', 'export class B {}', 'const c = 1;', '/** f */', '', '@dec', 'export default class D {}', 'run(a, c);'),
	],

	['a block above a multi-line decorated export', lines('const a = 1;', '/** e */', '@dec', 'export class B {', '  m() {}', '}', 'const c = 1;')],

	[
		'a block above a decorated export that a blank line separates from it',
		lines('const a = 1;', '/** e */', '', '@dec', 'export class B {', '  m() {}', '}', 'const c = 1;'),
	],
];

describe(jsdoc, () => {
	for (const [label, code] of samples) {
		describe(label, () => {
			it('writes one text beside every subset of seven rules that judge its gaps, in either order, and a second fix changes nothing', () => {
				for (let mask = 0; mask < 2 ** swept.length; mask += 1) {
					const names = [jsdoc, ...swept.filter((_, index) => (mask >> index) % 2 === 1)];
					const entries = Object.fromEntries(names.map((name) => [name, 'error'] as const));
					const fixed = fix(code, entries);
					const label = names.join(', ');

					assert.equal(fix(code, Object.fromEntries(Object.entries(entries).toReversed())), fixed, label);
					assert.equal(fix(fixed, entries), fixed, label);
				}
			});

			it('settles in one pass, and in any order of one fix at a time, with each rule enabled beside it', () => {
				for (const name of others) {
					settled(code, { [jsdoc]: 'error', [name]: 'error' });
				}
			});

			it('settles in one pass with every other rule enabled', () => {
				const entries: Entries = Object.fromEntries([jsdoc, ...others].map((name) => [name, 'error'] as const));
				settled(code, entries);
			});

			it('writes what the other rules write after this rule has fixed its gaps, whatever the order of the fixes', () => {
				const entries: Entries = Object.fromEntries([jsdoc, ...others].map((name) => [name, 'error'] as const));
				const rest: Entries = Object.fromEntries(others.map((name) => [name, 'error'] as const));

				assert.equal(fix(fix(code, { [jsdoc]: 'error' }), rest), fix(code, entries));
			});

			it('leaves no blank line between a block and its declaration at any level', () => {
				for (const level of ['minimal', 'recommended', 'stanza'] as const) {
					const output = fixWithPreset(code, level);

					assert.doesNotMatch(output, /\*\/\n\s*\n/, level);
					assert.equal(fixWithPreset(output, level), output, level);
				}
			});
		});
	}

	it('is enabled at the minimal level, and so at every level above it', () => {
		for (const level of ['minimal', 'recommended', 'stanza'] as const) {
			assert.equal(readPresetRules(level)[jsdoc], 'error', level);
		}

		assert.equal(readPresetRules('none')[jsdoc], undefined);
	});

	describe('a separating rule below a block', () => {
		it('writes its blank line above the block and removes the one below it, in one pass', () => {
			const code = lines('class A {', '  a = 1;', '  /** Names b. */', '', '  b = 2;', '}');
			const rules: Entries = { [jsdoc]: 'error', 'separate-documented-siblings': 'error' };

			assert.equal(stable(code, rules), lines('class A {', '  a = 1;', '', '  /** Names b. */', '  b = 2;', '}'));
		});

		it('does the same for a multi-line neighbor above the block and a directive above it', () => {
			const code = lines("'use strict';", '/** Runs. */', '', 'function f() {', '  run();', '}');
			const rules: Entries = { [jsdoc]: 'error', 'separate-directives': 'error', 'separate-multi-line-constructs': 'error' };

			assert.equal(stable(code, rules), lines("'use strict';", '', '/** Runs. */', 'function f() {', '  run();', '}'));
		});

		it('leaves the blank line below the block where this rule is off, as before', () => {
			const code = lines('class A {', '  a = 1;', '  /** Names b. */', '', '  b = 2;', '}');
			assert.equal(fix(code, { 'separate-documented-siblings': 'error' }), code);
		});
	});

	describe('a decorated export below a block', () => {
		const short = lines('const a = 1;', '/** e */', '@dec', 'export class B {}', 'const c = 1;');
		const long = lines('const a = 1;', '/** e */', '@dec', 'export class B {', '  m() {}', '}');

		it('reads the unit from its decorator, so the rules of its gap act as they do without this rule', () => {
			for (const name of ['separate-documented-siblings', 'separate-multi-line-constructs']) {
				const code = name === 'separate-documented-siblings' ? short : long;

				assert.equal(
					fix(code, { [name]: 'error' }),
					name === 'separate-documented-siblings' ? short : lines('const a = 1;', '', '/** e */', '@dec', 'export class B {', '  m() {}', '}'),
				);

				assert.equal(fix(code, { [jsdoc]: 'error', [name]: 'error' }), fix(code, { [name]: 'error' }));
				assert.equal(fix(code, { [name]: 'error', [jsdoc]: 'error' }), fix(code, { [name]: 'error' }));
			}
		});

		it('settles with every pair of this rule and a rule that judges the gap, in both orders', () => {
			for (const code of [short, long]) {
				for (const name of others) {
					settled(code, { [jsdoc]: 'error', [name]: 'error' });
					settled(code, { [name]: 'error', [jsdoc]: 'error' });
				}
			}
		});

		it('separates a decorated export that no block leads, as it separates any multi-line construct', () => {
			const code = lines('const a = 1;', '@dec', 'export class B {', '  m() {}', '}');

			assert.equal(fix(code, { 'separate-multi-line-constructs': 'error' }), lines('const a = 1;', '', '@dec', 'export class B {', '  m() {}', '}'));

			assert.equal(
				fix(code, { [jsdoc]: 'error', 'separate-multi-line-constructs': 'error' }),
				lines('const a = 1;', '', '@dec', 'export class B {', '  m() {}', '}'),
			);
		});
	});

	describe('a comment among the decorators of a class', () => {
		const rule = 'separate-multi-line-constructs';

		it('belongs to the unit, so the blank line goes above the first decorator, with the JSDoc rule on or off', () => {
			const exported = lines('const a = 1;', '@a', '// note', '@b', 'export class B {', '  m() {}', '}');
			const bare = lines('const a = 1;', '@a', '// note', '@b', 'class B {', '  m() {}', '}');

			for (const code of [exported, bare]) {
				const expected = lines('const a = 1;', '', ...code.trimEnd().split('\n').slice(1));

				assert.equal(fix(code, { [rule]: 'error' }), expected);
				assert.equal(fix(code, { [jsdoc]: 'error', [rule]: 'error' }), expected);

				settled(code, { [jsdoc]: 'error', [rule]: 'error' });
			}
		});

		it('belongs to a member as well', () => {
			const code = lines('class X {', '  a = 1;', '  @a', '  // note', '  @b', '  m() {', '    run();', '  }', '}');
			const expected = lines('class X {', '  a = 1;', '', '  @a', '  // note', '  @b', '  m() {', '    run();', '  }', '}');

			assert.equal(fix(code, { [rule]: 'error' }), expected);
			assert.equal(fix(code, { [jsdoc]: 'error', [rule]: 'error' }), expected);
		});

		it('leaves a block below the decorators of an export as it leaves one below those of a class', () => {
			const code = lines('const a = 1;', '@a', '/** doc */', '', 'export class B {}');
			assert.equal(fix(code, { [jsdoc]: 'error' }), code);
		});
	});

	describe('a rule that removes the blank line above a block', () => {
		it('leaves the blank line above the block, as it leaves the one above a comment, and removes the one below it', () => {
			const code = lines('const o = {', '  a: 1,', '', '  /** Names b. */', '', '  b: 2,', '};');
			const rules: Entries = { [jsdoc]: 'error', 'keep-single-line-object-members-together': 'error' };

			assert.equal(stable(code, rules), lines('const o = {', '  a: 1,', '', '  /** Names b. */', '  b: 2,', '};'));
		});

		it('leaves both blank lines while this rule is off', () => {
			const code = lines('const o = {', '  a: 1,', '', '  /** Names b. */', '', '  b: 2,', '};');
			assert.equal(fix(code, { 'keep-single-line-object-members-together': 'error' }), code);
		});
	});

	describe('a directive that silences the rule', () => {
		const rule = `stanza/${jsdoc}`;

		it('keeps the blank line below the block, and the other rules read the gap as if this rule were off', () => {
			const code = lines('class A {', '  a = 1;', `  // eslint-disable-next-line ${rule}`, '  /** Names b. */', '', '  b = 2;', '}');
			const rules: Entries = { [jsdoc]: 'error', 'separate-documented-siblings': 'error' };
			const output = new Linter().verifyAndFix(code, createConfig(rules), { filename: 'file.ts' }).output;

			assert.equal(output, code);
			assert.equal(output, fix(code, { 'separate-documented-siblings': 'error' }));
		});

		it('leaves the other rules to read the gap as written when a directive covers the whole file', () => {
			const code = lines(`/* eslint-disable ${rule} */`, 'class A {', '  a = 1;', '  /** Names b. */', '', '  b = 2;', '}');
			const rules: Entries = { [jsdoc]: 'error', 'separate-documented-siblings': 'error' };

			assert.equal(fix(code, rules), code);
		});
	});
});
