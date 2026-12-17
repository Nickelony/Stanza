import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import { Linter } from 'eslint';

import { createConfig, fix, fixOneByOne, fixWithPreset, lines, readPresetRules, type Entries, type Level } from '../helpers.ts';

const disable = '/* eslint-disable no-console */';
const enable = '/* eslint-enable no-console */';
const paddings = [{}, { stanza: { suppressionBlockPadding: 'padded' } }];

/** Fixes a source and checks that one pass settles it, that every order of the fixes writes one text, and that a second fix leaves it as written. */
function settle(source: string, rules: Entries, settings: Record<string, unknown>, label: string): string {
	const config = createConfig(rules, settings);
	const linter = new Linter();
	const options = { filename: 'file.ts', stats: true };
	const output = linter.verifyAndFix(source, config, options).output;

	assert.ok(linter.getFixPassCount() <= 1, `${label}: needed ${linter.getFixPassCount()} fix passes`);
	assert.equal(fixOneByOne(source, config, 'first'), output, `${label}: fixing from the top writes another text`);
	assert.equal(fixOneByOne(source, config, 'last'), output, `${label}: fixing from the bottom writes another text`);
	assert.equal(fix(output, rules, settings), output, `${label}: a second fix changes the text`);
	assert.deepEqual(new Linter().verify(output, config, { filename: 'file.ts' }), [], `${label}: the fixed text is reported`);

	return output;
}

// Each text puts a block beside what the rules around it judge: region markers, the file header, a commented sibling,
// an empty region, the braces of a body and a directive of the prologue.
const texts = [
	lines('a();', '// #region R', disable, 'b();', enable, '// #endregion R', 'c();'),
	lines('a();', disable, '// #region R', 'b();', '// #endregion R', enable, 'c();'),
	lines('// Copyright', disable, "import a from 'a';", enable, "import b from 'b';"),
	lines(disable, 'const x = 1;', enable),
	lines('a();', '// note', disable, 'b();', enable, '// note', 'c();'),
	lines('a();', disable, '', '// note', 'b();', enable, '', '// note', 'c();'),
	lines('a();', '// #region E', '// #endregion E', disable, 'b();', enable, '// #region F', '// #endregion F', 'c();'),
	lines('a();', '', disable, '', '// #region E', '// #endregion E', '', 'b();', '', enable, '', 'c();'),
	lines('function f() {', '  a();', `  ${disable}`, '  b();', '', `  ${enable}`, '  return 1;', '}'),
	lines("'use strict';", disable, 'a();', enable, 'b();'),
	lines('// Copyright', disable, '// About imports', "import a from 'a';", enable, "import b from 'b';"),
	lines('a();', '/* eslint-disable */', '', 'b();', '/* eslint-enable */', 'c();'),
];

// The rules that write or remove a blank line near a suppression comment, besides the two suppression rules.
const neighbors = [
	'separate-region-markers',
	'remove-empty-regions',
	'separate-commented-siblings',
	'separate-file-header',
	'separate-directives',
	'separate-import-section',
	'separate-multi-line-constructs',
	'keep-two-units-together',
	'keep-statement-runs-together',
	'gather-loose-statements',
];

const own = ['separate-suppression-blocks', 'remove-suppression-block-padding'];

/** Lists the rule sets a block meets: each suppression rule and both with every neighbor in turn, both alone, and both with every neighbor. */
const subsets: string[][] = [
	...own.flatMap((rule) => neighbors.map((neighbor) => [rule, neighbor])),
	...neighbors.map((neighbor) => [...own, neighbor]),
	own,
	[...own, ...neighbors],
];

function withMarkers(level: Level): Entries {
	return {
		...readPresetRules(level, false),
		'separate-multi-line-constructs': 'error',
		'separate-region-markers': 'error',
		'separate-suppression-blocks': 'error',
		'remove-suppression-block-padding': 'error',
		'remove-empty-regions': 'error',
	};
}

