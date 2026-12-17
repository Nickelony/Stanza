import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import { Linter } from 'eslint';

import {
	createConfig,
	crlf,
	fix,
	fixOneByOne,
	fixRule,
	fixWithPreset,
	lines,
	readPresetRules,
	reporters,
	settled,
	type Entries,
} from '../helpers.ts';

/** Fixes a source with the rules and checks that one pass settles it, that every order of the fixes writes one text, and that a second fix leaves it as written. */
function settle(source: string, rules: Entries, label = ''): string {
	const config = createConfig(rules);
	const linter = new Linter();

	// ESLint counts the fix passes only when it collects stats.
	const options = { filename: 'file.ts', stats: true };
	const output = linter.verifyAndFix(source, config, options).output;

	assert.ok(linter.getFixPassCount() <= 1, `${label}: needed ${linter.getFixPassCount()} fix passes`);
	assert.equal(fixOneByOne(source, config, 'first'), output, `${label}: fixing from the top writes another text`);
	assert.equal(fixOneByOne(source, config, 'last'), output, `${label}: fixing from the bottom writes another text`);
	assert.equal(fix(output, rules), output, `${label}: a second fix changes the text`);
	assert.deepEqual(new Linter().verify(output, config, { filename: 'file.ts' }), [], `${label}: the fixed text is reported`);

	return output;
}

/** Settles a source for every state of the toggled rules, the rules in `alwaysOn` being on in each. */
function settleEveryState(source: string, toggled: readonly string[], alwaysOn: Entries = {}): Map<string, string> {
	const outputs = new Map<string, string>();

	for (let mask = 0; mask < 2 ** toggled.length; mask += 1) {
		const on = toggled.filter((_, index) => (mask >> index) % 2 === 1);
		const label = on.length === 0 ? 'no toggled rule' : on.join(', ');

		outputs.set(label, settle(source, { ...alwaysOn, ...Object.fromEntries(on.map((name) => [name, 'error'] as const)) }, label));
	}

	return outputs;
}

describe('the region markers and the commented sibling rule', () => {
	const code = lines('a();', '// #region X', 'b();', '// #endregion X', 'c();');

	it('judge the gaps of a marker as the sibling rule did while the region rule is off', () => {
		assert.equal(fix(code, { 'separate-commented-siblings': 'error' }), lines('a();', '', '// #region X', 'b();', '', '// #endregion X', 'c();'));
		assert.equal(fix(code, { 'separate-commented-siblings': 'error', 'name-closing-region-marker': 'error' }).includes('endregion X'), true);
	});

	it('give the gaps of a marker to the region rule while it is on, so only that rule reports them', () => {
		const rules = { 'separate-region-markers': 'error', 'separate-commented-siblings': 'error' } as const;

		assert.deepEqual(reporters(code, rules), Array<string>(4).fill('stanza/separate-region-markers'));
		assert.equal(fix(code, rules), lines('a();', '', '// #region X', '', 'b();', '', '// #endregion X', '', 'c();'));
	});

	it('leave the inside of a tight region as written, though the sibling rule would write a blank line above its closing marker', () => {
		const rules: Entries = { 'separate-region-markers': ['error', { regionPadding: 'tight' }], 'separate-commented-siblings': 'error' };
		assert.equal(fix(code, rules), lines('a();', '', '// #region X', 'b();', '// #endregion X', '', 'c();'));
	});

	it('still read an unmatched marker as the heading of the unit below it', () => {
		const stray = lines('a();', '// #endregion Stray', 'b();');
		const rules = { 'separate-region-markers': 'error', 'separate-commented-siblings': 'error' } as const;

		assert.deepEqual(reporters(stray, rules), ['stanza/separate-commented-siblings']);
		assert.equal(fix(stray, rules), lines('a();', '', '// #endregion Stray', 'b();'));
	});

	it('read a comment beside a marker as a heading only while the marker is no region marker', () => {
		const noted = lines('a();', '// A note.', '// #region X', 'b();', '// #endregion X', 'c();');
		const rules = { 'separate-region-markers': 'error', 'separate-commented-siblings': 'error' } as const;

		assert.equal(fix(noted, rules), lines('a();', '', '// A note.', '// #region X', '', 'b();', '', '// #endregion X', '', 'c();'));
		assert.equal(settle(noted, rules), fix(noted, rules));
	});
});

