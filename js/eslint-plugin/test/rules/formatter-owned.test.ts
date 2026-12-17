import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import collapseExtraBlankLines from '../../src/rules/collapse-extra-blank-lines.ts';
import keepDecoratorWithDeclaration from '../../src/rules/keep-decorator-with-declaration.ts';
import keepMultiLineDeclaratorsTogether from '../../src/rules/keep-multi-line-declarators-together.ts';
import keepSingleLineDeclaratorsTogether from '../../src/rules/keep-single-line-declarators-together.ts';
import removeJsxElementPadding from '../../src/rules/remove-jsx-element-padding.ts';
import separateMultiLineDeclarators from '../../src/rules/separate-multi-line-declarators.ts';
import { createRuleTester, crlf, fix, fixWithPreset, lines, readPresetRules, reporters, stable } from '../helpers.ts';

const tester = createRuleTester();

tester.run('collapse-extra-blank-lines', collapseExtraBlankLines as never, {
	valid: [
		{ code: lines('const a = 1;', '', 'const b = 2;') },
		{ code: lines('const a = `x', '', '', '', 'y`;') },
		{ code: lines('/*', '', '', '', ' */', 'run();') },
		{ code: lines("const a = 'x';", '', '// note', '', 'run();') },
		{ code: 'run();\n\n   ' },
		{ code: lines('const el = <div title="first', '', '', '', 'last" />;'), filename: 'file.tsx' },
	],

	invalid: [
		{
			code: lines('const a = 1;', '', '', '', 'const b = 2;'),
			output: lines('const a = 1;', '', 'const b = 2;'),
			errors: 1,
		},

		{
			code: lines('class A {', '  a = 1;', '  ', '', '  b = 2;', '}'),
			output: lines('class A {', '  a = 1;', '', '  b = 2;', '}'),
			errors: 1,
		},

		{
			code: lines('run(', '  a,', '', '', '  b,', ');'),
			output: lines('run(', '  a,', '', '  b,', ');'),
			errors: 1,
		},

		{
			code: lines('run();', '', '', '// note', '', '', 'run();'),
			output: lines('run();', '', '// note', '', 'run();'),
			errors: 2,
		},

		{
			code: lines('', '', 'run();'),
			output: lines('', 'run();'),
			errors: 1,
		},

		{
			code: crlf(lines('run();', '', '', 'run();')),
			output: crlf(lines('run();', '', 'run();')),
			errors: 1,
		},

		{
			code: lines('const a = (', '  <div>', '    <A />', '', '', '', '    <B />', '  </div>', ');'),
			output: lines('const a = (', '  <div>', '    <A />', '', '    <B />', '  </div>', ');'),
			filename: 'file.tsx',
			errors: 1,
		},
	],
});

tester.run('keep-decorator-with-declaration', keepDecoratorWithDeclaration as never, {
	valid: [
		{ code: lines('@a()', '@b()', 'class A {}') },
		{ code: lines('@a()', '', '// note', 'class A {}') },
		{ code: lines('@a() class A {}') },
		{ code: lines('@b() // trail', '// own line', '', 'class X {}') },
		{ code: lines('@b() /* spans', '  lines */', '', 'class X {}') },
		{ code: lines('@b() // eslint-disable-next-line no-unused-vars', '', 'class X {}') },
		{ code: lines('@b() /* eslint-disable-next-line no-unused-vars */', '', 'class X {}') },
		{ code: lines('@b() // oxlint-disable-next-line no-unused-vars', '', 'class X {}') },
		{ code: lines('@b() // deno-lint-ignore no-unused-vars', '', 'class X {}') },
		{ code: lines('class A {', '  @a()', '  b = 1;', '}') },
	],

	invalid: [
		{
			code: lines('@a()', '', '@b()', '', 'class A {}'),
			output: lines('@a()', '@b()', 'class A {}'),
			errors: 2,
		},

		{
			code: lines('@b() /* deno-lint-ignore no-unused-vars */', '', 'class X {}'),
			output: lines('@b() /* deno-lint-ignore no-unused-vars */', 'class X {}'),
			errors: 1,
		},

		{
			code: lines('@b() // eslint-disable-next-lines are odd', '', 'class X {}'),
			output: lines('@b() // eslint-disable-next-lines are odd', 'class X {}'),
			errors: 1,
		},

		{
			code: lines('@b() // trail', '', 'class X {}'),
			output: lines('@b() // trail', 'class X {}'),
			errors: 1,
		},

		{
			code: lines('@a()', '', 'export class A {}'),
			output: lines('@a()', 'export class A {}'),
			errors: 1,
		},

		{
			code: lines('class A {', '  @a()', '', '', '  b = 1;', '', '  @c()', '', '  m() {}', '}'),
			output: lines('class A {', '  @a()', '  b = 1;', '', '  @c()', '  m() {}', '}'),
			errors: 2,
		},

		{
			code: lines('class A {', '  constructor(', '    @a()', '', '    b: string,', '  ) {}', '}'),
			output: lines('class A {', '  constructor(', '    @a()', '    b: string,', '  ) {}', '}'),
			errors: 1,
		},
	],
});

