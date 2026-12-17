import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import { rules } from '../../src/index.ts';
import { createRuleTester, crlf, lines, readPresetRules, stable } from '../helpers.ts';

const tester = createRuleTester();

tester.run('separate-multi-line-object-members', rules['separate-multi-line-object-members'] as never, {
	valid: [
		{ code: lines('const o = {', '  a: 1,', '  b: 2,', '};'), name: 'two single-line members stay tight' },
		{ code: lines('const o = {', '  a: {', '    b: 1,', '  },', '', '  c: 2,', '};') },
		{ code: lines('const o = { a: {', '  b: 1,', '}, c: 2 };'), name: 'elements that share a line are joined' },
		{ code: lines('class A {', '  a = {', '    b: 1,', '  };', '}'), name: 'a single member is no pair' },
		{ code: lines('const o = {', '  a: 1,', '  [key]: 2,', '  ...rest,', '};') },
	],

	invalid: [
		{
			code: lines('const o = {', '  name: "a",', '  tags: {', '    x: 1,', '  },', '  count: 3,', '};'),
			output: lines('const o = {', '  name: "a",', '', '  tags: {', '    x: 1,', '  },', '', '  count: 3,', '};'),
			errors: 2,
		},

		{
			code: lines('const o = {', '  a: 1,', '  // the nested part', '  b: {', '    c: 1,', '  },', '};'),
			output: lines('const o = {', '  a: 1,', '', '  // the nested part', '  b: {', '    c: 1,', '  },', '};'),
			errors: 1,
			name: 'a comment directly above the element moves with it',
		},

		{
			code: lines('const o = {', '  a: 1, // first', '  b: {', '    c: 1,', '  },', '};'),
			output: lines('const o = {', '  a: 1, // first', '', '  b: {', '    c: 1,', '  },', '};'),
			errors: 1,
			name: 'a comment that trails the element above stays with it',
		},

		{
			code: lines('const o = {', '  a: 1,', '  get b() {', '    return 1;', '  },', '  async c() {', '    run();', '  },', '};'),
			output: lines('const o = {', '  a: 1,', '', '  get b() {', '    return 1;', '  },', '', '  async c() {', '    run();', '  },', '};'),
			errors: 2,
			name: 'methods of an object',
		},

		{
			code: lines('const o = {', '  a: 1,', '  b: {', '    c: 1,', '  },', '};', 'const p = [', '  1,', '  [', '    2,', '  ],', '];'),
			output: lines('const o = {', '  a: 1,', '', '  b: {', '    c: 1,', '  },', '};', 'const p = [', '  1,', '  [', '    2,', '  ],', '];'),
			errors: 1,
		},

		{
			code: crlf(lines('const o = {', '  a: 1,', '  b: {', '    c: 1,', '  },', '};')),
			output: crlf(lines('const o = {', '  a: 1,', '', '  b: {', '    c: 1,', '  },', '};')),
			errors: 1,
		},
	],
});

tester.run('separate-multi-line-array-elements', rules['separate-multi-line-array-elements'] as never, {
	valid: [{ code: lines('const [a, b] = [', '  1,', '  2,', '];') }],

	invalid: [
		{
			code: lines('const handlers = [', '  new ConfigurationHandler(', '    kind,', '  ),', '  new ValidationHandler(', '    kind,', '  ),', '];'),

			output: lines(
				'const handlers = [',
				'  new ConfigurationHandler(',
				'    kind,',
				'  ),',
				'',
				'  new ValidationHandler(',
				'    kind,',
				'  ),',
				'];',
			),

			errors: 1,
		},
	],
});

tester.run('separate-multi-line-enum-members', rules['separate-multi-line-enum-members'] as never, {
	valid: [lines('enum E {', '  A,', '  B,', '}')],

	invalid: [
		{
			code: lines('enum E {', '  A = 1,', '  B = f(', '    2,', '  ),', '  C = 3,', '}'),
			output: lines('enum E {', '  A = 1,', '', '  B = f(', '    2,', '  ),', '', '  C = 3,', '}'),
			errors: 2,
		},
	],
});