describe('the region markers and the rule that removes empty regions', () => {
	const code = lines('a();', '// #region Nothing', '// #endregion Nothing', 'b();');

	it('leave the markers of an empty region to the rule that takes the region away', () => {
		const rules = { 'separate-region-markers': 'error', 'remove-empty-regions': 'error' } as const;

		assert.deepEqual(reporters(code, rules), ['stanza/remove-empty-regions']);
		assert.equal(fix(code, rules), lines('a();', 'b();'));
	});

	it('pad an empty region where the other rule is off, and keep its markers together', () => {
		assert.equal(fix(code, { 'separate-region-markers': 'error' }), lines('a();', '', '// #region Nothing', '// #endregion Nothing', '', 'b();'));
	});

	it('write no blank line above the unit below the markers of an empty region, as the sibling rule would', () => {
		const rules = { 'remove-empty-regions': 'error', 'separate-commented-siblings': 'error' } as const;

		assert.equal(fix(code, rules), lines('a();', 'b();'));
		assert.equal(settle(code, rules), lines('a();', 'b();'));
	});

	it('pad the region beside an empty one once that one is gone', () => {
		const next = lines('a();', '// #region Kept', 'b();', '// #endregion Kept', '// #region Nothing', '// #endregion Nothing', 'c();');
		const rules = { 'separate-region-markers': 'error', 'remove-empty-regions': 'error' } as const;

		assert.equal(settle(next, rules), lines('a();', '', '// #region Kept', '', 'b();', '', '// #endregion Kept', '', 'c();'));
	});
});

describe('the region markers and the rules that read the gaps around them', () => {
	const source = lines(
		'function f(a, b) {',
		'  const first = 1;',
		'  // #region Setup',
		'  const second = 2;',
		'  const third = 3;',
		'  // #endregion',
		'  run({',
		'    a,',
		'    b,',
		'  });',
		'  // The note.',
		'  // #region Empty',
		'  // #endregion Empty',
		'  go(a);',
		'  // #region Result',
		'  const total = first + second;',
		'  // #endregion',
		'  return total;',
		'}',
	);

	const toggled = [
		'separate-region-markers',
		'remove-empty-regions',
		'name-closing-region-marker',
		'separate-commented-siblings',
		'separate-multi-line-constructs',
		'separate-jump-statements',
		'gather-loose-statements',
	];

	it('settle on one text in every order of the fixes, for every subset of the rules', () => {
		const outputs = settleEveryState(source, toggled);
		assert.equal(outputs.size, 2 ** toggled.length);
	});

	it('settle on one text for every subset of the rules over a tight region', () => {
		const rules: Entries = {};

		for (let mask = 0; mask < 2 ** 4; mask += 1) {
			const on = toggled.slice(3).filter((_, index) => (mask >> index) % 2 === 1);

			settle(
				source,

				{
					...rules,
					...Object.fromEntries(on.map((name) => [name, 'error'] as const)),
					'separate-region-markers': ['error', { regionPadding: 'tight' }],
				},

				on.join(', '),
			);
		}
	});

	it('write the text of the whole preset, with each marker apart from the code, the note kept and the empty region gone', () => {
		const expected = lines(
			'function f(a, b) {',
			'  const first = 1;',
			'',
			'  // #region Setup',
			'',
			'  const second = 2;',
			'  const third = 3;',
			'',
			'  // #endregion Setup',
			'',
			'  run({',
			'    a,',
			'    b,',
			'  });',
			'',
			'  // The note.',
			'  go(a);',
			'',
			'  // #region Result',
			'',
			'  const total = first + second;',
			'',
			'  // #endregion Result',
			'',
			'  return total;',
			'}',
		);

		assert.equal(fixWithPreset(source, 'stanza'), expected);
		assert.equal(fixWithPreset(source, 'recommended').includes('Empty'), true);
		assert.equal(fixWithPreset(source, 'minimal').includes('Empty'), true);
	});

	it('end the stanza above a jump at the blank line the region rule writes, so the jump needs none of its own in either order', () => {
		const jump = lines('function f() {', '  a();', '  // #region X', '  b();', '  // #endregion X', '  c();', '  return;', '}');
		const rules = { 'separate-region-markers': 'error', 'separate-jump-statements': 'error' } as const;

		assert.equal(
			settle(jump, rules),
			lines('function f() {', '  a();', '', '  // #region X', '', '  b();', '', '  // #endregion X', '', '  c();', '  return;', '}'),
		);
	});

	it('keep the file as written with every marker rule off', () => {
		const rules = readPresetRules('stanza');

		delete rules['separate-region-markers'];
		delete rules['remove-empty-regions'];
		delete rules['name-closing-region-marker'];

		const written = fix(source, rules);

		assert.equal(written.includes('// #region Empty'), true);
		assert.equal(written.includes('// #endregion\n'), true);
		assert.equal(settle(source, rules), written);
	});

	it('write one text, with each line ending kept, when the file ends its lines with CRLF', () => {
		const rules = {
			'separate-region-markers': 'error',
			'remove-empty-regions': 'error',
			'name-closing-region-marker': 'error',
			'separate-jump-statements': 'error',
		} as const;

		assert.equal(settle(crlf(source), rules), crlf(fix(source, rules)));
	});

	it('write one text for each rule applied alone, with the other rules on', () => {
		const rules: Entries = Object.fromEntries(toggled.map((name) => [name, 'error'] as const));
		const output = fix(source, rules);

		for (const name of toggled) {
			assert.equal(fix(fixRule(source, rules, name), rules), output, name);
		}
	});
});