const multiLine = ['const a = {', '    b: 1,', '  },'];

tester.run('separate-multi-line-declarators', separateMultiLineDeclarators as never, {
	valid: [
		{ code: lines(...multiLine, '', '  c = 2;') },
		{ code: lines('const a = 1,', '  c = 2;') },
		{ code: lines('for (let i = 0,', '  j = [', '    1,', '  ]; i < 1; i++) {}') },
		{ code: lines('for (const a of [', '  1,', ']) {}') },
		{ code: lines('const a = 1;') },
	],

	invalid: [
		{
			code: lines(...multiLine, '  c = 2;'),
			output: lines(...multiLine, '', '  c = 2;'),
			errors: 1,
		},

		{
			code: lines('let a = 1,', '  b = () => {', '    run();', '  },', '  c = 2;'),
			output: lines('let a = 1,', '', '  b = () => {', '    run();', '  },', '', '  c = 2;'),
			errors: 2,
		},
	],
});

tester.run('keep-multi-line-declarators-together', keepMultiLineDeclaratorsTogether as never, {
	valid: [{ code: lines(...multiLine, '  c = 2;') }, { code: lines(...multiLine, '', '  // note', '  c = 2;') }],
	invalid: [{ code: lines(...multiLine, '', '  c = 2;'), output: lines(...multiLine, '  c = 2;'), errors: 1 }],
});

tester.run('keep-single-line-declarators-together', keepSingleLineDeclaratorsTogether as never, {
	valid: [{ code: lines('const a = 1,', '  b = 2,', '  c = 3;') }, { code: lines(...multiLine, '', '  c = 2;') }],

	invalid: [
		{
			code: lines('const a = 1,', '', '  b = 2,', '', '  c = 3;'),
			output: lines('const a = 1,', '  b = 2,', '  c = 3;'),
			errors: 2,
		},
	],
});

tester.run('remove-jsx-element-padding', removeJsxElementPadding as never, {
	valid: [
		{ code: lines('const a = (', '  <div>', '    <A />', '  </div>', ');'), filename: 'file.tsx' },
		{ code: lines('const a = (', '  <p>', '', '    Text', '', '  </p>', ');'), filename: 'file.tsx' },
		{ code: lines('const a = (', '  <div>', '', '  </div>', ');'), filename: 'file.tsx' },
		{ code: lines('const a = (', '  <div>', '    <A />', '', '    <B />', '  </div>', ');'), filename: 'file.tsx' },
	],

	invalid: [
		{
			code: lines('const a = (', '  <div>', '', '    <A />', '', '', '  </div>', ');'),
			output: lines('const a = (', '  <div>', '    <A />', '  </div>', ');'),
			filename: 'file.tsx',
			errors: 2,
		},

		{
			code: lines('const a = (', '  <>', '    {/* note */}', '    <A />', '', '  </>', ');'),
			output: lines('const a = (', '  <>', '    {/* note */}', '    <A />', '  </>', ');'),
			filename: 'file.tsx',
			errors: 1,
		},
	],
});

