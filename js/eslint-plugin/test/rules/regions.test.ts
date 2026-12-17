import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import { Linter } from 'eslint';

import { readRegions } from '../../src/analysis/regions.ts';
import nameClosing from '../../src/rules/name-closing-region-marker.ts';
import removeEmpty from '../../src/rules/remove-empty-regions.ts';
import separate from '../../src/rules/separate-region-markers.ts';
import { createConfig, createRuleTester, crlf, fix, formatWithPrettier, lines } from '../helpers.ts';

const tight = [{ regionPadding: 'tight' }];

createRuleTester().run('separate-region-markers', separate as never, {
	valid: [
		{
			code: lines('class C {', '  a = 1;', '', '  // #region Fields', '', '  b = 2;', '', '  // #endregion', '', '  c = 3;', '}'),
			name: 'a separated region',
		},

		{ code: lines('a();', 'b(); // #region X', 'c();', 'd(); // #endregion X', 'e();'), name: 'a marker that trails code is a note' },
		{ code: lines('a();', '/* #region X */', 'b();', '/* #endregion X */', 'c();'), name: 'a block comment is no marker, as an editor folds none' },
		{ code: lines('a();', '/// #region X', 'b();', '/// #endregion X', 'c();'), name: 'a triple slash comment is no marker' },
		{ code: lines('a();', '// regional', 'b();', '// regionize', 'c();'), name: 'the keyword ends at a word boundary' },
		{ code: lines('const text = `', '// #region X', 'b();', '// #endregion X', '`;'), name: 'a marker inside a template literal is text' },
		{ code: lines("const text = '// #region X';", "const other = '// #endregion X';"), name: 'a marker inside a string is text' },
		{ code: lines('/*', '// #region X', '*/', 'a();', '/*', '// #endregion X', '*/'), name: 'a marker inside a block comment is text' },
		{ code: lines('a();', '// #region Unclosed', 'b();'), name: 'an opening marker with no closing one is left alone' },
		{ code: lines('a();', 'b();', '// #endregion Stray', 'c();'), name: 'a closing marker with no opening one is left alone' },
		{ code: lines('// #region X', '', 'a();', '', '// #endregion X'), name: 'a region at the edges of a file keeps no blank line beside the file' },

		{
			code: lines('a();', '', '// #region X', 'b();', '// #endregion X', '', 'c();'),
			options: tight,
			name: 'a tight region leaves the inside as written',
		},

		{
			code: lines('a();', '', '// #region X', '', 'b();', '', '// #endregion X', '', 'c();'),
			options: tight,
			name: 'a tight region leaves a blank line inside as written',
		},

		{ code: lines('a();', '', '// #region A', '// #endregion A', '', 'b();'), name: 'an empty region keeps its markers together' },

		{
			code: lines('switch (a) {', '  case 1:', '    // #region X', '', '    run();', '', '    // #endregion X', '', '  default:', '}'),
			name: 'a marker below a case label',
		},

		{
			code: lines('function f() {', '  // #region X', '', '  run();', '', '  // #endregion X', '}'),
			name: 'a marker beside the braces of its block',
		},

		{ code: lines('run(', '  // #region X', '', '  a,', '', '  // #endregion X', ');'), name: 'a marker beside the parentheses of a call' },
		{ code: lines('const list = [', '  // #region X', '', '  a,', '', '  // #endregion X', '];'), name: 'a marker beside the brackets of an array' },
	],

	invalid: [
		{
			code: lines('class C {', '  a = 1;', '  // #region Fields', '  b = 2;', '  // #endregion', '  c = 3;', '}'),
			output: lines('class C {', '  a = 1;', '', '  // #region Fields', '', '  b = 2;', '', '  // #endregion', '', '  c = 3;', '}'),
			errors: 4,
			name: 'the four gaps of a region',
		},

		{
			code: lines('class C {', '  a() {}', '  // #region G', '  b() {}', '  // #endregion G', '  c() {}', '}'),
			output: lines('class C {', '  a() {}', '', '  // #region G', '', '  b() {}', '', '  // #endregion G', '', '  c() {}', '}'),
			errors: 4,
			name: 'a marker after a member body, whose brace is no brace of the container',
		},

		{
			code: lines('a();', '// The counters.', '// #region Fields', 'b();', '// Kept in sync.', '// #endregion Fields', 'c();'),
			output: lines('a();', '', '// The counters.', '// #region Fields', '', 'b();', '', '// Kept in sync.', '// #endregion Fields', '', 'c();'),
			errors: 4,
			name: 'a comment directly above a marker takes the blank line',
		},

		{
			code: lines('a();', '// A note.', '', '// #region X', 'b();', '// #endregion X', 'c();'),
			output: lines('a();', '// A note.', '', '// #region X', '', 'b();', '', '// #endregion X', '', 'c();'),
			errors: 3,
			name: 'a comment a blank line above a marker is no comment of it',
		},

		{
			code: lines('a();', '// #region A', '// #endregion A', 'b();'),
			output: lines('a();', '', '// #region A', '// #endregion A', '', 'b();'),
			errors: 2,
			name: 'an empty region keeps its markers together',
		},

		{
			code: lines(
				'class C {',
				'  // #region First',
				'  a = 1;',
				'  // #endregion First',
				'  // #region Second',
				'  b = 2;',
				'  // #endregion Second',
				'}',
			),

			output: lines(
				'class C {',
				'  // #region First',
				'',
				'  a = 1;',
				'',
				'  // #endregion First',
				'  // #region Second',
				'',
				'  b = 2;',
				'',
				'  // #endregion Second',
				'}',
			),

			errors: 4,
			name: 'two regions that follow one another pad their own gaps only',
		},

		{
			code: lines('// #region Start', 'run();', '// #endregion Start'),
			output: lines('// #region Start', '', 'run();', '', '// #endregion Start'),
			errors: 2,
			name: 'a region at the edge of a file pads its inside',
		},

		{
			code: lines('switch (a) {', '  case 1:', '    run();', '    // #region X', '    go();', '    // #endregion X', '  default:', '}'),

			output: lines(
				'switch (a) {',
				'  case 1:',
				'    run();',
				'',
				'    // #region X',
				'',
				'    go();',
				'',
				'    // #endregion X',
				'',
				'  default:',
				'}',
			),

			errors: 4,
			name: 'a marker before the label of the next section is judged by its own lines',
		},

		{
			code: lines('a();', '// #region X', 'b();', '// #region Y', 'c();', '// #endregion Y', 'd();', '// #endregion X', 'e();'),

			output: lines(
				'a();',
				'',
				'// #region X',
				'',
				'b();',
				'',
				'// #region Y',
				'',
				'c();',
				'',
				'// #endregion Y',
				'',
				'd();',
				'',
				'// #endregion X',
				'',
				'e();',
			),

			errors: 8,
			name: 'nested regions',
		},

		{
			code: lines('const list = [', '  a,', '  // #region X', '  b,', '  // #endregion X', '  c,', '];'),
			output: lines('const list = [', '  a,', '', '  // #region X', '', '  b,', '', '  // #endregion X', '', '  c,', '];'),
			errors: 4,
			name: 'a region among the elements of an array',
		},

		{
			code: lines('a();', '// #region Name with spaces and (parentheses)', 'b();', '// #endregion Name with spaces and (parentheses)', 'c();'),

			output: lines(
				'a();',
				'',
				'// #region Name with spaces and (parentheses)',
				'',
				'b();',
				'',
				'// #endregion Name with spaces and (parentheses)',
				'',
				'c();',
			),

			errors: 4,
			name: 'a name with spaces',
		},

		{
			code: lines('a();', '//region X', 'b();', '//endregion X', 'c();'),
			output: lines('a();', '', '//region X', '', 'b();', '', '//endregion X', '', 'c();'),
			errors: 4,
			name: 'a marker without the hash or the space',
		},

		{
			code: crlf(lines('a();', '// #region X', 'b();', '// #endregion X', 'c();')),
			output: crlf(lines('a();', '', '// #region X', '', 'b();', '', '// #endregion X', '', 'c();')),
			errors: 4,
			name: 'a file with CRLF line endings keeps them',
		},

		{
			code: lines('a();', '// #region X', 'b();', '// #endregion X', 'c();'),
			output: lines('a();', '', '// #region X', 'b();', '// #endregion X', '', 'c();'),
			options: tight,
			errors: 2,
			name: 'a tight region pads the outside only',
		},

		{
			code: lines('switch (a) {', '  case 1:', '    run();', '    // #region X', '    go();', '    // #endregion X', '  default:', '}'),
			output: lines('switch (a) {', '  case 1:', '    run();', '', '    // #region X', '    go();', '    // #endregion X', '', '  default:', '}'),
			options: tight,
			errors: 2,
			name: 'a tight region keeps the exceptions of a padded one',
		},

		{
			code: lines('a();', '// #region X', 'b();', '// #endregion X', 'c();'),
			output: lines('a();', '', '// #region X', '', 'b();', '', '// #endregion X', '', 'c();'),
			options: [{ regionPadding: 'padded' }],
			errors: 4,
			name: 'a padded region, as written',
		},
	],
});