describe('the padding option of the region rule', () => {
	it('refuses a value other than padded or tight', () => {
		assert.throws(
			() => new Linter().verify('a();\n', createConfig({ 'separate-region-markers': ['error', { regionPadding: 'wide' }] }), { filename: 'file.ts' }),
			/allowed values/,
		);
	});

	it('reads padded as the default', () => {
		const code = lines('a();', '// #region X', 'b();', '// #endregion X', 'c();');
		assert.equal(fix(code, { 'separate-region-markers': 'error' }), fix(code, { 'separate-region-markers': ['error', { regionPadding: 'padded' }] }));
	});
});

describe('the region markers beside empty regions and block headers', () => {
	const both = { 'separate-region-markers': 'error', 'remove-empty-regions': 'error' } as const;
	const bothTight: Entries = { 'separate-region-markers': ['error', { regionPadding: 'tight' }], 'remove-empty-regions': 'error' };

	it('pad the neighbors of an empty region as if it were already gone', () => {
		const nested = lines('a();', '// #region A', '// #region E', '// #endregion E', 'b();', '// #endregion A', 'c();');
		assert.equal(settle(nested, both), lines('a();', '', '// #region A', '', 'b();', '', '// #endregion A', '', 'c();'));
	});

	it('pad an empty region that stands directly above another region', () => {
		const stacked = lines('a();', '// #region E', '// #endregion E', '// #region B', 'b();', '// #endregion B');

		assert.equal(settle(stacked, both), lines('a();', '', '// #region B', '', 'b();', '', '// #endregion B'));
		assert.equal(settle(stacked, bothTight), lines('a();', '', '// #region B', 'b();', '// #endregion B'));
	});

	it('leave no blank line right inside a block when the empty region goes', () => {
		const closing = lines('function f() {', '  a();', '', '  // #region E', '  // #endregion', '}');
		const opening = lines('function f() {', '', '  // #region E', '  // #endregion', '  a();', '}');

		assert.equal(settle(closing, { 'remove-empty-regions': 'error' }), lines('function f() {', '  a();', '}'));
		assert.equal(settle(opening, { 'remove-empty-regions': 'error' }), lines('function f() {', '  a();', '}'));
	});

	it('leave no blank line between two units that a keeper joins once the empty region between them goes', () => {
		const pair = lines('a();', '', '// #region E', '// #endregion E', 'b();');

		assert.equal(settle(pair, { 'remove-empty-regions': 'error', 'keep-two-units-together': 'error' }), lines('a();', 'b();'));
		assert.equal(settle(pair, readPresetRules('stanza')), lines('a();', 'b();'));
	});

	it('write the blank line beside an empty region itself while a directive silences its removal', () => {
		const silenced = lines(
			'a();',
			'// eslint-disable-next-line stanza/remove-empty-regions',
			'// #region E',
			'// #endregion E',
			'// #region X',
			'b();',
			'// #endregion X',
			'c();',
		);

		assert.ok(fix(silenced, both).startsWith(lines('a();', '', '// eslint-disable-next-line stanza/remove-empty-regions')));
	});

	it('write the blank line straight above an empty region that a block directive silences', () => {
		const silenced = lines(
			'/* eslint-disable stanza/remove-empty-regions */',
			'a();',
			'// #region E',
			'// #endregion E',
			'// #region X',
			'b();',
			'// #endregion X',
			'c();',
		);

		assert.ok(fix(silenced, both).includes(lines('a();', '', '// #region E', '// #endregion E', '// #region X')));
	});

	it('leave an empty region that a block directive silences to the rules that keep units together', () => {
		const silenced = lines('/* eslint-disable stanza/remove-empty-regions */', 'a();', '', '// #region E', '// #endregion E', '', 'b();');
		assert.equal(fix(silenced, { 'remove-empty-regions': 'error', 'keep-two-units-together': 'error' }), silenced);
	});

	it('read the line below an if without braces and a statement label as a block header', () => {
		const braceless = lines('if (x)', '  // #region X', '  a();', '  // #endregion X', 'b();');
		const labeled = lines('outer:', '// #region X', 'for (;;) {}', '// #endregion X', 'b();');

		assert.equal(
			settle(braceless, { 'separate-region-markers': 'error' }),
			lines('if (x)', '  // #region X', '', '  a();', '', '  // #endregion X', '', 'b();'),
		);

		assert.equal(
			settle(labeled, { 'separate-region-markers': 'error' }),
			lines('outer:', '// #region X', '', 'for (;;) {}', '', '// #endregion X', '', 'b();'),
		);
	});
});