describe('the suppression rules and the rules around a block', () => {
	for (const [index, text] of texts.entries()) {
		it(`settle text ${index} in one pass and in every order, for each rule set and padding`, () => {
			for (const subset of subsets) {
				for (const settings of paddings) {
					const label = `${subset.join(', ')} ${JSON.stringify(settings)}`;
					settle(text, Object.fromEntries(subset.map((name) => [name, 'error'] as const)), settings, label);
				}
			}
		});
	}
});

// A keeper reads a run through an ESLint directive, but a paired suppression comment ends the run, as a region marker does.
const keeperTexts: [string, string[]][] = [
	[lines('const a = 1;', disable, 'const c = 3;', enable, 'const d = 4;'), ['keep-statement-runs-together', 'separate-declaration-runs']],

	[
		lines('class C {', '  a = 1;', `  ${disable}`, '  b = 2;', `  ${enable}`, '  c = 3;', '}'),
		['keep-member-runs-together', 'separate-member-groups'],
	],

	[
		lines('class C {', '  static a = 1;', `  ${disable}`, '  static b = 2;', `  ${enable}`, '  static c = 3;', '}'),
		['keep-member-runs-together', 'separate-modifier-groups'],
	],
];

describe('the suppression rules and a keeper of runs', () => {
	for (const [index, [text, keepers]] of keeperTexts.entries()) {
		it(`settle keeper text ${index} in one pass and in every order, for each suppression rule and padding`, () => {
			for (const subset of [...own.map((rule) => [rule]), own]) {
				for (const settings of paddings) {
					const rules = [...subset, ...keepers];

					settle(
						text,
						Object.fromEntries(rules.map((name) => [name, 'error'] as const)),
						settings,
						`${rules.join(', ')} ${JSON.stringify(settings)}`,
					);
				}
			}
		});
	}
});

