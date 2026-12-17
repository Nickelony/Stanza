import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import type { TSESTree } from '@typescript-eslint/utils';
import { Linter } from 'eslint';

import { isFileDirective, readSuppression } from '../../src/analysis/comments.ts';
import removePadding from '../../src/rules/remove-suppression-block-padding.ts';
import separate from '../../src/rules/separate-suppression-blocks.ts';
import { createConfig, createRuleTester, crlf, fix, formatWithPrettier, lines, reporters, stable } from '../helpers.ts';

const padded = { stanza: { suppressionBlockPadding: 'padded' } };
const disable = '/* eslint-disable no-console */';
const enable = '/* eslint-enable no-console */';

createRuleTester().run('separate-suppression-blocks', separate as never, {
	valid: [
		{ code: lines('a();', '', disable, 'b();', enable, '', 'c();'), name: 'a separated block' },
		{ code: lines('a();', disable, 'b();'), name: 'a disable that nothing enables is no block' },
		{ code: lines('a();', disable, 'b();', '/* eslint-enable no-alert */', 'c();'), name: 'an enable of other rules closes nothing' },

		{
			code: lines('a();', '// eslint-disable no-console', 'b();', '// eslint-enable no-console', 'c();'),
			name: 'ESLint reads no block from a line comment',
		},

		{
			code: lines('a();', '/* eslint-disable-next-line no-console */', 'b();', enable, 'c();'),
			name: 'a directive for the next line opens no block',
		},

		{ code: lines('a(); /* eslint-disable no-console */', 'b();', enable, 'c();'), name: 'a comment that trails code opens no block' },
		{ code: lines(disable, 'a();', enable), name: 'the edges of the file take no blank line' },
		{ code: lines('run(', '  a,', `  ${disable}`, '  b,', `  ${enable}`, '  c,', ');'), name: 'a block inside an argument list is no block' },

		{
			code: lines('function f() {', `  ${disable}`, '  a();', '}', 'function g() {', `  ${enable}`, '  b();', '}'),
			name: 'a pair in two bodies is no block',
		},

		{
			code: lines('function f() {', `  ${disable}`, '  a();', `  ${enable}`, '}'),
			name: 'a block beside the braces of its body takes no blank line there',
		},

		{
			code: lines('a();', '', '// #region R', disable, 'b();', enable, '// #endregion R', '', 'c();'),
			name: 'without the region rule the gap between a block and a region marker stays as written',
		},
	],

	invalid: [
		{
			code: lines('a();', disable, 'b();', enable, 'c();'),
			output: lines('a();', '', disable, 'b();', enable, '', 'c();'),
			errors: [{ messageId: 'missingAbove' }, { messageId: 'missingBelow' }],
			name: 'a block between statements',
		},

		{
			code: lines('a();', disable, 'b();', enable, 'c();'),
			output: lines('a();', '', disable, '', 'b();', '', enable, '', 'c();'),
			settings: padded,
			errors: 4,
			name: 'a padded block',
		},

		{
			code: lines('a();', '/* eslint-disable no-console, no-alert -- legacy */', 'b();', '/* eslint-enable no-alert,no-console */', 'c();'),
			output: lines('a();', '', '/* eslint-disable no-console, no-alert -- legacy */', 'b();', '/* eslint-enable no-alert,no-console */', '', 'c();'),
			errors: 2,
			name: 'the rules pair whatever their order, and a description is allowed',
		},

		{
			code: lines('a();', '// Old API.', disable, 'b();', enable, 'c();'),
			output: lines('a();', '', '// Old API.', disable, 'b();', enable, '', 'c();'),
			errors: 2,
			name: 'a comment directly above the opening comment moves with it',
		},

		{
			code: lines('a();', '/* eslint-disable */', 'b();', '/* eslint-enable */', 'c();'),
			output: lines('a();', '', '/* eslint-disable */', 'b();', '/* eslint-enable */', '', 'c();'),

			errors: [
				{ messageId: 'missingAboveOpening', line: 4 },
				{ messageId: 'missingBelow', line: 4 },
			],

			name: 'a disable of every rule moves the report of its own line to the enable',
		},

		{
			code: lines('a();', '// #region R', disable, 'b();', enable, '// #endregion R', 'c();'),
			output: lines('a();', '', '// #region R', disable, 'b();', enable, '// #endregion R', 'c();'),
			errors: [{ messageId: 'missingAbove' }],
			name: 'without the region rule a region marker moves with the block, and the gap between the two stays as written',
		},

		{
			code: lines('a();', '// #region R', disable, 'b();', enable, '// #endregion R', 'c();'),
			output: lines('a();', '', '// #region R', disable, '', 'b();', '', enable, '// #endregion R', 'c();'),
			settings: padded,
			errors: 3,
			name: 'without the region rule a padded block writes no blank line beside a region marker',
		},
	],
});