describe('the region rules at the end of a clause body and beside a silenced empty region', () => {
	for (const [head, keyword, tail] of [
		['if (x) {', '} else {', '}'],
		['try {', '} catch {', '}'],
		['try {', '} finally {', '}'],
	] as const) {
		it(`pad a marker that ends the body before ${keyword.slice(2, -2)} and write no blank line below it`, () => {
			const code = lines(head, '  a();', '  // #region A', '  b();', '  // #endregion A', keyword, '  c();', tail);
			const padded = lines(head, '  a();', '', '  // #region A', '', '  b();', '', '  // #endregion A', keyword, '  c();', tail);

			assert.equal(settle(code, { 'separate-region-markers': 'error' }), padded);
			assert.equal(settle(code, { 'separate-region-markers': 'error', 'remove-empty-regions': 'error' }), padded);
		});
	}

	it('count a silenced empty region as a kept one, so its marker leads the gap', () => {
		const code = lines('a();', '// eslint-disable-next-line stanza/remove-empty-regions', '// #region A', '// #endregion A', 'b();');
		const rules = { 'separate-commented-siblings': 'error', 'remove-empty-regions': 'error' } as const;

		assert.equal(
			fix(code, rules),
			lines('a();', '', '// eslint-disable-next-line stanza/remove-empty-regions', '// #region A', '// #endregion A', 'b();'),
		);
	});

	it('count an empty region that is removed as no comment, so it leads no gap', () => {
		const code = lines('a();', '// #region A', '// #endregion A', 'b();');
		assert.equal(fix(code, { 'separate-commented-siblings': 'error', 'remove-empty-regions': 'error' }), lines('a();', 'b();'));
	});
});