createRuleTester().run('name-closing-region-marker', nameClosing as never, {
	valid: [
		{ code: lines('// #region Fields', 'a();', '// #endregion Fields') },
		{ code: lines('// #region', 'a();', '// #endregion Note'), name: 'a region with no name has none to copy' },
		{ code: lines('// #region Fields', 'a();', '// #endregion Other // keep this note'), name: 'a closing marker with a note is left alone' },

		{
			code: lines('// #region Fields', 'a();', '// #endregion Other /* keep this note */'),
			name: 'a closing marker with a block note is left alone',
		},

		{ code: lines('a();', '// #endregion', 'b();'), name: 'a closing marker that closes nothing is left alone' },
		{ code: lines('// #region Fields', 'a();'), name: 'an opening marker that nothing closes is left alone' },
		{ code: lines('a();', '// #region Fields // #endregion'), name: 'a marker inside another comment is text' },
		{ code: lines('const text = `', '// #region Fields', '// #endregion', '`;'), name: 'a marker inside a template literal is text' },
	],

	invalid: [
		{
			code: lines('// #region Fields', 'a();', '// #endregion'),
			output: lines('// #region Fields', 'a();', '// #endregion Fields'),
			errors: 1,
			name: 'a bare closing marker takes the name',
		},

		{
			code: lines('// #region Fields', 'a();', '// #endregion Other'),
			output: lines('// #region Fields', 'a();', '// #endregion Fields'),
			errors: 1,
			name: 'a name that does not match is rewritten',
		},

		{
			code: lines('// #region Fields and counters (mutable)', 'a();', '// #endregion'),
			output: lines('// #region Fields and counters (mutable)', 'a();', '// #endregion Fields and counters (mutable)'),
			errors: 1,
			name: 'the whole label is copied, spaces and parentheses included',
		},

		{
			code: lines('// #region Fields // a note', 'a();', '// #endregion'),
			output: lines('// #region Fields // a note', 'a();', '// #endregion Fields // a note'),
			errors: 1,
			name: 'a plain note on the opening marker is copied with the label',
		},

		{
			code: lines('// #region "a // b"', 'a();', '// #endregion'),
			output: lines('// #region "a // b"', 'a();', '// #endregion "a // b"'),
			errors: 1,
			name: 'a quoted comment opener is copied',
		},

		{
			code: lines('// #region see a // b', 'a();', '// #endregion'),
			output: lines('// #region see a // b', 'a();', '// #endregion see a // b'),
			errors: 1,
			name: 'text after a second comment opener is copied',
		},

		...['// eslint-disable-line', '// eslint-disable-line no-undef', '/* eslint-disable-line */', '// @ts-ignore', '// prettier-ignore'].map(
			(directive) => ({
				code: lines(`// #region Fields ${directive}`, 'a();', '// #endregion'),
				output: lines(`// #region Fields ${directive}`, 'a();', '// #endregion Fields'),
				errors: 1,
				name: `the tool directive ${directive} on the opening marker is not copied`,
			}),
		),

		{
			code: lines('// #region Fields // a note // eslint-disable-line', 'a();', '// #endregion'),
			output: lines('// #region Fields // a note // eslint-disable-line', 'a();', '// #endregion Fields // a note'),
			errors: 1,
			name: 'a note before a directive is copied and the directive is not',
		},

		{
			code: lines('// #region C# helpers', 'a();', '// #endregion C#'),
			output: lines('// #region C# helpers', 'a();', '// #endregion C# helpers'),
			errors: 1,
			name: 'the text after the keyword is the name, so a hash inside it is no note',
		},

		{
			code: lines('// #region Fields', 'a();', '// #endregion Other// not a note'),
			output: lines('// #region Fields', 'a();', '// #endregion Fields'),
			errors: 1,
			name: 'a comment opener that sticks to the name is part of the name',
		},

		{
			code: lines('// #region Outer', '// #region Inner', 'a();', '// #endregion', '// #endregion'),
			output: lines('// #region Outer', '// #region Inner', 'a();', '// #endregion Inner', '// #endregion Outer'),
			errors: 2,
			name: 'nested regions pair each closing marker with the innermost open one',
		},

		{
			code: lines('//region Fields', 'a();', '//endregion'),
			output: lines('//region Fields', 'a();', '//endregion Fields'),
			errors: 1,
			name: 'a marker without the hash keeps its spelling',
		},

		{
			code: lines('// #region Fields', 'a();', '// #endregion   '),
			output: lines('// #region Fields', 'a();', '// #endregion Fields'),
			errors: 1,
			name: 'the space after the keyword goes with the old name',
		},

		{
			code: crlf(lines('// #region Fields', 'a();', '// #endregion')),
			output: crlf(lines('// #region Fields', 'a();', '// #endregion Fields')),
			errors: 1,
			name: 'a file with CRLF line endings keeps them',
		},

		{
			code: lines('// #region Stray', '// #region Fields', 'a();', '// #endregion'),
			output: lines('// #region Stray', '// #region Fields', 'a();', '// #endregion Fields'),
			errors: 1,
			name: 'an opening marker that nothing closes pairs with nothing',
		},
	],
});