createRuleTester().run('remove-suppression-block-padding', removePadding as never, {
	valid: [
		{ code: lines('a();', '', disable, 'b();', enable, '', 'c();'), name: 'a tight block' },
		{ code: lines('a();', disable, '', '// note', 'b();', '// note', '', enable, 'c();'), name: 'a comment inside keeps the gap' },
		{ code: lines('a();', disable, '', enable, 'c();'), name: 'an empty block keeps its gap' },
		{ code: lines('a();', disable, '', 'b();'), name: 'a disable with no enable keeps its gap' },
		{ code: lines('a();', disable, '', 'b();', '', enable, 'c();'), settings: padded, name: 'a padded block keeps its blank lines' },
	],

	invalid: [
		{
			code: lines('a();', '', disable, '', '', 'b();', '', enable, '', 'c();'),
			output: lines('a();', '', disable, 'b();', enable, '', 'c();'),
			errors: 2,
			name: 'the blank lines inside a tight block',
		},

		{
			code: lines('/* eslint-disable */', '', 'b();', '/* eslint-enable */'),
			output: lines('/* eslint-disable */', 'b();', '/* eslint-enable */'),
			errors: [{ messageId: 'paddingBelowOpening', line: 4 }],
			name: 'a disable of every rule moves the report to the enable',
		},
	],
});

/** Reads the first comment of a source as ESLint parses it. */
function commentOf(code: string): TSESTree.Comment {
	const value = code.startsWith('//') ? code.slice(2) : code.slice(2, -2);
	return { type: code.startsWith('//') ? 'Line' : 'Block', value } as TSESTree.Comment;
}

describe('the one reading of a suppression comment', () => {
	it('reads a disable and an enable block comment with the rules it names, sorted', () => {
		assert.deepEqual(readSuppression(commentOf('/* eslint-disable b, a */')), { kind: 'start', rules: ['a', 'b'] });
		assert.deepEqual(readSuppression(commentOf('/* eslint-enable a,b -- done */')), { kind: 'end', rules: ['a', 'b'] });
		assert.deepEqual(readSuppression(commentOf('/* eslint-disable */')), { kind: 'start', rules: [] });
	});

	it('reads no block from a line comment or a directive for one line', () => {
		assert.equal(readSuppression(commentOf('// eslint-disable a')), undefined);
		assert.equal(readSuppression(commentOf('/* eslint-disable-next-line a */')), undefined);
		assert.equal(readSuppression(commentOf('/* eslint-disable-line a */')), undefined);
	});

	it('reads a directive for the whole file apart from one for the line below it', () => {
		assert.equal(isFileDirective(commentOf('/* eslint-disable */')), true);
		assert.equal(isFileDirective(commentOf('// @ts-nocheck')), true);
		assert.equal(isFileDirective(commentOf('/* eslint-disable-next-line a */')), false);
		assert.equal(isFileDirective(commentOf('// @ts-expect-error')), false);
	});

	it('reads no ESLint directive for the whole file from a line comment, which ESLint does not read', () => {
		assert.equal(isFileDirective(commentOf('// eslint-disable no-console')), false);
		assert.equal(isFileDirective(commentOf('// eslint-env node')), false);

		assert.equal(
			fix(lines('// eslint-disable no-console', 'run();'), { 'separate-file-header': 'error' }),
			lines('// eslint-disable no-console', 'run();'),
		);
	});

	it('reads a TypeScript directive for the whole file from a line comment only, as TypeScript does', () => {
		assert.equal(isFileDirective(commentOf('/// @ts-check')), true);
		assert.equal(isFileDirective(commentOf('/// @ts-nocheck')), true);
		assert.equal(isFileDirective(commentOf('/* @ts-nocheck */')), false);
		assert.equal(isFileDirective(commentOf('/** @ts-check */')), false);

		assert.equal(fix(lines('/// @ts-check', 'run();'), { 'separate-file-header': 'error' }), lines('/// @ts-check', '', 'run();'));
		assert.equal(fix(lines('/* @ts-nocheck */', 'run();'), { 'separate-file-header': 'error' }), lines('/* @ts-nocheck */', 'run();'));
	});
});