tester.run('separate-multi-line-arguments', rules['separate-multi-line-arguments'] as never, {
	valid: [
		{ code: lines('run(a, () => {', '  b();', '});'), name: 'a callback that hugs the call' },
		{ code: lines('run(() => {', '  b();', '}, 100);'), name: 'a second argument on the closing line' },
		{ code: lines('foo(', '  a,', '  b,', ');') },
	],

	invalid: [
		{
			code: lines('create(', '  "Application",', '  true,', '  (key, value) => {', '    warn(key, value);', '  },', ');'),
			output: lines('create(', '  "Application",', '  true,', '', '  (key, value) => {', '    warn(key, value);', '  },', ');'),
			errors: 1,
		},

		{
			code: lines('const a = new Thing(', '  one,', '  {', '    two: 2,', '  },', '  three,', ');'),
			output: lines('const a = new Thing(', '  one,', '', '  {', '    two: 2,', '  },', '', '  three,', ');'),
			errors: 2,
		},

		{
			code: lines('run(', '  [', '    1,', '  ],', '  [', '    2,', '  ],', ');'),
			output: lines('run(', '  [', '    1,', '  ],', '', '  [', '    2,', '  ],', ');'),
			errors: 1,
			name: 'the arguments and the array inside them are two lists',
		},
	],
});

tester.run('separate-multi-line-parameters', rules['separate-multi-line-parameters'] as never, {
	valid: [lines('function f(', '  a: string,', '  b: number,', ') {}')],

	invalid: [
		{
			code: lines('function make(', '  name: string,', '  options: {', '    deep: boolean;', '  },', '  last: number,', ') {}'),
			output: lines('function make(', '  name: string,', '', '  options: {', '    deep: boolean;', '  },', '', '  last: number,', ') {}'),
			errors: 2,
		},

		{
			code: lines('class A {', '  constructor(', '    private a: string,', '    private b: {', '      c: number;', '    },', '  ) {}', '}'),
			output: lines('class A {', '  constructor(', '    private a: string,', '', '    private b: {', '      c: number;', '    },', '  ) {}', '}'),
			errors: 1,
		},

		{
			code: lines('type F = (', '  a: string,', '  b: {', '    c: number;', '  },', ') => void;'),
			output: lines('type F = (', '  a: string,', '', '  b: {', '    c: number;', '  },', ') => void;'),
			errors: 1,
		},
	],
});

tester.run('keep-single-line-object-members-together', rules['keep-single-line-object-members-together'] as never, {
	valid: [
		{ code: lines('const o = {', '  a: 1,', '  b: 2,', '};') },
		{ code: lines('const o = {', '  a: 1,', '', '  b: {', '    c: 1,', '  },', '};'), name: 'a multi-line element keeps the blank line' },
		{ code: lines('const o = {', '  a: 1,', '', '  // the size', '  b: 2,', '};'), name: 'a comment in the gap keeps the blank line' },
		{ code: lines('const o = {', '  a: 1, // first', '', '  b: 2,', '};'), name: 'a trailing comment keeps the blank line' },
		{ code: lines('const o = {', '  a: 1 /* one */,', '', '  b: 2,', '};'), name: 'a comment before the comma keeps the object gap' },
	],

	invalid: [
		{
			code: lines('const o = {', '  a: 1,', '', '  b: 2,', '};'),
			output: lines('const o = {', '  a: 1,', '  b: 2,', '};'),
			errors: 1,
		},

		{
			code: lines('const o = {', '  a: 1,', '', '', '  b: 2,', '  c: 3,', '', '  d: 4,', '};'),
			output: lines('const o = {', '  a: 1,', '  b: 2,', '  c: 3,', '  d: 4,', '};'),
			errors: 2,
		},

		{
			code: crlf(lines('const o = {', '  a: 1,', '', '  b: 2,', '};')),
			output: crlf(lines('const o = {', '  a: 1,', '  b: 2,', '};')),
			errors: 1,
		},

		{
			code: lines('const o = {', '  a: 1,', '  ', '  b: 2,', '};'),
			output: lines('const o = {', '  a: 1,', '  b: 2,', '};'),
			errors: 1,
			name: 'a line of whitespace is a blank line',
		},
	],
});