describe('the rules a formatter undoes or agrees with', () => {
	it('settle with the other rules of the Stanza preset in one pass', () => {
		const code = lines(
			'@a()',
			'',
			'class A {',
			'  @b()',
			'',
			'  c = 1;',
			'}',
			'',
			'',
			'',
			'const d = 1,',
			'',
			'  e = 2;',
			'const f = {',
			'    g: 1,',
			'  },',
			'  h = 2;',
		);

		assert.equal(
			stable(code, readPresetRules('stanza')),
			lines('@a()', 'class A {', '  @b()', '  c = 1;', '}', '', 'const d = 1,', '  e = 2;', '', 'const f = {', '    g: 1,', '  },', '', '  h = 2;'),
		);
	});

	it('give a run of blank lines one report, from the rule that removes every line of it', () => {
		const samples: [string, string, string][] = [
			[
				'keep-single-line-array-elements-together',
				lines('const a = [', '  1,', '', '', '', '  2,', '];'),
				lines('const a = [', '  1,', '  2,', '];'),
			],

			['keep-decorator-with-declaration', lines('@a()', '', '', '', 'class A {}'), lines('@a()', 'class A {}')],
			['keep-jsdoc-block-with-declaration', lines('/** Doc. */', '', '', '', 'function f() {}'), lines('/** Doc. */', 'function f() {}')],
		];

		for (const [owner, code, fixed] of samples) {
			assert.deepEqual(reporters(code, readPresetRules('stanza')), [`stanza/${owner}`], owner);
			assert.equal(stable(code, readPresetRules('stanza')), fixed, owner);
		}
	});

	it('give a run inside an empty region or a tight suppression block one report, from the rule that removes it', () => {
		const samples: [string, string, string][] = [
			[
				'remove-empty-regions',
				lines('const a = 1;', '// #region Empty', '', '', '', '// #endregion', 'const b = 2;'),
				lines('const a = 1;', 'const b = 2;'),
			],

			[
				'remove-suppression-block-padding',
				lines('/* eslint-disable no-console */', '', '', '', 'console.log(1);', '/* eslint-enable no-console */'),
				lines('/* eslint-disable no-console */', 'console.log(1);', '/* eslint-enable no-console */'),
			],
		];

		for (const [owner, code, fixed] of samples) {
			const rules = { 'collapse-extra-blank-lines': 'error', [owner]: 'error' } as const;
			const settings = { stanza: { suppressionBlockPadding: 'tight' } };

			assert.deepEqual(reporters(code, rules, 'file.ts', settings), [`stanza/${owner}`], owner);
			assert.equal(stable(code, rules, settings), fixed, owner);
		}
	});

	it('let a directive above a multi-line decorator or on its first line silence the decorator rule', () => {
		const rule = 'stanza/keep-decorator-with-declaration';
		const rules = { 'keep-decorator-with-declaration': 'error', 'collapse-extra-blank-lines': 'error' } as const;

		const samples = [
			lines(`// eslint-disable-next-line ${rule}`, '@b(', '  1,', ')', '', 'class X {}'),
			lines(`@b( // eslint-disable-line ${rule}`, '  1,', ')', '', 'class X {}'),
			lines('class X {', `  // eslint-disable-next-line ${rule}`, '  @b(', '    1,', '  )', '', '  m() {}', '}'),
			lines('class X {', `  @b( // eslint-disable-line ${rule}`, '    1,', '  )', '', '  m() {}', '}'),
		];

		for (const code of samples) {
			assert.deepEqual(reporters(code, rules), [], code);
			assert.equal(stable(code, rules), code, code);
		}
	});

	it('collapse a run that the rule which would remove it is silenced at', () => {
		const code = lines(
			'const a = [',
			'  1,',
			'',
			'',
			'',
			'  // eslint-disable-next-line stanza/keep-single-line-array-elements-together',
			'  2,',
			'];',
		);

		assert.deepEqual(reporters(code, { 'collapse-extra-blank-lines': 'error', 'keep-single-line-array-elements-together': 'error' }), [
			'stanza/collapse-extra-blank-lines',
		]);
	});

	it('leave the lists of a declaration alone while no declarator rule is enabled', () => {
		const code = lines('const a = 1,', '', '  b = 2;');
		assert.equal(fix(code, { 'keep-single-line-array-elements-together': 'error' }), code);
	});

	it('leave the gap of two single-line declarators to the pair rule, which removes it at the Recommended level', () => {
		assert.equal(fixWithPreset(lines('const a = 1,', '', '  b = 2;'), 'recommended'), lines('const a = 1,', '  b = 2;'));
	});
});