describe('the suppression rules beside the other rules', () => {
	const both = { 'separate-suppression-blocks': 'error', 'remove-suppression-block-padding': 'error' } as const;

	it('write no blank line between a suppression comment and a region marker', () => {
		const rules = { ...both, 'separate-region-markers': 'error' } as const;

		assert.equal(fix(texts[0]!, rules), lines('a();', '', '// #region R', disable, 'b();', enable, '// #endregion R', '', 'c();'));
		assert.equal(fix(texts[1]!, rules), lines('a();', '', disable, '// #region R', '', 'b();', '', '// #endregion R', enable, '', 'c();'));
	});

	it('leave the opening comment of a block to the block, so the file header ends above it', () => {
		const rules = { ...both, 'separate-file-header': 'error' } as const;
		assert.equal(fix(texts[2]!, rules), lines('// Copyright', '', disable, "import a from 'a';", enable, '', "import b from 'b';"));
	});

	it('end the file header above an opening comment in the middle of its run', () => {
		const rules = { ...both, 'separate-file-header': 'error' } as const;
		const code = lines('// Copyright', disable, '// About imports', "import a from 'a';", enable, "import b from 'b';");

		assert.equal(fix(code, rules), lines('// Copyright', '', disable, '// About imports', "import a from 'a';", enable, '', "import b from 'b';"));
	});

	it('end the file header directly below it above a padded block, whatever a note or a blank line inside the block holds', () => {
		const padded = paddings[1]!;
		const stanza = readPresetRules('stanza', false);

		// The header, then the rest of the file, which the header rule sets apart from it.
		const cases = [
			['// Copyright', [disable, '', "import a from 'a';", '', enable, 'const x = 1;']],
			['// Copyright', [disable, '/* eslint-disable no-alert */', '', "import a from 'a';", '', '/* eslint-enable no-alert */', enable]],
			['// Copyright', [disable, '', "'use strict';", '', enable, 'const x = 1;']],
			['// @ts-check', ['// Note', disable, '', 'const x = 1;', '', enable, 'const y = 1;']],
		] as const;

		for (const [header, rest] of cases) {
			const code = lines(header, ...rest);

			assert.equal(fix(code, { 'separate-file-header': 'error' }, padded), lines(header, '', ...rest), code);

			const fixed = fix(code, stanza, padded);

			assert.ok(fixed.startsWith(`${header}\n\n`), fixed);
			assert.equal(fix(fixed, stanza, padded), fixed, code);
		}
	});

	it('write no blank line below the file header while its rule is off, whatever a block that opens there holds', () => {
		const { 'separate-file-header': _, ...rules } = readPresetRules('stanza', false);

		const cases = [
			lines('// @ts-check', '// Note', disable, 'foo();', enable, 'bar();'),
			lines('// @ts-check', '// Note', disable, '', 'foo();', '', enable, 'bar();'),
		];

		for (const settings of paddings) {
			for (const code of cases) {
				const output = settle(code, rules, settings, `${JSON.stringify(settings)}: ${code}`);
				assert.ok(output.startsWith(lines('// @ts-check', '// Note', disable)), output);
			}
		}
	});

	it('read a directive for the whole file above any statement as the file header', () => {
		const code = lines('/* eslint-disable no-console */', 'const x = 1;');
		assert.equal(fix(code, { 'separate-file-header': 'error' }), lines('/* eslint-disable no-console */', '', 'const x = 1;'));
	});

	it('take an empty region directly inside a tight block away with no blank line in its place', () => {
		const code = lines(
			'a();',
			'',
			disable,
			'',
			'// #region E',
			'// #endregion E',
			'',
			'b();',
			'',
			'// #region F',
			'// #endregion F',
			'',
			enable,
			'',
			'c();',
		);

		const tightening = { 'remove-suppression-block-padding': 'error', 'remove-empty-regions': 'error' } as const;

		for (const rules of [tightening, { ...tightening, 'separate-suppression-blocks': 'error' } as const]) {
			assert.equal(settle(code, rules, {}, Object.keys(rules).join(', ')), lines('a();', '', disable, 'b();', enable, '', 'c();'));
		}
	});

	it('settle each preset in one pass', () => {
		for (const level of ['minimal', 'recommended', 'stanza'] as const) {
			for (const text of texts) {
				const linter = new Linter();
				const options = { filename: 'file.ts', stats: true };
				const fixed = linter.verifyAndFix(text, createConfig(readPresetRules(level, false)), options).output;

				assert.ok(linter.getFixPassCount() <= 1, `${level}: needed ${linter.getFixPassCount()} fix passes for ${text}`);
				assert.equal(fixWithPreset(fixed, level), fixed, `${level}: ${text}`);
			}
		}
	});

	it('read a suppression comment that pairs with none as a plain comment, which moves with a region marker', () => {
		const cases = [
			[
				lines('a();', disable, '// #region R', 'b();', '// #endregion R', 'c();'),
				lines('a();', '', disable, '// #region R', '', 'b();', '', '// #endregion R', '', 'c();'),
			],

			[
				lines('a();', '// #region R', 'b();', '// #endregion R', enable, 'c();'),
				lines('a();', '', '// #region R', '', 'b();', '', '// #endregion R', '', enable, 'c();'),
			],

			[
				lines('a();', '// #region R', disable, 'b();', '/* eslint-enable no-alert */', '// #endregion R', 'c();'),
				lines('a();', '', '// #region R', '', disable, 'b();', '', '/* eslint-enable no-alert */', '// #endregion R', '', 'c();'),
			],
		] as const;

		for (const [code, expected] of cases) {
			assert.equal(fix(code, { 'separate-region-markers': 'error' }), expected);
			assert.equal(fixWithPreset(code, 'minimal'), code);
		}
	});

	it('read a region marker that pairs with none as a plain comment, which moves with a suppression comment', () => {
		const cases = [
			[lines('a();', '// #region R', disable, 'b();', enable, 'c();'), lines('a();', '', '// #region R', disable, 'b();', enable, '', 'c();')],
			[lines('a();', disable, 'b();', enable, '// #endregion R', 'c();'), lines('a();', '', disable, 'b();', enable, '', '// #endregion R', 'c();')],
		] as const;

		const stanza = readPresetRules('stanza', false);

		for (const [code, expected] of cases) {
			assert.equal(fix(code, stanza), expected);
			assert.equal(fix(fix(code, { 'separate-suppression-blocks': 'error' }), stanza), expected);
		}
	});

	it('treat a region marker alike inside both ends of a padded block while the region rule is off', () => {
		const { 'separate-region-markers': _, ...rules } = readPresetRules('stanza', false);

		const padded = paddings[1]!;

		const tight = lines('a();', disable, '// #region R', 'b();', '// #endregion R', enable, 'c();');

		assert.equal(fix(tight, rules, padded), lines('a();', '', disable, '// #region R', 'b();', '// #endregion R', enable, '', 'c();'));

		const spaced = lines('a();', '', disable, '', '// #region R', 'b();', '// #endregion R', '', enable, '', 'c();');
		assert.equal(fix(spaced, rules, padded), spaced);
	});

	it('write the blank line below a closing comment above the region that opens below it while the region rule is off', () => {
		const code = lines("import a from 'a';", disable, "import b from 'b';", enable, '// #region S', 'const x = 1;', '// #endregion', 'const y = 2;');

		for (const level of ['recommended', 'stanza'] as const) {
			const { 'separate-region-markers': _, ...rules } = withMarkers(level);

			for (const settings of paddings) {
				const output = settle(code, rules, settings, `${level} ${JSON.stringify(settings)}`);
				assert.ok(output.includes(lines(enable, '', '// #region S', 'const x = 1;')), output);
			}
		}
	});

	it('write the blank line below a closing comment above the region that opens below it while the region rule is on, as Python does', () => {
		const code = lines("import a from 'a';", disable, "import b from 'b';", enable, '// #region S', 'const x = 1;', '// #endregion', 'const y = 2;');

		for (const level of ['recommended', 'stanza'] as const) {
			for (const settings of paddings) {
				const output = settle(code, withMarkers(level), settings, `${level} ${JSON.stringify(settings)}`);
				assert.ok(output.includes(lines(enable, '', '// #region S', '', 'const x = 1;')), output);
			}
		}
	});

	it('keep a closing region marker with the closing comment above it, whether or not the region rule is on', () => {
		const code = lines('// #region R', disable, 'v1();', enable, '// #endregion R', '// #region R', 'v2();', 'v3();');

		for (const withRegions of [true, false]) {
			const { 'separate-region-markers': _, ...rest } = readPresetRules('stanza', false);
			const rules = withRegions ? readPresetRules('stanza', false) : rest;

			assert.ok(fix(code, rules).includes(lines(enable, '// #endregion R', '', '// #region R')), `${withRegions}`);
		}
	});

	it('leave the gap beside a region marker to the region rule, so turning that rule on later moves no line', () => {
		for (const settings of paddings) {
			for (const code of [texts[0]!, texts[1]!]) {
				const alone = fix(code, { 'separate-suppression-blocks': 'error' }, settings);

				for (const level of ['recommended', 'stanza'] as const) {
					const rules = withMarkers(level);
					assert.equal(fix(alone, rules, settings), fix(code, rules, settings), `${level} ${JSON.stringify(settings)}: ${code}`);
				}
			}
		}
	});

	// As ZA0401, ZA0403 and ZA0404 leave a gap between two directives, no rule writes or removes a blank line there.
	it('leave a gap between a region marker and a suppression comment as written', () => {
		const rules: Entries = { ...both, 'separate-region-markers': ['error', { regionPadding: 'tight' }] };

		for (const gap of [[], ['']]) {
			const code = lines('a();', '', '// #region R', ...gap, disable, 'b();', enable, ...gap, '// #endregion R', '', 'c();');
			assert.equal(fix(code, rules), code);

			for (const level of ['minimal', 'recommended', 'stanza'] as const) {
				const fixed = fixWithPreset(code, level);
				assert.equal(fixed, code, `${level}: ${JSON.stringify(gap)}`);
			}
		}
	});
});

