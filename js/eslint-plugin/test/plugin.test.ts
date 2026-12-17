import assert from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';

import { Linter } from 'eslint';

import {
	defaultAssertionRoots,
	defaultGuardRoots,
	defaultMaxLooseRunSize,
	defaultTestRoots,
	greatestMaxLooseRunSize,
	leastMaxLooseRunSize,
	readSharedSettings,
} from '../src/analysis/environment.ts';
import { addOrder, keepOrder, removeOrder } from '../src/analysis/ruleNames.ts';
import plugin, { configs, rules } from '../src/index.ts';
import { optInRules } from '../src/presets.ts';

import { createConfig, fix, fixWithPreset, lines, lintWithPreset, readPresetRules, readPrettierRules, readRuleLevel, reporters } from './helpers.ts';

const read = (path: string): string => readFileSync(fileURLToPath(new URL(path, import.meta.url)), 'utf8');

describe('the presets', () => {
	it('enable no rule at none and more rules at each level', () => {
		const counts = [configs.none, configs.minimal, configs.recommended, configs.stanza].map((config) => Object.keys(config.rules ?? {}).length);

		assert.equal(counts[0], 0);

		assert.deepEqual(
			counts,
			[...counts].sort((first, second) => first - second),
		);

		assert.equal(new Set(counts).size, counts.length);
	});

	it('hold every rule of the level before them', () => {
		const levels = [configs.minimal, configs.recommended, configs.stanza].map((config) => Object.keys(config.rules ?? {}));

		for (const [index, names] of levels.entries()) {
			for (const earlier of levels.slice(0, index)) {
				assert.deepEqual(
					earlier.filter((name) => !names.includes(name)),
					[],
				);
			}
		}
	});

	it('enable only rules the plugin has, under the stanza prefix', () => {
		for (const config of Object.values(configs)) {
			for (const name of Object.keys(config.rules ?? {})) {
				assert.match(name, /^stanza\//);
				assert.ok(name.slice('stanza/'.length) in rules, name);
			}

			assert.equal(config.plugins?.['stanza'], plugin);
		}
	});

	it('add only the file header and imports to Minimal at the Recommended level', () => {
		const minimal = Object.keys(readPresetRules('minimal'));
		const recommended = Object.keys(readPresetRules('recommended'));

		assert.deepEqual(minimal, [
			'keep-single-line-declarators-together',
			'keep-stacked-case-labels-together',
			'keep-jsdoc-block-with-declaration',
			'keep-decorator-with-declaration',
			'collapse-extra-blank-lines',
		]);

		assert.deepEqual(recommended, [...minimal, 'separate-file-header', 'separate-import-section']);
	});

	it('enable every rule but an opt-in one at the Stanza level', () => {
		assert.deepEqual(
			Object.keys(configs.stanza.rules ?? {}).sort(),

			Object.keys(rules)
				.filter((name) => !(optInRules as readonly string[]).includes(name))
				.map((name) => `stanza/${name}`)
				.sort(),
		);
	});

	it('hold an opt-in rule in no preset, though the plugin registers it', () => {
		assert.ok(optInRules.length > 0);

		for (const name of optInRules) {
			assert.ok(name in rules, name);

			for (const [level, config] of Object.entries(configs).filter(([key]) => key !== 'prettier')) {
				assert.ok(!(`stanza/${name}` in (config.rules ?? {})), `${name} is in the ${level} preset`);
			}
		}
	});
});

describe('the prettier config', () => {
	it('turns off each separating rule Prettier undoes and turns on its tight half, and changes no other rule', () => {
		assert.deepEqual(configs.prettier.rules, {
			'stanza/separate-multi-line-declarators': 'off',
			'stanza/keep-multi-line-declarators-together': 'error',
		});

		assert.ok('stanza/separate-multi-line-declarators' in (configs.stanza.rules ?? {}));
		assert.ok((optInRules as readonly string[]).includes('keep-multi-line-declarators-together'));
	});

	it('leaves the declarators as Prettier writes them, where the Stanza preset separates a multi-line one', () => {
		const tight = lines('const a = 1,', '  b = {', '    c: 2,', '  };');
		const apart = lines('const a = 1,', '', '  b = {', '    c: 2,', '  };');

		assert.equal(fixWithPreset(tight, 'stanza'), apart);
		assert.equal(fix(apart, readPrettierRules('stanza')), tight);
		assert.equal(fix(tight, readPrettierRules('stanza')), tight);
	});
});

describe('the levels of the rules that remove blank lines', () => {
	const list = lines('const o = {', '  a: 1,', '', '  b: 2,', '};');
	const flat = lines('const o = {', '  a: 1,', '  b: 2,', '};');

	it('removes the blank line between two single-line elements only at the Stanza level', () => {
		for (const level of ['none', 'minimal', 'recommended'] as const) {
			assert.equal(fixWithPreset(list, level), list);
		}

		assert.deepEqual(
			lintWithPreset(list, 'stanza').map((message) => message.ruleId),
			['stanza/keep-single-line-object-members-together'],
		);

		assert.equal(fixWithPreset(list, 'stanza'), flat);
	});

	it('leaves a multi-line element as written below the Stanza level, where separate-multi-line-object-members is not on', () => {
		const tight = lines('const o = {', '  a: 1,', '  b: {', '    c: 1,', '  },', '};');
		const apart = lines('const o = {', '  a: 1,', '', '  b: {', '    c: 1,', '  },', '};');
		const mixed = lines('const o = {', '  a: 1,', '', '  b: 2,', '  c: {', '    d: 1,', '  },', '};');

		assert.equal(fixWithPreset(apart, 'minimal'), apart);
		assert.equal(fixWithPreset(tight, 'minimal'), tight);
		assert.equal(fixWithPreset(tight, 'stanza'), apart);
		assert.equal(fixWithPreset(mixed, 'minimal'), mixed);
		assert.equal(fixWithPreset(mixed, 'stanza'), lines('const o = {', '  a: 1,', '  b: 2,', '', '  c: {', '    d: 1,', '  },', '};'));
	});

	it('keeps both rules that keep a run together out of every preset, and joins a run only where an entry enables them', () => {
		const code = lines('log(1);', '', 'log(2);', '', 'log(3);');

		for (const level of ['none', 'minimal', 'recommended', 'stanza'] as const) {
			assert.ok(!('keep-statement-runs-together' in readPresetRules(level)), level);
			assert.ok(!('keep-member-runs-together' in readPresetRules(level)), level);
		}

		assert.equal(fixWithPreset(code, 'stanza'), code);
		assert.equal(fixWithPreset(code, 'stanza', 'file.ts', true), lines('log(1);', 'log(2);', 'log(3);'));

		assert.deepEqual(
			lintWithPreset(code, 'stanza', 'file.ts', true).map((message) => message.ruleId),
			['stanza/keep-statement-runs-together', 'stanza/keep-statement-runs-together'],
		);

		assert.deepEqual(lintWithPreset(code, 'minimal', 'file.ts', true), []);
	});

	it('puts both rules that gather loose runs in the Stanza preset and in no level below it', () => {
		for (const name of ['gather-loose-statements', 'gather-loose-members']) {
			assert.ok(name in readPresetRules('stanza'), name);

			for (const level of ['none', 'minimal', 'recommended'] as const) {
				assert.ok(!(name in readPresetRules(level)), `${name} at ${level}`);
			}
		}

		const code = lines(
			'class A {',
			'  a = 1;',
			'',
			'  b = 2;',
			'',
			'  c = 3;',
			'',
			'  d = 4;',
			'}',
			'',
			...['a();', '', 'b();', '', 'c();', '', 'd();'],
		);

		assert.equal(fixWithPreset(code, 'recommended'), code);

		assert.equal(
			fixWithPreset(code, 'stanza'),
			lines('class A {', '  a = 1;', '  b = 2;', '  c = 3;', '  d = 4;', '}', '', 'a();', 'b();', 'c();', 'd();'),
		);
	});
});

describe('the options', () => {
	it('reject a value the schema does not allow', () => {
		const code = lines('run();');

		assert.throws(
			() => new Linter().verify(code, createConfig({ 'separate-multi-line-constructs': ['error', { switchCases: true }] })),
			/should NOT have more than 0 items/,
		);

		assert.throws(
			() => new Linter().verify(code, createConfig({ 'separate-guard-clauses': ['error', { guardRoots: ['assert'] }] })),
			/should NOT have more than 0 items/,
		);

		assert.throws(
			() => new Linter().verify(code, createConfig({ 'separate-declaration-runs': ['error', { splitDeclarationKinds: false }] })),
			/should NOT have more than 0 items/,
		);

		assert.throws(
			() => new Linter().verify(code, createConfig({ 'separate-import-groups': ['error', { typeImports: 'yes' }] })),
			/should be boolean/,
		);

		assert.throws(() => new Linter().verify(code, createConfig({ 'separate-import-groups': ['error', { types: true }] })), /Unexpected property/);

		for (const name of ['gather-loose-statements', 'gather-loose-members', 'keep-statement-runs-together', 'keep-member-runs-together']) {
			assert.throws(
				() => new Linter().verify(code, createConfig({ [name]: ['error', { maxLooseRunSize: 3 }] })),
				/should NOT have more than 0 items/,
				name,
			);
		}

		assert.throws(
			() => new Linter().verify(code, createConfig({ 'separate-multi-line-object-members': ['error', { objectMembers: false }] })),
			/should NOT have more than 0 items/,
		);
	});

	it('defaults to grouping type imports with value imports', () => {
		assert.deepEqual(rules['separate-import-groups'].meta.defaultOptions, [{ typeImports: false }]);
	});
});

/** Reads the rule and the level of each row of a table that links the rules, in the order of the rows. */
function readLevels(markdown: string): [string, string][] {
	const row = /^\| (?:[^|]*\| )?\[`([a-z-]+)`\]\([^)]*\) \| (none|minimal|recommended|stanza|opt-in) \|/gm;
	return [...markdown.matchAll(row)].map((match) => [match[1] ?? '', match[2] ?? '']);
}