createRuleTester().run('remove-empty-regions', removeEmpty as never, {
	valid: [
		{ code: lines('// #region Fields', 'a();', '// #endregion Fields') },
		{ code: lines('// #region Fields', '// A note.', '// #endregion Fields'), name: 'a region that holds a comment is left alone' },
		{ code: lines('// #region Fields', '/* A note. */', '// #endregion Fields'), name: 'a region that holds a block comment is left alone' },

		{
			code: lines('// #region Outer', '// #region Inner', 'a();', '// #endregion Inner', '// #endregion Outer'),
			name: 'a region whose nested region holds code',
		},

		{ code: lines('a();', '// #region Unclosed', 'b();'), name: 'an opening marker with no closing one' },
		{ code: lines('a();', '// #endregion Stray', 'b();'), name: 'a closing marker with no opening one' },
		{ code: lines('a();', '// #endregion', '// #region', 'b();'), name: 'markers in the wrong order pair with nothing' },
		{ code: lines('const text = `', '// #region A', '// #endregion A', '`;'), name: 'markers inside a template literal' },
		{ code: lines('a(); // #region A', 'b(); // #endregion A'), name: 'trailing notes are no markers' },
	],

	invalid: [
		{
			code: lines('a();', '', '// #region Fields', '// #endregion Fields', '', 'b();'),
			output: lines('a();', '', 'b();'),
			errors: 1,
			name: 'a blank line beside the region stays as one',
		},

		{
			code: lines('a();', '// #region Fields', '// #endregion Fields', 'b();'),
			output: lines('a();', 'b();'),
			errors: 1,
			name: 'a tight region leaves no blank line behind',
		},

		{
			code: lines('a();', '// #region Fields', '', '// #endregion Fields', 'b();'),
			output: lines('a();', 'b();'),
			errors: 1,
			name: 'a blank line inside the region goes with it and leaves none behind',
		},

		{
			code: lines(
				'class C {',
				'  a = 1;',
				'',
				'  // #region Outer',
				'  // #region Inner',
				'  // #endregion Inner',
				'  // #endregion Outer',
				'',
				'  b = 2;',
				'}',
			),

			output: lines('class C {', '  a = 1;', '', '  b = 2;', '}'),
			errors: 1,
			name: 'nested empty regions go together',
		},

		{
			code: lines('// #region Outer', '// #region Inner', '// #endregion Inner', 'a();', '// #endregion Outer'),
			output: lines('// #region Outer', 'a();', '// #endregion Outer'),
			errors: 1,
			name: 'an empty region inside a region that holds code goes alone',
		},

		{
			code: lines('// #region First', '// #endregion First', '', '// #region Second', '// #endregion Second', '', 'a();'),
			output: lines('a();'),
			errors: 1,
			name: 'empty regions that only blank lines separate are one run, which a file start leaves no blank line above',
		},

		{
			code: lines('// #region First', '// #endregion First', '// #region Second', '// #endregion Second', 'a();'),
			output: lines('a();'),
			errors: 1,
			name: 'empty regions that nothing separates are one run',
		},

		{
			code: lines('a();', '', '// #region First', '// #endregion First', '', 'b();', '', '// #region Second', '// #endregion Second', '', 'c();'),
			output: lines('a();', '', 'b();', '', 'c();'),
			errors: 2,
			name: 'code between two empty regions makes two runs',
		},

		{
			code: lines('// #region Header', '// #endregion Header', '', 'a();'),
			output: lines('a();'),
			errors: 1,
			name: 'an empty region at the start of a file leaves no blank line at the top',
		},

		{
			code: lines('a();', '', '// #region Footer', '// #endregion Footer'),
			output: lines('a();'),
			errors: 1,
			name: 'an empty region at the end of a file leaves no blank line at the bottom',
		},

		{
			code: lines('// #region Only', '// #endregion Only'),
			output: '',
			errors: 1,
			name: 'a region that is the whole file leaves nothing',
		},

		{
			code: lines('function f() {', '  // #region Empty', '  // #endregion Empty', '}'),
			output: lines('function f() {', '}'),
			errors: 1,
			name: 'a region that is the whole body of a block',
		},

		{
			code: crlf(lines('a();', '', '// #region Fields', '// #endregion Fields', '', 'b();')),
			output: crlf(lines('a();', '', 'b();')),
			errors: 1,
			name: 'a file with CRLF line endings keeps them',
		},

		{
			code: crlf(lines('a();', '', '// #region Fields', '// #endregion Fields', 'b();')),
			output: crlf(lines('a();', '', 'b();')),
			errors: 1,
			name: 'the blank line that stays is written with the line ending of the file',
		},

		{
			code: lines('a();', '// #region', '// #endregion', 'b();'),
			output: lines('a();', 'b();'),
			errors: 1,
			name: 'a region with no name',
		},
	],
});