// Each text, the level or the rules, the padding of a block, whether the region rule is on, and the text one pass writes.
// The texts of a pair that differ only in a blank line a rule writes or removes settle on one text.
describe('the gaps beside the markers of a block, read as the marker rules leave them', () => {
	const marked = ['separate-commented-siblings', 'separate-region-markers', 'separate-suppression-blocks', 'remove-suppression-block-padding'];

	const texts: [string, Level | 'marked', 'padded' | 'tight', boolean, string, string][] = [
		[
			'a closing comment above a padded opening comment, tight',
			'recommended',
			'tight',
			true,
			"import a from 'a';\n/* eslint-disable no-console */\nimport b from 'b';\n/* eslint-enable no-console */\n/* eslint-disable no-alert */\n\nv1();\n/* eslint-enable no-alert */\n",
			"import a from 'a';\n\n/* eslint-disable no-console */\nimport b from 'b';\n/* eslint-enable no-console */\n\n/* eslint-disable no-alert */\nv1();\n/* eslint-enable no-alert */\n",
		],

		[
			'an empty region below a closing comment, tight',
			'recommended',
			'tight',
			true,
			"import a from 'a';\n/* eslint-disable no-console */\nimport b from 'b';\n/* eslint-enable no-console */\n// #region Q\n// #endregion Q\n// #region S\nc();\n// #endregion S\n",
			"import a from 'a';\n\n/* eslint-disable no-console */\nimport b from 'b';\n/* eslint-enable no-console */\n\n// #region S\n\nc();\n\n// #endregion S\n",
		],

		[
			'an empty region above the file header',
			'recommended',
			'tight',
			true,
			'// #region Q\n// #endregion Q\n/* eslint-enable no-console */\nv1();\n',
			'/* eslint-enable no-console */\n\nv1();\n',
		],

		[
			'a closing comment above an opening comment, padded',
			'recommended',
			'padded',
			true,
			"import a from 'a';\n/* eslint-disable no-console */\nimport b from 'b';\n/* eslint-enable no-console */\n/* eslint-disable no-alert */\nv1();\n/* eslint-enable no-alert */\n",
			"import a from 'a';\n\n/* eslint-disable no-console */\n\nimport b from 'b';\n\n/* eslint-enable no-console */\n\n/* eslint-disable no-alert */\n\nv1();\n\n/* eslint-enable no-alert */\n",
		],

		[
			'a padded block below the file header',
			'recommended',
			'padded',
			true,
			'/* eslint-disable no-debugger */\n\n/* eslint-disable no-console */\n/* eslint-enable no-console */\n/* eslint-disable no-alert */\n\nv1();\n\n/* eslint-enable no-alert */\n',
			'/* eslint-disable no-debugger */\n\n/* eslint-disable no-console */\n/* eslint-enable no-console */\n/* eslint-disable no-alert */\n\nv1();\n\n/* eslint-enable no-alert */\n',
		],

		[
			'a tight block below the file header, padded',
			'recommended',
			'padded',
			true,
			'/* eslint-disable no-debugger */\n\n/* eslint-disable no-console */\n/* eslint-enable no-console */\n/* eslint-disable no-alert */\nv1();\n/* eslint-enable no-alert */\n',
			'/* eslint-disable no-debugger */\n\n/* eslint-disable no-console */\n/* eslint-enable no-console */\n/* eslint-disable no-alert */\n\nv1();\n\n/* eslint-enable no-alert */\n',
		],

		[
			'an empty region below a closing comment, padded',
			'recommended',
			'padded',
			true,
			"import a from 'a';\n/* eslint-disable no-console */\nimport b from 'b';\n/* eslint-enable no-console */\n// #region Q\n// #endregion Q\n// #region S\nc();\n// #endregion S\n",
			"import a from 'a';\n\n/* eslint-disable no-console */\n\nimport b from 'b';\n\n/* eslint-enable no-console */\n\n// #region S\n\nc();\n\n// #endregion S\n",
		],

		[
			'an empty region below an unpaired closing marker',
			'recommended',
			'padded',
			true,
			'v6();\n// #endregion R\n// #region R\n// #endregion R\n/* eslint-disable no-console */\n/* eslint-enable no-console */\n',
			'v6();\n\n// #endregion R\n/* eslint-disable no-console */\n/* eslint-enable no-console */\n',
		],

		[
			'the keepers of a run inside a padded block, tight',
			'stanza',
			'tight',
			true,
			'/* eslint-disable no-alert */\n\nv2();\n\n/* eslint-enable no-alert */\n/* eslint-disable no-console */\n\nv3();\n\nv4();\n\nv5();\n\nv6();\n\n/* eslint-enable no-console */\n',
			'/* eslint-disable no-alert */\nv2();\n/* eslint-enable no-alert */\n/* eslint-disable no-console */\nv3();\n\nv4();\n\nv5();\n\nv6();\n/* eslint-enable no-console */\n',
		],

		[
			'an unpaired closing marker above a region',
			'stanza',
			'tight',
			true,
			'v1();\n// #endregion Q\n// #region R\nv3();\n// #endregion R\n',
			'v1();\n\n// #endregion Q\n// #region R\n\nv3();\n\n// #endregion R\n',
		],

		[
			'an unpaired closing marker above a padded region',
			'stanza',
			'tight',
			true,
			'v1();\n// #endregion Q\n// #region R\n\nv3();\n\n// #endregion R\n',
			'v1();\n\n// #endregion Q\n// #region R\n\nv3();\n\n// #endregion R\n',
		],

		[
			'an empty region between a closing comment and a commented block',
			'stanza',
			'tight',
			true,
			'/* eslint-disable no-console */\nv2();\n/* eslint-enable no-console */\n// #region R\n// #endregion R\n/* eslint-disable no-alert */\n// note\nv5();\n/* eslint-enable no-alert */\n',
			'/* eslint-disable no-console */\nv2();\n/* eslint-enable no-console */\n\n/* eslint-disable no-alert */\n// note\nv5();\n/* eslint-enable no-alert */\n',
		],

		[
			'a region marker that opens a body inside a block',
			'stanza',
			'tight',
			true,
			'function g() {\n  // #region R\n  /* eslint-disable no-console */\n  // #region Q\n  v1();\n  // #endregion Q\n  /* eslint-enable no-console */\n  // #endregion R\n}\n',
			'function g() {\n  // #region R\n  /* eslint-disable no-console */\n  // #region Q\n\n  v1();\n\n  // #endregion Q\n  /* eslint-enable no-console */\n  // #endregion R\n}\n',
		],

		[
			'a comment above an opening comment inside a region',
			'marked',
			'tight',
			true,
			'/* eslint-disable no-alert */\na();\n/* eslint-enable no-alert */\n// #region R\n// note\n/* eslint-disable no-console */\nb();\n/* eslint-enable no-console */\n// #endregion R\n',
			'/* eslint-disable no-alert */\na();\n/* eslint-enable no-alert */\n\n// #region R\n\n// note\n/* eslint-disable no-console */\nb();\n/* eslint-enable no-console */\n// #endregion R\n',
		],

		[
			'a comment above a padded opening comment inside a region',
			'marked',
			'tight',
			true,
			'/* eslint-disable no-alert */\na();\n/* eslint-enable no-alert */\n// #region R\n// note\n/* eslint-disable no-console */\n\nb();\n/* eslint-enable no-console */\n// #endregion R\n',
			'/* eslint-disable no-alert */\na();\n/* eslint-enable no-alert */\n\n// #region R\n\n// note\n/* eslint-disable no-console */\nb();\n/* eslint-enable no-console */\n// #endregion R\n',
		],

		[
			'a comment above an opening comment with a blank line below the region marker only',
			'marked',
			'tight',
			true,
			'/* eslint-disable no-alert */\na();\n/* eslint-enable no-alert */\n// #region R\n\n// note\n/* eslint-disable no-console */\nb();\n/* eslint-enable no-console */\n// #endregion R\n',
			'/* eslint-disable no-alert */\na();\n/* eslint-enable no-alert */\n\n// #region R\n\n// note\n/* eslint-disable no-console */\nb();\n/* eslint-enable no-console */\n// #endregion R\n',
		],

		[
			'a comment above a padded opening comment, the region rule off',
			'marked',
			'tight',
			false,
			'/* eslint-disable no-alert */\na();\n/* eslint-enable no-alert */\n// #region R\n// note\n/* eslint-disable no-console */\n\nb();\n/* eslint-enable no-console */\n// #endregion R\n',
			'/* eslint-disable no-alert */\na();\n/* eslint-enable no-alert */\n\n// #region R\n// note\n/* eslint-disable no-console */\nb();\n/* eslint-enable no-console */\n// #endregion R\n',
		],

		[
			'an empty region below a closing comment, the region rule off',
			'recommended',
			'tight',
			false,
			'a();\n/* eslint-disable no-console */\nb();\n/* eslint-enable no-console */\n// #region Q\n// #endregion Q\n// #region S\nc();\n// #endregion S\nd();\n',
			'a();\n\n/* eslint-disable no-console */\nb();\n/* eslint-enable no-console */\n// #region S\nc();\n// #endregion S\nd();\n',
		],

		[
			'an empty region above a closing comment, the region rule off',
			'recommended',
			'padded',
			false,
			'/* eslint-disable no-console */\nv1();\n// #region Q\n// #endregion Q\n/* eslint-enable no-console */\n',
			'/* eslint-disable no-console */\n\nv1();\n\n/* eslint-enable no-console */\n',
		],

		[
			'an empty region above an unpadded opening comment, the region rule off',
			'stanza',
			'tight',
			false,
			'/* eslint-disable no-alert */\nv1();\n\n/* eslint-enable no-alert */\n// #region Q\n\n// #endregion Q\n/* eslint-disable no-console */\n\nv2();\n/* eslint-enable no-console */\n// #endregion Q\nv3();\n',
			'/* eslint-disable no-alert */\nv1();\n/* eslint-enable no-alert */\n/* eslint-disable no-console */\nv2();\n/* eslint-enable no-console */\n\n// #endregion Q\nv3();\n',
		],

		[
			'a closing comment directly above a padded opening comment and its notes',
			'stanza',
			'padded',
			true,
			'function g() {\n  v1();\n  /* eslint-disable no-console */\n  /* eslint-enable no-console */\n  /* eslint-disable no-console */\n  // note\n\n  // note\n  v30();\n  /* eslint-enable no-console */\n}\n',
			'function g() {\n  v1();\n\n  /* eslint-disable no-console */\n  /* eslint-enable no-console */\n\n  /* eslint-disable no-console */\n\n  // note\n\n  // note\n  v30();\n\n  /* eslint-enable no-console */\n}\n',
		],

		[
			'a closing comment above a region marker, a note and a blank line',
			'recommended',
			'tight',
			true,
			'class C {\n  v0 = 0;\n  /* eslint-disable no-console */\n  v1 = 1;\n  /* eslint-enable no-console */\n  // #region Q\n  // note\n\n  v7 = [\n    1,\n  ];\n  // #endregion Q\n}\n',
			'class C {\n  v0 = 0;\n\n  /* eslint-disable no-console */\n  v1 = 1;\n  /* eslint-enable no-console */\n\n  // #region Q\n\n  // note\n\n  v7 = [\n    1,\n  ];\n\n  // #endregion Q\n}\n',
		],

		[
			'a closing comment above a region marker, a closing comment and a blank line',
			'recommended',
			'tight',
			true,
			'/* eslint-disable */\nv1([\n  1,\n]);\n/* eslint-enable */\n// #region Q\n/* eslint-enable */\n\n// #endregion Q\nv2();\n',
			'/* eslint-disable */\nv1([\n  1,\n]);\n/* eslint-enable */\n\n// #region Q\n\n/* eslint-enable */\n\n// #endregion Q\n\nv2();\n',
		],
	];

	for (const [label, level, padding, marking, text, expected] of texts) {
		it(`write one text in one pass: ${label}`, () => {
			const enabled = level === 'marked' ? Object.fromEntries(marked.map((name) => [name, 'error' as const])) : withMarkers(level);
			const rules = Object.fromEntries(Object.entries(enabled).filter(([name]) => marking || name !== 'separate-region-markers'));

			assert.equal(settle(text, rules, { stanza: { suppressionBlockPadding: padding } }, label), expected);
		});
	}
});