tester.run('keep-single-line-array-elements-together', rules['keep-single-line-array-elements-together'] as never, {
	valid: [{ code: lines('const a = [', '  1 /* one */,', '', '  2,', '];'), name: 'a comment before the comma keeps the array gap' }],

	invalid: [
		{
			code: lines('const a = [', '  "first",', '', '  "second",', '];'),
			output: lines('const a = [', '  "first",', '  "second",', '];'),
			errors: 1,
		},
	],
});

tester.run('keep-single-line-enum-members-together', rules['keep-single-line-enum-members-together'] as never, {
	valid: [{ code: lines('enum E {', '  A = 1 /* one */,', '', '  B = 2,', '}'), name: 'a comment before the comma keeps the enum gap' }],

	invalid: [
		{
			code: lines('enum E {', '  A = 1,', '', '  B = 2,', '}'),
			output: lines('enum E {', '  A = 1,', '  B = 2,', '}'),
			errors: 1,
		},
	],
});

tester.run('keep-single-line-arguments-together', rules['keep-single-line-arguments-together'] as never, {
	valid: [
		{ code: lines('run(', '  a', '  ,', '', '  b', ');'), name: 'a comma on a line of its own keeps the gap' },
		{ code: lines('foo(', '  1 /* default */,', '', '  bar,', ');'), name: 'a comment before the comma keeps the call gap' },
	],

	invalid: [
		{
			code: lines('foo(', '  1,', '', '  bar,', ');'),
			output: lines('foo(', '  1,', '  bar,', ');'),
			errors: 1,
			name: 'the control without a comment loses the blank line',
		},

		{
			code: lines('create(', '  "Application",', '', '  true,', ');'),
			output: lines('create(', '  "Application",', '  true,', ');'),
			errors: 1,
		},

		{
			code: lines('const x = new Thing(', '  one,', '', '  two,', ');'),
			output: lines('const x = new Thing(', '  one,', '  two,', ');'),
			errors: 1,
		},
	],
});

tester.run('keep-single-line-parameters-together', rules['keep-single-line-parameters-together'] as never, {
	valid: [
		{ code: lines('function f(', '  a: number /* one */,', '', '  b: number,', ') {}'), name: 'a comment before the comma keeps the parameter gap' },
	],

	invalid: [
		{
			code: lines('function make(', '  name: string,', '', '  count: number,', ') {}'),
			output: lines('function make(', '  name: string,', '  count: number,', ') {}'),
			errors: 1,
		},
	],
});

describe('a comment before the comma', () => {
	it('keeps the blank line and settles under the Stanza preset', () => {
		const source = lines('foo(', '  1 /* default */,', '', '  bar,', ');');
		assert.equal(stable(source, readPresetRules('stanza')), source);
	});

	it('keeps the blank line when the parser puts the separator inside the previous member', () => {
		const cases = [
			lines('type T = {', '  a: string /* c */,', '', '  b: string,', '};'),
			lines('interface I {', '  a: string /* c */;', '', '  b: string;', '}'),
			lines('class C {', '  a = 1 /* c */;', '', '  b = 2;', '}'),
			lines('a() /* c */;', '', 'b();'),
		];

		for (const level of ['recommended', 'stanza'] as const) {
			for (const source of cases) {
				assert.equal(stable(source, readPresetRules(level)), source);
			}
		}
	});
});