describe('an empty region above a kept comment', () => {
	const silenced = '// eslint-disable-next-line stanza/remove-empty-regions';

	const shapes: [string, string, string][] = [
		['a note', lines('a();', '// #region A', '// #endregion A', '// note', 'b();'), lines('a();', '', '// note', 'b();')],

		[
			'a silenced region',
			lines('a();', '// #region A', '// #endregion A', silenced, '// #region B', '// #endregion B', 'b();'),
			lines('a();', '', silenced, '// #region B', '// #endregion B', 'b();'),
		],

		['a note after a blank line', lines('a();', '// #region A', '// #endregion A', '', '// note', 'b();'), lines('a();', '', '// note', 'b();')],

		[
			'two regions',
			lines('a();', '// #region A', '// #endregion A', '// #region B', '// #endregion B', '// note', 'b();'),
			lines('a();', '', '// note', 'b();'),
		],
	];

	shapes.push(
		[
			'two notes with a blank line between them',
			lines('a();', '// #region A', '// #endregion A', '// n1', '', '// n2', 'b();'),
			lines('a();', '// n1', '', '// n2', 'b();'),
		],

		[
			'two regions with a blank line between them',
			lines('a();', '// #region A', '// #endregion A', '', '// #region B', '// #endregion B', '// note', 'b();'),
			lines('a();', '', '// note', 'b();'),
		],

		[
			'a unit that has a trailing comment',
			lines('a(); // t', '// #region A', '// #endregion A', '// note', 'b();'),
			lines('a(); // t', '', '// note', 'b();'),
		],
	);

	for (const [name, code, expected] of shapes) {
		it(`settles in one pass beside ${name}`, () => {
			const rules = { 'separate-commented-siblings': 'error', 'remove-empty-regions': 'error' } as const;

			assert.equal(settled(code, rules), expected);

			// A region that stays is padded below its closing marker once separate-region-markers is on.
			const padded = name === 'a silenced region' ? expected.replace('// #endregion B\nb();', '// #endregion B\n\nb();') : expected;

			assert.equal(settled(code, { ...rules, 'separate-region-markers': 'error' }), padded);
			assert.equal(settled(code, readPresetRules('stanza')), padded);
		});
	}
});

describe('an empty region above a kept comment while a directive silences the rule that writes the blank line', () => {
	const directive = '/* eslint-disable stanza/separate-commented-siblings */';
	const nextLine = '// eslint-disable-next-line stanza/separate-commented-siblings';

	// The Stanza preset also reads a disable for the whole file above the first statement as the file header, and writes the blank line below it.
	const shapes: [string, string, string, string][] = [
		[
			'a block comment',
			lines(directive, 'a();', '// #region A', '// #endregion A', '// note', 'b();'),
			lines(directive, 'a();', '// note', 'b();'),
			lines(directive, '', 'a();', '// note', 'b();'),
		],

		[
			'a next-line comment',
			lines('a();', '// #region A', '// #endregion A', '// note', nextLine, 'b();'),
			lines('a();', '// note', nextLine, 'b();'),
			lines('a();', '// note', nextLine, 'b();'),
		],
	];

	for (const [name, code, expected, stanza] of shapes) {
		it(`removes the region and writes no blank line under ${name}`, () => {
			const rules = { 'separate-commented-siblings': 'error', 'remove-empty-regions': 'error' } as const;

			assert.equal(settled(code, rules), expected);
			assert.equal(settled(code, readPresetRules('stanza')), stanza);
		});
	}
});

describe('an empty region above a kept comment while a directive elsewhere leaves the report at the unit below standing', () => {
	const own = 'stanza/separate-commented-siblings';

	// The Stanza preset also separates a disable and enable pair, which makes a suppression block.
	const shapes: [string, string, string, string?][] = [
		[
			'a disable-line comment that stands in the gap',
			lines('a();', '// #region A', '// #endregion A', `/* eslint-disable-line ${own} */`, '// note', 'b();'),
			lines('a();', '', `/* eslint-disable-line ${own} */`, '// note', 'b();'),
		],

		[
			'a disable and enable pair that stands in the gap',
			lines('a();', '// #region A', '// #endregion A', `/* eslint-disable ${own} */`, '// note', `/* eslint-enable ${own} */`, 'b();'),
			lines('a();', '', `/* eslint-disable ${own} */`, '// note', `/* eslint-enable ${own} */`, 'b();'),
			lines('a();', '', `/* eslint-disable ${own} */`, '// note', `/* eslint-enable ${own} */`, '', 'b();'),
		],

		[
			'a disable-line comment on the unit above',
			lines(`a(); // eslint-disable-line ${own}`, '// #region A', '// #endregion A', '// note', 'b();'),
			lines(`a(); // eslint-disable-line ${own}`, '', '// note', 'b();'),
		],
	];

	for (const [name, code, expected, stanza = expected] of shapes) {
		it(`removes the region and writes the blank line under ${name}`, () => {
			const rules = { 'separate-commented-siblings': 'error', 'remove-empty-regions': 'error' } as const;

			assert.equal(settled(code, rules), expected);
			assert.equal(settled(code, readPresetRules('stanza')), stanza);
		});
	}
});