/** Reads the title of each C# rule from the `# <ID> - <title>` heading of its page under `docs/csharp/rules`, or `docs/markup/rules` for a markup rule. */
function readCSharpTitles(): Map<string, string> {
	const directories = ['../../../docs/csharp/rules/', '../../../docs/markup/rules/'];

	return new Map(
		directories.flatMap((directory) =>
			readdirSync(fileURLToPath(new URL(directory, import.meta.url))).map((file): [string, string] => {
				const heading = /^# (ZA\d{4}) - (.+)$/m.exec(read(`${directory}${file}`));

				assert.ok(heading, `${file} has no heading of an ID and a title`);

				return [heading[1] ?? '', heading[2] ?? ''];
			}),
		),
	);
}

/** Reads the IDs that the `## C# counterpart` section of a rule's page links, which are none when the section says `None.`. */
function readCounterparts(name: string): string[] {
	const heading = '## C# counterpart';

	const section =
		read(`../../../docs/js/rules/${name}.md`)
			.split(/^(?=## )/m)
			.find((part) => part.startsWith(heading))
			?.slice(heading.length)
			.trim() ?? '';

	return section.startsWith('None.') ? [] : [...section.matchAll(/\[(ZA\d{4}) - /g)].map((match) => match[1] ?? '');
}

/** The words of a C# title that step 5 of the naming steps of the rule map swaps for the JS construct. */
const constructSwaps: [string, string][] = [
	['initializer members', 'object members'],
	['collection elements', 'array elements'],
	['switch sections', 'switch-cases'],
	['file-scoped namespace', 'directives'],
	['region directive', 'region-marker'],
	['directive block', 'suppression-block'],
	['markup elements', 'jsx-children'],
	['documentation comment', 'jsdoc block'],
	['attribute with declaration', 'decorator with declaration'],
	['markup element', 'jsx-element'],
];

/** The rules that the rule map lists as names that break the steps, with what each breaks. */
const namingExceptions: Record<string, string> = {
	'gather-loose-statements': 'drops a run of',
	'gather-loose-members': 'drops a run of',
	'keep-two-units-together': 'drops of a container',
	'keep-assertion-with-binding': 'drops narrowing',
	'keep-stacked-case-labels-together': 'names the one gap of ZA0204 that it judges',
	'separate-multi-line-enum-members': 'has no C# counterpart',
	'keep-single-line-enum-members-together': 'has no C# counterpart',
	'separate-test-blocks': 'has no C# counterpart',
};

/** Turns a C# title into a JS rule name by the naming steps of the rule map. */
function deriveName(title: string): string {
	// 1: the articles and its are dropped.
	const kept = (word: string) => !['a', 'an', 'the', 'its'].includes(word);
	const [verb = '', ...rest] = title.toLowerCase().split(' ');

	// The object of the verb ends where the second unit of a pair or the closing word of a keep rule starts.
	const end = rest.findIndex((word) => ['with', 'together', 'adjacent'].includes(word));
	const object = end === -1 ? rest : rest.slice(0, end);
	const tail = end === -1 ? [] : rest.slice(end);

	// 3 and 4: an object that the title brings in with a or an becomes plural, unless the title names a pair.
	const plural = tail[0] !== 'with' && ['a', 'an'].includes(object[0] ?? '');
	const of = object.indexOf('of');
	const head = (of === -1 ? object : object.slice(0, of)).filter(kept);
	const after = of === -1 ? [] : object.slice(of + 1).filter(kept);

	if (plural) {
		head.push(`${head.pop()}s`);
	}

	// 2: the noun after of becomes singular.
	if (after.length > 0) {
		after.push(after.pop()!.replace(/s$/, ''));
	}

	// 2: the noun after of leads the object, and the closing words follow it.
	let words = [verb, ...after, ...head, ...tail.filter(kept)].join(' ');

	// 5: a construct takes its JS name.
	for (const [from, to] of constructSwaps) {
		words = words.replace(new RegExp(`\\b${from}\\b`), to);
	}

	return words.replaceAll(' ', '-');
}

describe('the shared settings', () => {
	it('read the default list of guard roots, or the one a setting gives', () => {
		assert.deepEqual([...readSharedSettings({}).guardRoots], [...defaultGuardRoots]);
		assert.deepEqual([...readSharedSettings({ stanza: { guardRoots: ['check'] } }).guardRoots], ['check']);
	});

	it('read an empty list as no roots, and a key that is left out as its default', () => {
		const empty = readSharedSettings({ stanza: { assertionRoots: [], testRoots: [], guardRoots: [] } });

		assert.deepEqual([...empty.assertionRoots, ...empty.testRoots, ...empty.guardRoots], []);

		for (const settings of [undefined, {}, { stanza: undefined }, { stanza: {} }, { stanza: { guardRoots: undefined } }]) {
			const shared = readSharedSettings(settings);

			assert.deepEqual([...shared.assertionRoots], [...defaultAssertionRoots]);
			assert.deepEqual([...shared.testRoots], [...defaultTestRoots]);
			assert.deepEqual([...shared.guardRoots], [...defaultGuardRoots]);
			assert.equal(shared.maxLooseRunSize, defaultMaxLooseRunSize);
		}
	});

	it('read a full configuration of every setting', () => {
		const shared = readSharedSettings({
			stanza: { assertionRoots: ['should'], testRoots: ['spec', 'scenario'], guardRoots: ['ensure'], maxLooseRunSize: 7 },
		});

		assert.deepEqual([...shared.assertionRoots], ['should']);
		assert.deepEqual([...shared.testRoots], ['spec', 'scenario']);
		assert.deepEqual([...shared.guardRoots], ['ensure']);
		assert.equal(shared.maxLooseRunSize, 7);
	});

	it('read the limit of a loose run as a whole number from the least to the greatest', () => {
		assert.deepEqual([leastMaxLooseRunSize, defaultMaxLooseRunSize, greatestMaxLooseRunSize], [0, 3, 1000]);

		for (const value of [leastMaxLooseRunSize, 1, greatestMaxLooseRunSize]) {
			assert.equal(readSharedSettings({ stanza: { maxLooseRunSize: value } }).maxLooseRunSize, value);
		}
	});

	it('read one settings object once, however many rules and files ask', () => {
		const settings = { stanza: { guardRoots: ['ensure'] } };
		assert.equal(readSharedSettings(settings), readSharedSettings(settings));
	});

	it('reject an unknown key, and name the keys that exist', () => {
		const known =
			'the settings are assertionRoots, declarationShapes, guardRoots, maxLooseRunSize, receiverComparison, receiverRoots, returnGaps, suppressionBlockPadding and testRoots.';

		assert.throws(
			() => readSharedSettings({ stanza: { maxLooseRunsize: 5 } }),
			new Error(`Stanza: unknown setting "maxLooseRunsize" in settings.stanza; ${known}`),
		);

		assert.throws(() => readSharedSettings({ stanza: { guardRoots: ['assert'], extra: true } }), /unknown setting "extra" in settings.stanza/);
	});

	it('reject a list that is no array, and name the key and the value', () => {
		for (const key of ['assertionRoots', 'testRoots', 'guardRoots', 'receiverRoots']) {
			assert.throws(
				() => readSharedSettings({ stanza: { [key]: 'expect' } }),
				new Error(`Stanza: setting "${key}" must be an array of strings, but is "expect".`),
			);

			for (const value of [7, null, true, {}]) {
				assert.throws(() => readSharedSettings({ stanza: { [key]: value } }), /must be an array of strings, but is/, String(value));
			}
		}
	});

	it('reject a list that holds an item that is no string, and name the item', () => {
		assert.throws(
			() => readSharedSettings({ stanza: { testRoots: ['it', 2] } }),
			new Error('Stanza: setting "testRoots" must be an array of strings, but item 1 is 2.'),
		);

		assert.throws(() => readSharedSettings({ stanza: { guardRoots: [null] } }), /but item 0 is null./);
	});

	it('reject a name that is blank or has spaces around it, which would match nothing, and name the item', () => {
		assert.throws(
			() => readSharedSettings({ stanza: { receiverRoots: ['db', ''] } }),
			new Error('Stanza: setting "receiverRoots" must list names that are not blank and have no spaces around them, but item 1 is "".'),
		);

		for (const key of ['assertionRoots', 'testRoots', 'guardRoots', 'receiverRoots']) {
			for (const name of [' ', ' logger ', 'logger\t']) {
				assert.throws(
					() => readSharedSettings({ stanza: { [key]: [name] } }),
					/must list names that are not blank and have no spaces around them/,
					name,
				);
			}
		}
	});

	it('reject a limit that is no whole number from the least to the greatest, and name the value', () => {
		const range = `must be a whole number from ${leastMaxLooseRunSize} to ${greatestMaxLooseRunSize}`;

		assert.throws(
			() => readSharedSettings({ stanza: { maxLooseRunSize: 'five' } }),
			new Error(`Stanza: setting "maxLooseRunSize" ${range}, but is "five".`),
		);

		const invalid: [unknown, string][] = [
			[2.5, '2.5'],
			[-1, '-1'],
			[1001, '1001'],
			[Number.NaN, 'NaN'],
			[Number.POSITIVE_INFINITY, 'Infinity'],
			['4', '"4"'],
			[null, 'null'],
			[true, 'true'],
			[[4], '[4]'],
		];

		for (const [value, shown] of invalid) {
			assert.throws(
				() => readSharedSettings({ stanza: { maxLooseRunSize: value } }),
				new Error(`Stanza: setting "maxLooseRunSize" ${range}, but is ${shown}.`),
			);
		}
	});

	it('reject a settings.stanza that is no object of settings', () => {
		for (const value of ['strict', 3, null, true, ['guardRoots']]) {
			assert.throws(
				() => readSharedSettings({ stanza: value }),
				/^Error: Stanza: settings.stanza must be an object of settings, but is .*; the settings are assertionRoots, declarationShapes, guardRoots, maxLooseRunSize, receiverComparison, receiverRoots, returnGaps, suppressionBlockPadding and testRoots.$/,
				String(value),
			);
		}
	});

	it('fail the lint run of a rule that is enabled, whichever rule it is, with a message that names the setting', () => {
		const code = lines('run();');

		const message =
			/Stanza: unknown setting "maxLooseRunsize" in settings.stanza; the settings are assertionRoots, declarationShapes, guardRoots, maxLooseRunSize, receiverComparison, receiverRoots, returnGaps, suppressionBlockPadding and testRoots./;

		for (const name of Object.keys(rules)) {
			assert.throws(() => new Linter().verify(code, createConfig({ [name]: 'error' }, { stanza: { maxLooseRunsize: 5 } })), message, name);
		}

		assert.throws(
			() => new Linter().verify(code, createConfig({ 'separate-guard-clauses': 'error' }, { stanza: { maxLooseRunSize: 'five' } })),
			/Stanza: setting "maxLooseRunSize" must be a whole number from 0 to 1000, but is "five"./,
		);

		assert.throws(
			() => new Linter().verify(code, createConfig(readPresetRules('stanza'), { stanza: { assertionRoots: 'expect' } })),
			/Stanza: setting "assertionRoots" must be an array of strings, but is "expect"./,
		);
	});

	it('fail no lint run where no Stanza rule runs, because nothing reads the settings', () => {
		const code = lines('run();');
		const settings = { stanza: { maxLooseRunsize: 5 } };

		assert.deepEqual(new Linter().verify(code, createConfig(readPresetRules('none'), settings)), []);
		assert.deepEqual(new Linter().verify(code, createConfig({ 'separate-guard-clauses': 'off' }, settings)), []);
	});

	it('pass a lint run that has a full valid configuration', () => {
		const code = lines('run();');
		const settings = { stanza: { assertionRoots: ['should'], testRoots: ['spec'], guardRoots: ['ensure'], maxLooseRunSize: 0 } };

		assert.deepEqual(new Linter().verify(code, createConfig(readPresetRules('stanza'), settings)), []);
	});

	it('give both rules that gather loose runs the one limit', () => {
		const code = lines(
			'a();',
			'',
			'b();',
			'',
			'c();',
			'',
			'd();',
			'',
			'class A {',
			'  a = 1;',
			'',
			'  b = 2;',
			'',
			'  c = 3;',
			'  d = 4;',
			'',
			'  e = 5;',
			'}',
		);

		const rules = { 'gather-loose-statements': 'error', 'gather-loose-members': 'error' } as const;
		const strict = lines('a();', 'b();', 'c();', 'd();', '', 'class A {', '  a = 1;', '  b = 2;', '', '  c = 3;', '  d = 4;', '', '  e = 5;', '}');

		assert.equal(fix(code, rules, { stanza: { maxLooseRunSize: 1 } }), strict);
		assert.equal(fix(code, rules, { stanza: { maxLooseRunSize: 5 } }), code);
		assert.equal(fix(code, rules, { stanza: { maxLooseRunSize: 0 } }), code);
	});
});

describe('the roots', () => {
	it('make a call to a test root a test block that joins no run, whether or not separate-test-blocks is enabled', () => {
		const code = lines("it.todo('a');", "it.todo('b');", 'log(1);');
		const runs: Record<string, Linter.RuleEntry> = { 'separate-invocation-runs': 'error', 'separate-await-runs': 'error' };

		assert.deepEqual(reporters(code, runs), []);
		assert.deepEqual(reporters(code, { ...runs, 'separate-test-blocks': 'error' }), ['stanza/separate-test-blocks']);
		assert.deepEqual(reporters(code, runs, 'file.ts', { stanza: { testRoots: [] } }), ['stanza/separate-invocation-runs']);
	});

	it('make a name that is a test root and an assertion root a test block', () => {
		const code = lines('check(1);', 'check(2);', 'log(1);');
		const settings = { stanza: { assertionRoots: ['check'] } };

		assert.deepEqual(reporters(code, { 'separate-assertion-runs': 'error' }, 'file.ts', settings), ['stanza/separate-assertion-runs']);

		assert.deepEqual(
			reporters(code, { 'separate-assertion-runs': 'error' }, 'file.ts', { stanza: { ...settings.stanza, testRoots: ['check'] } }),
			[],
		);
	});

	it('read an empty list as no roots', () => {
		const code = lines('expect(1);', 'expect(2);', 'log(1);');

		assert.deepEqual(reporters(code, { 'separate-assertion-runs': 'error' }), ['stanza/separate-assertion-runs']);
		assert.deepEqual(reporters(code, { 'separate-assertion-runs': 'error' }, 'file.ts', { stanza: { assertionRoots: [] } }), []);
	});
});

describe('the documentation', () => {
	it('lists each rule once at the level of its preset in the readme', () => {
		const listed = readLevels(read('../README.md'));

		assert.deepEqual(
			listed.map(([name]) => name).sort(),
			[...Object.keys(configs.stanza.rules ?? {}).map((name) => name.replace('stanza/', '')), ...optInRules].sort(),
		);

		for (const [name, level] of listed) {
			assert.equal(level, readRuleLevel(name), `${name} is listed at another level than its preset`);
		}
	});

	it('lists each rule of the plugin at the level of its preset in the rule map', () => {
		const listed = new Map(readLevels(read('../docs/Rule-map.md')));

		assert.deepEqual([...listed.keys()].sort(), Object.keys(rules).sort());

		for (const [name, level] of listed) {
			assert.equal(level, readRuleLevel(name), `${name} is listed at another level than its preset`);
		}
	});

	it('names the C# counterparts of each rule in the rule map by the titles of their pages', () => {
		const titles = readCSharpTitles();
		const map = read('../docs/Rule-map.md').split(/\r?\n/);

		for (const name of Object.keys(rules)) {
			const codes = readCounterparts(name);
			const row = map.find((line) => line.includes(`| [\`${name}\`](../../../docs/js/rules/${name}.md) |`));
			const expected = codes.length === 0 ? 'none' : codes.map((code) => `\`${code}\` ${titles.get(code)}`).join(', ');

			assert.equal(row?.split(' | ')[0], `| ${expected}`, `${name} names its C# counterparts apart from their pages`);
		}
	});

	it('names each rule by the naming steps of the rule map, or lists it among the names that break them', () => {
		const titles = readCSharpTitles();

		for (const name of Object.keys(rules)) {
			const codes = readCounterparts(name);
			const derived = codes.length === 0 ? 'none' : deriveName(titles.get(codes[0] ?? '') ?? '');

			if (name in namingExceptions) {
				assert.notEqual(name, derived, `${name} follows the steps, so it breaks none`);
			} else {
				assert.equal(name, derived, `${name} breaks the naming steps without a reason in the rule map`);
			}
		}
	});

	// The configurator lists the rules of stylelint-config-stanza beside these, but Stylelint names them and they have no C# counterpart.
	it('keeps the core rules of Stylelint that stylelint-config-stanza sets out of the plugin, the rule map and the naming steps', () => {
		const pages = readdirSync(fileURLToPath(new URL('../../../docs/js/stylelint/rules/', import.meta.url)));
		const map = read('../docs/Rule-map.md');

		assert.ok(pages.length > 0, 'the config has rule pages');

		for (const name of pages.map((page) => page.replace(/\.md$/, ''))) {
			assert.ok(!(name in rules), `${name} is a rule of the plugin too`);
			assert.ok(!(name in namingExceptions), `${name} is listed among the names that break the steps`);
			assert.ok(!map.includes(`\`${name}\``), `${name} is named in the rule map`);
		}
	});

	it('lists the names that break the naming steps in the rule map as the tests do', () => {
		const map = read('../docs/Rule-map.md');
		const section = /^These names break the steps:$([^]*?)^## /m.exec(map)?.[1] ?? '';
		const listed = [...section.matchAll(/`([a-z-]+)`/g)].map((match) => match[1] ?? '').filter((name) => name in rules);

		assert.deepEqual(listed.toSorted(), Object.keys(namingExceptions).toSorted());
	});

	it('lists the owner order of the rule map in the order of the code', () => {
		const map = read('../docs/Rule-map.md');
		const section = map.slice(map.indexOf('## One owner per gap'));
		const listed = [...section.matchAll(/^\d+\. `([a-z-]+)`$/gm)].map((match) => match[1]);

		assert.deepEqual(listed, [...addOrder]);
	});

	it('lists the order of the rules that keep a pair in the rule map in the order of the code', () => {
		const map = read('../docs/Rule-map.md');
		const section = /^## Rules that keep a pair together$([^]*?)^## /m.exec(map)?.[1] ?? '';
		const listed = [...(section.split('Each removes')[0] ?? '').matchAll(/`(keep-[a-z-]+)`/g)].map((match) => match[1]);

		assert.deepEqual(listed, [...keepOrder]);
	});

	it('lists the order of the rules that remove a gap in the rule map in the order of the code', () => {
		const map = read('../docs/Rule-map.md');
		const section = /^## Rules that remove a gap$([\s\S]*)/m.exec(map)?.[1] ?? '';
		const listed = [...section.matchAll(/`([a-z-]+)`/g)].map((match) => match[1]);

		assert.deepEqual(listed, [...removeOrder]);
	});
});