describe('the markers an editor folds', () => {
	it('are read from comments only, so the lines of a string, a template or a block comment are no marker', () => {
		const source = lines(
			'// #region One',
			"const a = '// #region Two';",
			'/* // #region Three */',
			'  // region Four',
			'b(); // #region Five',
			'/// #region Six',
			'// regional',
			'// #endregion One',
			'//endregion',
		);

		const linter = new Linter();

		linter.verify(source, createConfig({}), { filename: 'file.ts' });

		const regions = readRegions(linter.getSourceCode() as never);

		assert.deepEqual(
			regions.markers.map((marker) => `${marker.kind}:${marker.label}`),
			['start:One', 'start:Four', 'end:One', 'end:'],
		);

		// Each closing marker takes the innermost open region, whatever name it carries, so the first closes Four and the second closes One.
		assert.deepEqual(
			regions.regions.map((region) => `${region.start.label}:${region.end.label}`),
			['One:', 'Four:One'],
		);
	});
});

describe('the region rules and Prettier', () => {
	const rules = { 'separate-region-markers': 'error', 'name-closing-region-marker': 'error', 'remove-empty-regions': 'error' } as const;

	it('keep the text the rules write, which holds a blank line beside each marker', async () => {
		const source = lines(
			'class Catalog {',
			'	private count = 0;',
			'	// #region Counters',
			'	private total = 0;',
			'	// #endregion',
			'	// #region Nothing',
			'	// #endregion Nothing',
			'	private label = 1;',
			'}',
			'',
			'export function load() {',
			'	// #region Result',
			'	return 1;',
			'	// #endregion',
			'}',
			'',
			'// #endregion Stray',
		);

		const fixed = fix(source, rules);

		assert.equal(await formatWithPrettier(fixed, 'file.ts'), fixed);
		assert.ok(!fixed.includes('Nothing'));
		assert.ok(fixed.includes('// #endregion Counters'));
	});
});