describe('an empty region between a JSDoc block and its declaration', () => {
	const jsdoc = { 'keep-jsdoc-block-with-declaration': 'error', 'remove-empty-regions': 'error' } as const;
	const documented = { ...jsdoc, 'separate-documented-siblings': 'error' } as const;

	const shapes: [label: string, code: string, joined: string][] = [
		[
			'a blank line above the region',
			lines('const a = 1;', '/** Doc. */', '', '// #region Empty', '// #endregion', 'const b = 2;'),
			lines('const a = 1;', '/** Doc. */', 'const b = 2;'),
		],

		[
			'a blank line below the region',
			lines('const a = 1;', '/** Doc. */', '// #region Empty', '// #endregion', '', 'const b = 2;'),
			lines('const a = 1;', '/** Doc. */', 'const b = 2;'),
		],

		[
			'blank lines on both sides',
			lines('function f() {}', '/** Doc. */', '', '// #region Empty', '// #endregion', '', 'const b = 2;'),
			lines('function f() {}', '/** Doc. */', 'const b = 2;'),
		],
	];

	for (const [label, code, joined] of shapes) {
		it(`takes the region and the blank lines away in one pass with ${label}`, () => {
			assert.equal(settle(code, jsdoc, label), joined);
		});

		it(`writes the blank line above the block in the same pass with ${label}`, () => {
			const [first, ...rest] = joined.split('\n');
			assert.equal(settle(code, documented, label), [first, '', ...rest].join('\n'));
		});

		it(`settles at Recommended and Stanza with ${label}`, () => {
			for (const level of ['recommended', 'stanza'] as const) {
				settle(code, readPresetRules(level), `${label} at ${level}`);
			}
		});
	}
});

describe('a file header that runs into a paired region marker', () => {
	const header = { 'separate-file-header': 'error', 'separate-region-markers': 'error' } as const;
	const every = { ...header, 'name-closing-region-marker': 'error', 'remove-empty-regions': 'error' } as const;
	const tight: Entries = { ...header, 'separate-region-markers': ['error', { regionPadding: 'tight' }] };

	const shapes: [label: string, code: string][] = [
		[
			'a comment between the opener and the import',
			lines('// Copyright', '// #region Imports', '// Header 2', "import os from 'os';", '// #endregion', '', 'const x = 1;'),
		],

		[
			'no comment between the opener and the import',
			lines('// Copyright', '// #region Imports', "import os from 'os';", '// #endregion', '', 'const x = 1;'),
		],

		[
			'a blank line below the opener',
			lines('// Copyright', '// #region Imports', '', '// Header 2', "import os from 'os';", '// #endregion', '', 'const x = 1;'),
		],

		[
			'a blank line between the header and the opener',
			lines('// Copyright', '', '// #region Imports', "import os from 'os';", '// #endregion', '', 'const x = 1;'),
		],

		[
			'a shebang above',
			lines('#!/usr/bin/env node', '// Copyright', '// #region Imports', "import os from 'os';", '// #endregion', '', 'const x = 1;'),
		],

		[
			'a two-line header',
			lines('// Copyright', '// Licensed under MIT.', '// #region Imports', "import os from 'os';", '// #endregion', '', 'const x = 1;'),
		],

		['an unpaired opener', lines('// Copyright', '// #region Imports', "import os from 'os';", '', 'const x = 1;')],
	];

	for (const [label, code] of shapes) {
		it(`settles on one text in every order with ${label}`, () => {
			settle(code, header, `${label}, padded`);
			settle(code, tight, `${label}, tight`);
			settle(code, every, `${label}, every region rule`);
		});
	}

	it('leaves the gap below the header as written and pads the marker, as ZA0022 and ZA3022 do', () => {
		const code = lines('// Copyright', '// #region Imports', '// Header 2', "import os from 'os';", '// #endregion', '', 'const x = 1;');

		assert.equal(
			settle(code, header),
			lines('// Copyright', '// #region Imports', '', '// Header 2', "import os from 'os';", '', '// #endregion', '', 'const x = 1;'),
		);
	});
});