describe('the marker rules and the rules that write a blank line in the same gap', () => {
	const shapes: [string, Level, string][] = [
		[
			'a closing comment above a multi-line construct',
			'stanza',
			'v1();\n/* eslint-disable no-console */\nv2();\n/* eslint-enable no-console */\nv3([\n  1,\n]);\n',
		],

		[
			'a closing comment below an import',
			'stanza',
			"import a from 'a';\n/* eslint-disable no-console */\nimport b from 'b';\n/* eslint-enable no-console */\nv1();\n",
		],

		[
			'a closing region marker below an import',
			'stanza',
			"// #region R\nimport a from 'a';\n// #endregion R\n/* eslint-disable no-alert */\nv1();\n/* eslint-enable no-alert */\n",
		],

		[
			'a commented block below a region',
			'stanza',
			'// #region R\nv2();\n// #endregion R\n/* eslint-disable no-console */\n\n// note\nv3();\n/* eslint-enable no-console */\n',
		],

		[
			'a documented member below a closing region marker',
			'stanza',
			'class C {\n  // #region R\n  v1 = [\n  ];\n  v10 = 10;\n  // #endregion Q\n  /* eslint-disable no-console */\n\n  /** Doc. */\n  w13 = 13;\n  /* eslint-enable no-console */\n}\n',
		],

		[
			'a multi-line construct beside a held closing region marker',
			'stanza',
			'function g() {\n  /* eslint-disable no-console */\n  v2([\n  ]);\n  // #region Q\n  /* eslint-enable no-console */\n  // #endregion Q\n  v6();\n}\n',
		],
	];

	for (const [label, level, text] of shapes) {
		it(`report each blank line they write once: ${label}`, () => {
			for (const padding of ['tight', 'padded']) {
				for (const marking of [true, false]) {
					const rules = Object.fromEntries(
						Object.entries(readPresetRules(level, false)).filter(([name]) => marking || name !== 'separate-region-markers'),
					);

					const config = createConfig(rules, { stanza: { suppressionBlockPadding: padding } });

					const points = new Linter()
						.verify(text, config, { filename: 'file.ts' })
						.flatMap((message) => (message.fix?.range[0] === message.fix?.range[1] ? [message.fix?.range[0]] : []));

					assert.deepEqual(
						points.filter((point, index) => points.indexOf(point) !== index),
						[],
						`${padding}, region rule ${marking ? 'on' : 'off'}`,
					);
				}
			}
		});
	}
});