describe('the suppression rules', () => {
	const both = { 'separate-suppression-blocks': 'error', 'remove-suppression-block-padding': 'error' } as const;

	const ids = ['no-alert', "'no-alert'", '"no-alert"'];

	for (const opening of ids) {
		for (const closing of ids) {
			it('pairs a disable of ' + opening + ' with an enable of ' + closing, () => {
				const start = '/* eslint-disable ' + opening + ' */';
				const end = '/* eslint-enable ' + closing + ' */';
				const source = lines('a();', start, '', 'alert();', '', end, 'c();');

				assert.equal(stable(source, both), lines('a();', '', start, 'alert();', end, '', 'c();'));
			});
		}
	}

	it('leaves the gap when the quoted IDs name different rules', () => {
		const source = lines('a();', '/* eslint-disable "no-alert" */', 'b();', "/* eslint-enable 'no-console' */", 'c();');
		assert.equal(stable(source, both), source);
	});

	it('keep the line ending of a CRLF file', () => {
		const code = crlf(lines('a();', disable, '', 'b();', enable, 'c();'));
		assert.equal(fix(code, both), crlf(lines('a();', '', disable, 'b();', enable, '', 'c();')));
	});

	it('leave a report at the opening comment silenced by a directive that names the rule', () => {
		const nextLine = '// eslint-disable-next-line stanza/separate-suppression-blocks';
		const above = lines('a();', nextLine, disable, 'b();', enable, 'c();');
		const separateOnly = { 'separate-suppression-blocks': 'error' } as const;

		assert.deepEqual(
			new Linter().verify(above, createConfig(separateOnly), { filename: 'file.ts' }).map((message) => message.line),
			[5],
		);

		const own = lines(
			'a();',
			'/* eslint-disable stanza/separate-suppression-blocks */',
			'b();',
			'/* eslint-enable stanza/separate-suppression-blocks */',
			'c();',
		);

		assert.deepEqual(
			new Linter().verify(own, createConfig(separateOnly), { filename: 'file.ts' }).map((message) => message.messageId),
			['missingBelow'],
		);

		const paddedSource = lines(
			'a();',
			'',
			'/* eslint-disable stanza/remove-suppression-block-padding */',
			'',
			'b();',
			'/* eslint-enable stanza/remove-suppression-block-padding */',
			'c();',
		);

		assert.deepEqual(reporters(paddedSource, { 'remove-suppression-block-padding': 'error' }), []);
	});

	it('refuse a padding setting outside its two words', () => {
		assert.throws(() => fix('a();\n', both, { stanza: { suppressionBlockPadding: 'loose' } }), /suppressionBlockPadding/);
	});

	it('report the gaps of a block, so the commented sibling rule asks for none of them', () => {
		const code = lines('a();', '// note', disable, 'b();', enable, '// note', 'c();');
		const rules = { ...both, 'separate-commented-siblings': 'error' } as const;

		assert.deepEqual(reporters(code, rules), ['stanza/separate-suppression-blocks', 'stanza/separate-suppression-blocks']);
		assert.equal(fix(code, rules), lines('a();', '', '// note', disable, 'b();', enable, '', '// note', 'c();'));
	});

	it('write blank lines that Prettier keeps', async () => {
		for (const settings of [{}, padded]) {
			const source = lines('a();', disable, 'b();', enable, 'c();', 'function f() {', `  ${disable}`, '  d();', `  ${enable}`, '  return 1;', '}');
			const fixed = fix(await formatWithPrettier(source, 'file.ts'), both, settings);

			assert.equal(await formatWithPrettier(fixed, 'file.ts'), fixed);
		}
	});
});
