import { readdirSync } from 'node:fs';
import { join } from 'node:path';

import { describe, expect, it } from 'vitest';

import { extractJavascript, readJavascript } from '../../../build/readers/javascript.ts';
import { jsSourcePaths, pythonSourcePaths, resolveLinks } from '../../../build/readers/source.ts';
import { blobUrl } from '../../../src/address/links.ts';
import { isStylelintRule, optionId } from '../../../src/state/model.ts';
import { expandHtml } from '../../../src/util/compact.ts';
import type { MetadataJson } from '../../fixtures.ts';
import { failsOnJavascript, failsOnPython, failsOnPythonMetadata, realJavascript, realPython, repositoryRoot } from '../../fixtures.ts';

const pagesIn = (directory: string): string[] =>
	readdirSync(join(repositoryRoot, directory))
		.filter((name) => name.endsWith('.md'))
		.map((name) => name.replace(/\.md$/, ''));

const layout = [
	'Layout - Blank lines',
	'Layout - Runs',
	'Layout - Imports and headers',
	'Layout - Keepers',
	'Layout - List elements',
	'Layout - Clauses and blocks',
	'Layout - Directives',
	'Layout - Attributes and decorators',
	'Layout - Documentation comments and docstrings',
];

function failsOnPlugin(change: (data: Record<string, any>) => void, message: RegExp): void {
	failsOnJavascript(
		'metadata',

		(text) => {
			const data = JSON.parse(text);
			change(data);

			return JSON.stringify(data);
		},

		message,
	);
}

describe('the catalog of JS Stanza', () => {
	const jsRules = realJavascript.rules.filter((rule) => !isStylelintRule(rule));

	it('holds a rule for every page, each with an example', () => {
		expect(jsRules.map((rule) => rule.id).toSorted()).toEqual(pagesIn(jsSourcePaths.rules).toSorted());

		for (const rule of jsRules) {
			expect(rule.examples.length, rule.id).toBeGreaterThan(0);

			expect(
				rule.examples.every((example) => example.afters.length > 0 === !example.unchanged),
				rule.id,
			).toBe(true);

			expect(rule.tierText, rule.id).toBe(`Level: ${rule.level}`);
			expect(rule.pageUrl, rule.id).toBe(`https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/${rule.id}.md`);
		}
	});

	it('leaves the facts only the C# and Markup pages hold out of the rules and the options of JS and Python', () => {
		for (const catalog of [realJavascript, realPython]) {
			expect(catalog.rules.filter((rule) => rule.csharp !== undefined).map((rule) => rule.id)).toEqual([]);
			expect(catalog.options.filter((option) => option.csharp !== undefined).map(optionId)).toEqual([]);
		}
	});

	it('lists the families of the readme in order, followed by the core rules of Stylelint', () => {
		expect(realJavascript.groups).toEqual([...layout, 'Layout - Markup rules', 'CSS (Stylelint config)']);

		expect(realJavascript.rules.find((rule) => rule.id === 'separate-await-runs')).toMatchObject({
			level: 'stanza',
			group: 'Layout - Runs',
			title: '',
		});
	});

	it('follows the family order and the rows within each family when the readme moves them', () => {
		const sources = readJavascript(repositoryRoot);

		sources.readme.text = sources.readme.text.replace(/(#### Blank lines[^]*?)(#### Runs[^]*?)(?=#### )/, '$2$1');

		const catalog = extractJavascript(sources);

		expect(catalog.groups.slice(0, 2)).toEqual(['Layout - Runs', 'Layout - Blank lines']);
		expect(catalog.rules.slice(0, 2).map((rule) => rule.id)).toEqual(['separate-declaration-runs', 'separate-invocation-runs']);
	});

	it('rejects repeated categories and families even when the heading has trailing spaces', () => {
		failsOnJavascript('readme', (text) => text.replace('#### Runs', '#### Blank lines '), /expected one .*Layout - Blank lines/);
		failsOnPython('readme', (text) => text.replace('### Style', '### Layout '), /repeated or empty category "Layout"/);
	});

	it('rejects missing headings, repeated families, duplicate rows and links to the wrong page', () => {
		failsOnJavascript('readme', (text) => text.replace('### Layout', ''), /expected a category and family/);
		failsOnJavascript('readme', (text) => text.replace('#### Runs', ''), /expected a category and family/);
		failsOnJavascript('readme', (text) => text.replace('#### Runs', '#### Blank lines'), /expected one .*Layout - Blank lines/);

		failsOnPython('readme', (text) => text.replace(/^\| \[`ZA3012`\].*$/m, '$&\n$&'), /ZA3012 appears twice/);
		failsOnPython('readme', (text) => text.replace('ZA3012-separate-guard-clauses.md', 'other.md'), /link for ZA3012 points to other/);
	});

	it('reads the options of the rule pages and the settings the rules share, with the defaults of the code', () => {
		const options = new Map(realJavascript.options.map((option) => [optionId(option), option]));

		expect([...options.keys()]).toEqual([
			'assertionRoots',
			'separate-base-call.baseCallGaps',
			'declarationShapes',
			'guardRoots',
			'maxLooseRunSize',
			'receiverComparison',
			'receiverRoots',
			'separate-region-markers.regionPadding',
			'returnGaps',
			'suppressionBlockPadding',
			'testRoots',
			'separate-import-groups.typeImports',
		]);

		expect(options.get('separate-import-groups.typeImports')).toMatchObject({
			kind: 'enum',
			defaultValue: 'false',
			global: false,
			scope: 'separate-import-groups',
			rules: ['separate-import-groups'],
		});

		expect(options.get('separate-region-markers.regionPadding')).toMatchObject({
			kind: 'enum',
			defaultValue: 'padded',
			choices: ['padded', 'tight'],
			global: false,
			rules: ['separate-region-markers'],
		});

		expect(options.get('guardRoots')).toMatchObject({
			kind: 'list',
			defaultValue: 'assert, invariant',
			global: true,

			rules: [
				'separate-guard-clauses',
				'separate-checked-stanzas',
				'separate-base-call',
				'separate-narrowing-assertion-stanzas',
				'keep-guard-clauses-together',
				'keep-guard-with-binding',
				'keep-assertion-with-binding',
			],
		});

		expect(options.get('returnGaps')).toMatchObject({
			kind: 'enum',
			defaultValue: 'multiline',
			choices: ['multiline', 'multiline-or-unrelated', 'unrelated'],
			global: true,
			rules: ['separate-jump-statements'],
		});

		expect(options.get('declarationShapes')).toMatchObject({ kind: 'enum', defaultValue: 'split', choices: ['merge', 'split'], global: true });
		expect(options.get('receiverRoots')).toMatchObject({ kind: 'list', defaultValue: null, global: true });
		expect(options.get('assertionRoots')).toMatchObject({ kind: 'list', defaultValue: 'assert, expect, expectTypeOf, t', global: true });
		expect(options.get('testRoots')?.defaultValue).toMatch(/^describe, it, test, /);
		expect(options.get('assertionRoots')?.examples).toHaveLength(1);

		expect(options.get('maxLooseRunSize')).toMatchObject({
			kind: 'number',
			defaultValue: '3',
			min: 0,
			max: 1000,
			global: true,
			rules: ['gather-loose-statements', 'gather-loose-members'],
		});

		expect(options.get('maxLooseRunSize')?.scope).toBeUndefined();
		expect(options.get('maxLooseRunSize')?.examples).toHaveLength(1);
	});

	it('lists the rule no preset holds as opt-in, which the page does not apply by default', () => {
		const optIn = realJavascript.rules.filter((rule) => rule.level === 'opt-in');

		expect(optIn.map((rule) => rule.id)).toEqual([
			'separate-checked-stanzas',
			'separate-narrowing-assertion-stanzas',
			'separate-receiver-groups',
			'keep-statement-runs-together',
			'keep-member-runs-together',
			'keep-guard-clauses-together',
			'keep-guard-with-binding',
			'keep-jump-with-binding',
			'keep-assertion-with-binding',
			'keep-dependent-bindings-together',
			'keep-initialization-with-calls',
			'keep-accumulator-with-loop',
			'keep-receiver-groups-together',
			'keep-backing-field-with-property',
			'keep-multi-line-switch-cases-together',
			'keep-multi-line-declarators-together',
			'keep-multi-line-jsx-children-together',
			'remove-jsx-element-padding',
		]);

		expect(optIn.every((rule) => !rule.onByDefault && rule.tierText === 'Level: opt-in')).toBe(true);
	});

	it('fails the build on a preset entry that sets options, which neither the build nor the writer of the config takes', () => {
		failsOnPlugin(({ presets }) => {
			presets.stanza['stanza/separate-import-groups'] = ['error', { typeImports: true }];
		}, /metadata\.json: expected a stanza rule at 'error' in stanza, found stanza\/separate-import-groups/);
	});

	it('lists the options a rule takes, its own and the settings its page names', () => {
		const byId = new Map(realJavascript.rules.map((rule) => [rule.id, rule]));

		expect(byId.get('separate-import-groups')?.options).toEqual(['separate-import-groups.typeImports']);
		expect(byId.get('separate-multi-line-constructs')?.options).toEqual([]);
		expect(byId.get('separate-multi-line-jsx-children')?.options).toEqual([]);
		expect(byId.get('separate-declaration-runs')?.options).toEqual(['declarationShapes']);
		expect(byId.get('separate-assertion-runs')?.options).toEqual(['assertionRoots']);
		expect(byId.get('separate-guard-clauses')?.options).toEqual(['guardRoots']);
		expect(byId.get('separate-base-call')?.options).toEqual(['separate-base-call.baseCallGaps', 'guardRoots']);
		expect(byId.get('separate-await-runs')?.options).toEqual([]);
		expect(byId.get('gather-loose-statements')?.options).toEqual(['maxLooseRunSize']);
		expect(byId.get('gather-loose-members')?.options).toEqual(['maxLooseRunSize']);
		expect(byId.get('keep-statement-runs-together')?.options).toEqual([]);
		expect(byId.get('keep-member-runs-together')?.options).toEqual([]);

		for (const kind of ['object-members', 'array-elements', 'enum-members', 'arguments', 'parameters']) {
			expect(byId.get(`keep-single-line-${kind}-together`)).toMatchObject({ level: 'stanza', options: [] });
			expect(byId.get(`separate-multi-line-${kind}`)).toMatchObject({ level: 'stanza', options: [] });
		}

		expect(new Set(realJavascript.options.map(optionId)).size).toBe(realJavascript.options.length);
	});

	it('turns a relative link into a GitHub address, and a link to a rule page into a selection', () => {
		const htmlOf = (id: string): string =>
			realJavascript.rules
				.find((candidate) => candidate.id === id)!
				.parts.flatMap((part) => (part.kind === 'p' ? [expandHtml(part.html)] : part.kind === 'ul' ? part.items.map(expandHtml) : []))
				.join(' ');

		expect(htmlOf('separate-test-blocks')).toContain(
			'<a href="https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-multi-line-constructs.md" target="_blank" rel="noopener" data-select="separate-multi-line-constructs">',
		);

		expect(htmlOf('separate-multi-line-constructs')).toContain(
			'<a href="https://github.com/Nickelony/Stanza/blob/main/js/eslint-plugin/docs/Quirks.md#gaps-where-no-rule-inserts-a-blank-line" target="_blank" rel="noopener">quirks</a>',
		);
	});

	it('reads a pair from every row of the pair table of the rule map, with the separating half as the default half and the tight half as the owner', () => {
		expect(realJavascript.pairs).toEqual([
			{
				first: 'separate-multi-line-switch-cases',
				second: 'keep-multi-line-switch-cases-together',
				defaultHalf: 'separate-multi-line-switch-cases',
				ownerWhenBothEnabled: 'keep-multi-line-switch-cases-together',
			},

			{
				first: 'separate-multi-line-jsx-children',
				second: 'keep-multi-line-jsx-children-together',
				defaultHalf: 'separate-multi-line-jsx-children',
				ownerWhenBothEnabled: 'keep-multi-line-jsx-children-together',
			},

			{
				first: 'separate-multi-line-declarators',
				second: 'keep-multi-line-declarators-together',
				defaultHalf: 'separate-multi-line-declarators',
				ownerWhenBothEnabled: 'keep-multi-line-declarators-together',
			},
		]);

		const opposites = realJavascript.rules.filter((rule) => rule.opposite !== undefined).map((rule) => `${rule.id}>${rule.opposite}`);

		expect(opposites.toSorted()).toEqual([
			'keep-multi-line-declarators-together>separate-multi-line-declarators',
			'keep-multi-line-jsx-children-together>separate-multi-line-jsx-children',
			'keep-multi-line-switch-cases-together>separate-multi-line-switch-cases',
			'separate-multi-line-declarators>keep-multi-line-declarators-together',
			'separate-multi-line-jsx-children>keep-multi-line-jsx-children-together',
			'separate-multi-line-switch-cases>keep-multi-line-switch-cases-together',
		]);

		expect(realJavascript.rules.find((rule) => rule.id === 'separate-directives')?.opposite).toBeUndefined();
		expect(realJavascript.rules.find((rule) => rule.id === 'separate-checked-stanzas')?.opposite).toBeUndefined();
	});

	it('reads metadata independently of how the plugin formats its output', () => {
		const sources = readJavascript(repositoryRoot);
		sources.metadata.text = JSON.stringify(JSON.parse(sources.metadata.text), null, 2);
		expect(extractJavascript(sources)).toEqual(realJavascript);
	});

	it('checks the registered rules, cumulative presets, schemas and shared settings', () => {
		failsOnJavascript('metadata', () => '{}', /metadata\.json: expected rules, settings and presets/);

		failsOnJavascript(
			'rules:separate-base-call.md',
			(text) => text.replace('`"opening"` separates', '`"other"` separates'),
			/separate-base-call\.md: the choices of baseCallGaps disagree/,
		);

		failsOnPlugin(({ rules }) => {
			delete rules['separate-import-groups'];
		}, /separate-import-groups has a page but no registered rule/);

		failsOnPlugin(({ rules }) => {
			rules.extra = {};
		}, /extra is registered but belongs to no preset/);

		failsOnPlugin(({ presets }) => {
			delete presets.stanza['stanza/separate-file-header'];
		}, /stanza drops separate-file-header/);

		failsOnPlugin(({ rules }) => {
			rules['separate-base-call'].schema[0].properties.baseCallGaps.enum = ['opening'];
		}, /unsupported schema or default/);

		failsOnPlugin(({ rules }) => {
			rules['separate-import-groups'].schema[0].properties = {};
		}, /no schema for separate-import-groups.typeImports/);

		failsOnPlugin(({ settings }) => {
			settings.extra = { defaultValue: [] };
		}, /the setting extra has no example/);
	});

	it('fails with the file when the pair table and the rule sources describe other pairs', () => {
		const row =
			'| Two cases of a `switch` statement, when either spans several lines | `separate-multi-line-switch-cases` | `keep-multi-line-switch-cases-together` |';

		failsOnJavascript(
			'ruleMap',
			(text) => text.replace(row, row.replace('`keep-multi-line-switch-cases-together`', '`keep-single-line-switch-cases-together`')),
			/Rule-map\.md: the default half of separate-multi-line-switch-cases and keep-single-line-switch-cases-together is separate-multi-line-switch-cases, but separate-multi-line-switch-cases and keep-single-line-switch-cases-together is in a level/,
		);

		failsOnJavascript(
			'ruleMap',
			(text) => text.replace(row, row.replace('`separate-multi-line-switch-cases`', '`separate-multi-line-switch`')),
			/Rule-map\.md: the pair table lists separate-multi-line-switch, which has no page under docs\/js\/rules/,
		);

		failsOnJavascript(
			'ruleMap',
			(text) => text.replace(/^\| Two cases of a `switch` statement.*\n/m, ''),
			/Rule-map\.md: separate-multi-line-switch-cases declares keep-multi-line-switch-cases-together as its opposite, but the pair table has no row that separates with it/,
		);

		failsOnPlugin(({ rules }) => {
			rules['separate-multi-line-switch-cases'].opposite = 'keep-multi-line-jsx-children-together';
		}, /Rule-map\.md: the pair table pairs separate-multi-line-switch-cases with keep-multi-line-switch-cases-together, but its source declares keep-multi-line-jsx-children-together/);

		failsOnPlugin(({ rules }) => {
			delete rules['separate-multi-line-jsx-children'].opposite;
		}, /Rule-map\.md: the pair table pairs separate-multi-line-jsx-children with keep-multi-line-jsx-children-together, but its source declares no opposite/);
	});

	it('fails with the file when a source disagrees with the others', () => {
		failsOnJavascript(
			'readme',
			(text) => text.replace('separate-await-runs.md) | stanza', 'separate-await-runs.md) | recommended'),
			/js\/eslint-plugin\/README\.md: .*separate-await-runs/,
		);

		failsOnJavascript(
			'readme',
			(text) => text.replace(`(${blobUrl}/docs/js/rules/separate-await-runs.md)`, '(docs/rules/separate-await-runs.md)'),
			/js\/eslint-plugin\/README\.md: the rule row .*separate-await-runs.* does not start with a link to https:\/\/github\.com\/.*\/docs\/js\/rules\/<page>\.md/,
		);

		failsOnPlugin(({ presets }) => {
			delete presets.stanza['stanza/separate-await-runs'];
		}, /js\/eslint-plugin\/dist\/metadata\.json: separate-await-runs is in no preset/);

		failsOnPlugin(({ presets }) => {
			presets.stanza['stanza/keep-member-runs-together'] = 'error';
		}, /js\/eslint-plugin\/dist\/metadata\.json: keep-member-runs-together is an opt-in rule, but the stanza preset holds it/);

		failsOnPlugin(({ optIn }) => {
			optIn.splice(optIn.indexOf('keep-statement-runs-together'), 1);
		}, /js\/eslint-plugin\/dist\/metadata\.json: keep-statement-runs-together is in no preset there, but its page says opt-in/);

		failsOnPlugin(({ presets }) => {
			presets.stanza['stanza/no-such-rule'] = 'error';
		}, /js\/eslint-plugin\/dist\/metadata\.json: no-such-rule is in the stanza preset but has no page under docs\/js\/rules/);

		failsOnPlugin(({ optIn }) => {
			optIn.push('no-such-rule');
		}, /js\/eslint-plugin\/dist\/metadata\.json: no-such-rule is in the opt-in list but has no page under docs\/js\/rules/);

		failsOnPlugin((data) => {
			delete data.optIn;
		}, /expected an opt-in list/);

		failsOnPlugin(({ rules }) => {
			rules['separate-import-groups'].defaults[0].typeImports = true;
		}, /separate-import-groups\.md: .*typeImports.*default/);

		failsOnPlugin(({ settings }) => {
			settings.declarationShapes.defaultValue = 'other';
		}, /the default of declarationShapes is outside its choices/);

		failsOnJavascript(
			'rules:separate-declaration-runs.md',
			(text) => text.replace("declarationShapes: 'split'", "declarationShapes: 'other'"),
			/separate-declaration-runs\.md: the example of declarationShapes names a value outside its choices/,
		);

		failsOnPlugin(({ settings }) => {
			delete settings.testRoots;
		}, /separate-test-blocks\.md: .*testRoots.*metadata\.json/);

		failsOnPlugin(({ settings }) => {
			delete settings.guardRoots;
		}, /separate-guard-clauses\.md: .*guardRoots.*metadata\.json/);

		failsOnJavascript(
			'rules:separate-guard-clauses.md',
			(text) => text.replace('**Level: stanza.**', 'Level: stanza'),
			/separate-guard-clauses\.md: .*level line/,
		);

		failsOnJavascript(
			'rules:separate-guard-clauses.md',
			(text) => text.replace('**Level: stanza.**', '**Level: opt-in.**'),
			/js\/eslint-plugin\/README\.md: the table gives separate-guard-clauses the level stanza, but its page says opt-in/,
		);

		failsOnPlugin(({ settings }) => {
			settings.maxLooseRunSize.defaultValue = 4;
		}, /gather-loose-statements\.md: the example of maxLooseRunSize shows 3, but .*metadata\.json gives it the default 4/);

		failsOnJavascript(
			'rules:gather-loose-statements.md',
			(text) => text.replace('maxLooseRunSize: 3', 'maxLooseRunSize: 4'),
			/gather-loose-statements\.md: the example of maxLooseRunSize shows 4, but .*metadata\.json gives it the default 3/,
		);

		failsOnPlugin(({ settings }) => {
			settings.maxLooseRunSize.max = 2000;
		}, /gather-loose-statements\.md: the Settings section does not say that maxLooseRunSize is a whole number from 0 to 2000/);

		failsOnJavascript(
			'rules:gather-loose-statements.md',
			(text) => text.replace('from 0 to 1000', 'from 1 to 1000'),
			/gather-loose-statements\.md: the Settings section does not say that maxLooseRunSize is a whole number from 0 to 1000/,
		);

		failsOnPlugin(({ settings }) => {
			delete settings.maxLooseRunSize.min;
		}, /invalid default or bounds for maxLooseRunSize/);

		failsOnPlugin(({ settings }) => {
			delete settings.maxLooseRunSize;
		}, /gather-loose-statements\.md: the setting maxLooseRunSize has no matching default/);

		failsOnJavascript(
			'rules:separate-guard-clauses.md',
			(text) => text.replace('```ts\n// Before', '```ts\n// Previously'),
			/separate-guard-clauses\.md/,
		);
	});
});

describe('the core rules of Stylelint on the JS page', () => {
	const cssRules = realJavascript.rules.filter(isStylelintRule);
	const configured = ['at-rule-empty-line-before', 'rule-empty-line-before', 'declaration-empty-line-before'];

	it('holds a rule for each entry of the config, in its order, and a page for each', () => {
		expect(cssRules.map((rule) => rule.id)).toEqual(configured);
		expect(configured.toSorted()).toEqual(pagesIn(jsSourcePaths.stylelintRules));
		expect(realJavascript.rules.slice(-configured.length)).toEqual(cssRules);
	});

	it('lists them under a group of their own, outside the levels, on until the visitor turns one off', () => {
		for (const rule of cssRules) {
			expect(rule, rule.id).toMatchObject({
				group: 'CSS (Stylelint config)',
				level: 'always',
				tier: 'error',
				onByDefault: true,
				options: [],
				title: '',
			});

			expect(rule.pageUrl, rule.id).toBe(`${blobUrl}/docs/js/stylelint/rules/${rule.id}.md`);
			expect(rule.opposite, rule.id).toBeUndefined();
		}
	});

	it('takes the entry of each rule from the config, and shows it with the examples and the options table of its page', () => {
		const rule = cssRules.find((candidate) => candidate.id === 'rule-empty-line-before')!;

		expect(rule.stylelint).toEqual({
			entry: "'rule-empty-line-before': ['always-multi-line', { except: ['first-nested'], ignore: ['after-comment'] }]",
		});

		expect(rule.summary).toBe('Asks for a blank line above a rule that spans several lines, and for none above it when it opens a block.');
		expect(rule.examples).toHaveLength(1);
		expect(rule.examples[0]!.before.lang).toBe('css');
		expect(rule.examples[0]!.before.code).toMatch(/^\.card \{\n\n\t\.title \{/);
		expect(rule.examples[0]!.afters.map((after) => after.label)).toEqual(['']);
		expect(rule.parts[0]).toEqual({ kind: 'p', html: expect.stringContaining("<code>'rule-empty-line-before': [") });

		const table = rule.parts.find((part) => part.kind === 'table');

		expect(table?.kind === 'table' && table.rows.map((row) => row[0])).toEqual([
			'<code>always-multi-line</code>',
			"<code>except: ['first-nested']</code>",
			"<code>ignore: ['after-comment']</code>",
		]);
	});

	it('fails with the file when a page and the config disagree', () => {
		const page = 'stylelintRules:rule-empty-line-before.md';

		failsOnJavascript(
			page,
			(text) => text.replace("ignore: ['after-comment'] }]\n```", "ignore: ['after-comment', 'first-nested'] }]\n```"),
			/rule-empty-line-before\.md: the page sets rule-empty-line-before to .*'first-nested'\] \}\], but index\.mjs sets 'rule-empty-line-before': \['always-multi-line'/,
		);

		failsOnJavascript(
			'stylelintConfig',
			(text) => text.replace("'always-multi-line',", "'always',"),
			/rule-empty-line-before\.md: the page sets rule-empty-line-before to 'rule-empty-line-before': \['always-multi-line'.*, but index\.mjs sets 'rule-empty-line-before': \['always'/,
		);

		failsOnJavascript(
			page,
			(text) => text.replace(/^\| `ignore: \['after-comment'\]` \|.*\n/m, ''),
			/rule-empty-line-before\.md: the options table lists `always-multi-line`, `except: \['first-nested'\]`, but index\.mjs sets .*`ignore: \['after-comment'\]`/,
		);

		failsOnJavascript(
			page,
			(text) => text.replace(/```js\n[^\n]*\n```\n\n/, ''),
			/rule-empty-line-before\.md: the first code fence is not the js fence that shows the entry of the config/,
		);

		failsOnJavascript(page, (text) => text.replace('/* After */', '/* Later */'), /rule-empty-line-before\.md/);
	});

	it('fails with the config when it sets a rule with no page, or a value the build does not read', () => {
		failsOnJavascript(
			'stylelintConfig',
			(text) => text.replace('\t\t],\n\t},', "\t\t],\n\n\t\t'color-no-invalid-hex': [true],\n\t},"),
			/index\.mjs: color-no-invalid-hex is set to a value this build does not read/,
		);

		failsOnJavascript(
			'stylelintConfig',
			(text) => text.replace('\t\t],\n\t},', "\t\t],\n\n\t\t'color-no-invalid-hex': ['always'],\n\t},"),
			/js\/stylelint-config\/index\.mjs: color-no-invalid-hex is set there but has no page/,
		);

		failsOnJavascript(
			'stylelintConfig',
			(text) => text.replace(/\t\t'rule-empty-line-before': \[[\s\S]*?\t\t\],\n\n/, ''),
			/rule-empty-line-before\.md: rule-empty-line-before has a page, but js\/stylelint-config\/index\.mjs does not set it/,
		);

		failsOnJavascript('stylelintConfig', (text) => text.replace('\trules: {', '\tlints: {'), /index\.mjs: there is no "rules: \{" object/);
	});

	it('fails when a core rule of Stylelint takes the name of a rule of JS Stanza, which would select two rules', () => {
		const sources = readJavascript(repositoryRoot);
		const page = sources.stylelintRules.find((source) => source.file.endsWith('/rule-empty-line-before.md'))!;

		page.file = page.file.replace('rule-empty-line-before', 'separate-await-runs');
		page.text = page.text.replaceAll('rule-empty-line-before', 'separate-await-runs');
		sources.stylelintConfig.text = sources.stylelintConfig.text.replace("'rule-empty-line-before'", "'separate-await-runs'");

		expect(() => extractJavascript(sources)).toThrowError(/index\.mjs: separate-await-runs is the name of a rule of JS Stanza too/);
	});
});

/** The facts `py/metadata.json` holds for a key, which a test changes. */
const option = (metadata: MetadataJson, key: string): Record<string, any> => metadata.options[key]!;

/** The entry of a rule in `py/metadata.json`, which a test changes. */
const rule = (metadata: MetadataJson, code: string): Record<string, any> => metadata.rules.find((entry) => entry.code === code)!;

describe('the catalog of Python Stanza', () => {
	it('holds a rule for every page, named by its code, each with an example', () => {
		expect(realPython.rules.map((rule) => `${rule.id}-${rule.title}`).toSorted()).toEqual(pagesIn(pythonSourcePaths.rules).toSorted());

		for (const rule of realPython.rules) {
			expect(rule.id, rule.title).toMatch(/^ZA3\d{3}$/);
			expect(rule.examples.length, rule.id).toBeGreaterThan(0);

			expect(
				rule.examples.every((example) => example.afters.length > 0 === !example.unchanged),
				rule.id,
			).toBe(true);

			expect(rule.pageUrl, rule.id).toMatch(/^https:\/\/github\.com\/Nickelony\/Stanza\/blob\/main\/docs\/python\/rules\/ZA3\d{3}-/);
		}

		expect(realPython.groups).toEqual([...layout, 'Style - Argument names']);

		expect(realPython.rules.filter((rule) => rule.group === 'Layout - Documentation comments and docstrings').map((rule) => rule.id)).toEqual([
			'ZA3905',
			'ZA3801',
			'ZA3802',
		]);
	});

	it('reads the keys of the configuration page that the pickers do not set, with the defaults of the code', () => {
		const options = new Map(realPython.options.map((option) => [option.key, option]));

		expect([...options.keys()]).toEqual([
			'assertion-roots',
			'base-call-gaps',
			'declaration-shapes',
			'exclude',
			'formatter',
			'guard-roots',
			'last-word',
			'max-loose-run-size',
			'named-argument-ignore',
			'named-argument-literals',
			'named-argument-match',
			'named-argument-methods',
			'named-argument-min-arguments',
			'named-argument-sources',
			'receiver-comparison',
			'receiver-roots',
			'region-padding',
			'report-only',
			'return-gaps',
			'source-roots',
			'subscription-roots',
			'suppression-block-padding',
		]);

		expect(options.get('assertion-roots')).toMatchObject({
			kind: 'list',
			defaultValue: 'assert*, expect, pytest.raises, pytest.warns, pytest.deprecated_call',
			global: true,
		});

		expect(options.get('declaration-shapes')).toMatchObject({ kind: 'enum', defaultValue: 'split', choices: ['merge', 'split'] });
		expect(options.get('exclude')).toMatchObject({ kind: 'list', defaultValue: null });
		expect(options.get('guard-roots')?.rules).toEqual(['ZA3012', 'ZA3014', 'ZA3023', 'ZA3024', 'ZA3057', 'ZA3058', 'ZA3062']);

		expect(options.get('return-gaps')).toMatchObject({
			kind: 'enum',
			defaultValue: 'multiline',
			choices: ['multiline', 'multiline-or-unrelated', 'unrelated'],
			rules: ['ZA3013'],
		});

		expect(options.get('formatter')).toMatchObject({
			kind: 'enum',
			defaultValue: 'auto',
			defaultText: '`"auto"`',
			choices: ['auto', 'ruff', 'black', 'none'],
		});

		expect(options.get('max-loose-run-size')).toMatchObject({
			kind: 'number',
			defaultValue: '3',
			min: 0,
			max: 1000,
			rules: ['ZA3052', 'ZA3053'],
		});
	});

	it('reads the keys of the call rules as a number, three words, a closed list and two free lists', () => {
		const options = new Map(realPython.options.map((option) => [option.key, option]));

		expect(options.get('named-argument-min-arguments')).toMatchObject({ kind: 'number', defaultValue: '4', min: 0, max: 1000 });
		expect(options.get('named-argument-match')).toMatchObject({ kind: 'enum', defaultValue: 'allow', choices: ['allow', 'require'] });
		expect(options.get('named-argument-literals')).toMatchObject({ kind: 'enum', defaultValue: 'keywords', choices: ['bool', 'keywords'] });
		expect(options.get('named-argument-methods')).toMatchObject({ kind: 'enum', defaultValue: 'all', choices: ['all', 'private', 'none'] });

		expect(options.get('named-argument-sources')).toMatchObject({
			kind: 'list',
			defaultValue: 'project, stdlib, installed',
			choices: ['project', 'stdlib', 'installed'],
		});

		expect(options.get('named-argument-ignore')).toMatchObject({ kind: 'list', defaultValue: null, choices: [] });
		expect(options.get('source-roots')).toMatchObject({ kind: 'list', defaultValue: null, choices: [] });
	});

	it('reads the call rules at the Stanza level, with the keys their pages name', () => {
		const byId = new Map(realPython.rules.map((rule) => [rule.id, rule]));

		for (const id of ['ZA3501', 'ZA3502']) {
			expect(byId.get(id)).toMatchObject({ level: 'stanza', group: 'Style - Argument names', onByDefault: false });
		}

		expect(byId.get('ZA3501')?.options).toEqual([
			'named-argument-ignore',
			'named-argument-match',
			'named-argument-methods',
			'named-argument-min-arguments',
			'named-argument-sources',
			'source-roots',
		]);

		expect(byId.get('ZA3502')?.options).toEqual([
			'named-argument-ignore',
			'named-argument-literals',
			'named-argument-methods',
			'named-argument-sources',
			'source-roots',
		]);
	});

	it('names the rules that take a key, and the keys a rule takes', () => {
		const byId = new Map(realPython.rules.map((rule) => [rule.id, rule]));

		expect(byId.get('ZA3001')?.options).toEqual([]);
		expect(byId.get('ZA3013')?.options).toEqual(['return-gaps']);
		expect(byId.get('ZA3014')?.options).toEqual(['base-call-gaps', 'guard-roots']);
		expect(byId.get('ZA3005')?.options).toEqual(['assertion-roots']);
		expect(byId.get('ZA3022')?.options).toEqual([]);

		// Its page names the key in the introduction alone.
		expect(byId.get('ZA3404')?.options).toEqual(['suppression-block-padding']);
	});

	it('puts the class docstring at Minimal and member groups and the guard keeper at Stanza', () => {
		const levels = new Map(realPython.rules.map((rule) => [rule.id, rule.level]));

		expect(levels.get('ZA3802')).toBe('minimal');
		expect(levels.get('ZA3017')).toBe('stanza');
		expect(levels.get('ZA3058')).toBe('stanza');
	});

	it('lists the rules no level enables as opt-in, which the tool does not apply by default', () => {
		const optIn = realPython.rules.filter((rule) => rule.level === 'opt-in');

		expect(optIn.map((rule) => rule.id)).toEqual([
			'ZA3023',
			'ZA3024',
			'ZA3010',
			'ZA3055',
			'ZA3056',
			'ZA3057',
			'ZA3059',
			'ZA3060',
			'ZA3061',
			'ZA3062',
			'ZA3063',
			'ZA3064',
			'ZA3112',
			'ZA3142',
			'ZA3152',
			'ZA3162',
			'ZA3201',
			'ZA3801',
		]);

		expect(optIn.every((rule) => !rule.onByDefault && rule.tierText === 'Level: opt-in')).toBe(true);
	});

	it('reads a pair from every row of the pair table of the rule map, and the opposite from the modules', () => {
		expect(realPython.pairs).toEqual([
			{ first: 'ZA3201', second: 'ZA3202', defaultHalf: 'ZA3202', ownerWhenBothEnabled: 'ZA3202' },
			{ first: 'ZA3801', second: 'ZA3905', defaultHalf: 'ZA3905', ownerWhenBothEnabled: 'ZA3905' },
			{ first: 'ZA3111', second: 'ZA3112', defaultHalf: 'ZA3111', ownerWhenBothEnabled: 'ZA3112' },
			{ first: 'ZA3141', second: 'ZA3142', defaultHalf: 'ZA3141', ownerWhenBothEnabled: 'ZA3142' },
			{ first: 'ZA3151', second: 'ZA3152', defaultHalf: 'ZA3151', ownerWhenBothEnabled: 'ZA3152' },
			{ first: 'ZA3161', second: 'ZA3162', defaultHalf: 'ZA3161', ownerWhenBothEnabled: 'ZA3162' },
		]);

		const opposites = realPython.rules.filter((rule) => rule.opposite !== undefined).map((rule) => `${rule.id}>${rule.opposite}`);

		expect(opposites.toSorted()).toEqual([
			'ZA3111>ZA3112',
			'ZA3112>ZA3111',
			'ZA3141>ZA3142',
			'ZA3142>ZA3141',
			'ZA3151>ZA3152',
			'ZA3152>ZA3151',
			'ZA3161>ZA3162',
			'ZA3162>ZA3161',
			'ZA3201>ZA3202',
			'ZA3202>ZA3201',
			'ZA3801>ZA3905',
			'ZA3905>ZA3801',
		]);

		expect(realPython.rules.find((rule) => rule.id === 'ZA3001')?.opposite).toBeUndefined();
	});

	it('shows the examples whose labels are comments of Python', () => {
		const header = realPython.rules.find((rule) => rule.id === 'ZA3022')!;

		expect(header.examples[0]?.before.code).toContain('#!/usr/bin/env python');
		expect(header.examples[0]?.afters).toHaveLength(1);
	});

	it('fails with the file when a source disagrees with the others', () => {
		failsOnPythonMetadata(
			(metadata) => (rule(metadata, 'ZA3012').level = 'recommended'),
			/ZA3012 is recommended in py\/metadata\.json, but its page says stanza/,
		);

		failsOnPythonMetadata((metadata) => (metadata.keys = metadata.keys.filter((key) => key !== 'guard-roots')), /Keys table lists guard-roots/);

		failsOnPythonMetadata(
			(metadata) => metadata.keys.push('new-key'),
			/py\/metadata\.json accepts the key new-key, which the Keys table does not list/,
		);

		failsOnPythonMetadata(
			(metadata) => (option(metadata, 'max-loose-run-size').default = 4),
			/metadata\.json: the default of max-loose-run-size differs/,
		);

		failsOnPythonMetadata((metadata) => (option(metadata, 'assertion-roots').default = ['assert*', 'verify']), /metadata\.json: .*assertion-roots/);

		failsOnPython(
			'configuration',
			(text) => text.replace('| `max-loose-run-size` | `3` |', '| `max-loose-run-size` | `yes` |'),
			/docs\/python\/Configuration\.md: the default `yes` is none of true, false, a whole number, a list of strings and a quoted word/,
		);

		failsOnPythonMetadata(
			(metadata) => option(metadata, 'formatter').choices.splice(3, 0, 'yapf'),
			/Configuration\.md: the effect of formatter names auto, ruff, black, none, but .*metadata\.json accepts auto, ruff, black, yapf, none/,
		);

		failsOnPythonMetadata(
			(metadata) => option(metadata, 'formatter').choices.splice(2, 1),
			/Configuration\.md: the effect of formatter names auto, ruff, black, none, but .*metadata\.json accepts auto, ruff, none/,
		);

		failsOnPythonMetadata((metadata) => (option(metadata, 'formatter').default = 'black'), /metadata\.json: the default of formatter differs/);

		failsOnPythonMetadata(
			(metadata) => (option(metadata, 'formatter').default = 'yapf'),
			/metadata\.json: the default of formatter "yapf" is none of the values auto, ruff, black, none/,
		);

		failsOnPython(
			'configuration',
			(text) => text.replace('| `formatter` | `"auto"` |', '| `formatter` | `"stanza"` |'),
			/Configuration\.md: the default of formatter is not one of the values/,
		);

		failsOnPython('rules:ZA3013-separate-jump-statements.md', (text) => text.replace('# Before', '# Earlier'), /ZA3013-separate-jump-statements\.md/);
	});

	it('fails with the file when the words of a key in the code and on the page differ', () => {
		failsOnPythonMetadata(
			(metadata) => (option(metadata, 'named-argument-match').default = 'deny'),
			/metadata\.json: the default of named-argument-match "deny" is none of the values allow, require/,
		);

		failsOnPythonMetadata(
			(metadata) => (option(metadata, 'named-argument-methods').default = 'none'),
			/metadata\.json: the default of named-argument-methods differs from the one .*Configuration\.md gives/,
		);

		failsOnPythonMetadata(
			(metadata) => option(metadata, 'named-argument-match').choices.pop(),
			/Configuration\.md: the effect of named-argument-match names allow, require, but .*metadata\.json accepts allow$/,
		);

		failsOnPythonMetadata(
			(metadata) => option(metadata, 'named-argument-methods').choices.push('public'),
			/Configuration\.md: the effect of named-argument-methods names all, private, none, but .*metadata\.json accepts all, private, none, public/,
		);

		failsOnPython(
			'configuration',
			(text) => text.replace('| `named-argument-match` | `"allow"` |', '| `named-argument-match` | `"deny"` |'),
			/Configuration\.md: the default of named-argument-match is not one of the values/,
		);

		failsOnPython(
			'configuration',
			(text) => text.replace('`allow` or `require`.', '`allow`, `require` or `deny`.'),
			/Configuration\.md: the effect of named-argument-match names allow, require, deny, but .*metadata\.json accepts allow, require/,
		);
	});

	it('fails with the file when the sources of a list in the code and on the page differ', () => {
		failsOnPythonMetadata(
			(metadata) => option(metadata, 'named-argument-sources').choices.push('vendored'),
			/Configuration\.md: the effect of named-argument-sources names project, stdlib, installed, but .*metadata\.json accepts project, stdlib, installed, vendored/,
		);

		failsOnPython(
			'configuration',
			(text) => text.replace('| `["project", "stdlib", "installed"]` |', '| `["project", "vendored"]` |'),
			/Configuration\.md: the default of named-argument-sources names vendored, which .*metadata\.json does not accept/,
		);

		failsOnPythonMetadata(
			(metadata) => (option(metadata, 'named-argument-sources').default = ['project']),
			/metadata\.json: the default of named-argument-sources differs/,
		);
	});

	it('fails with the file when the bounds of a number differ between the page and the code', () => {
		failsOnPythonMetadata(
			(metadata) => (option(metadata, 'named-argument-min-arguments').max = 2000),
			/Configuration\.md: the effect of named-argument-min-arguments says from 0 to 1000, but the code checks it from 0 to 2000/,
		);

		failsOnPythonMetadata(
			(metadata) => (option(metadata, 'named-argument-min-arguments').min = 1),
			/Configuration\.md: the effect of named-argument-min-arguments says from 0 to 1000, but the code checks it from 1 to 1000/,
		);

		failsOnPythonMetadata(
			(metadata) => (option(metadata, 'named-argument-min-arguments').default = 5),
			/metadata\.json: the default of named-argument-min-arguments differs/,
		);
	});

	it('fails with the file when the pair table and the metadata describe other pairs', () => {
		const row =
			'| [`ZA3111`](../../docs/python/rules/ZA3111-separate-multi-line-cases.md) and [`ZA3112`](../../docs/python/rules/ZA3112-keep-multi-line-cases-together.md) | `ZA3111` | `ZA3112` |';

		const swapped = row.replace('| `ZA3111` | `ZA3112` |', '| `ZA3112` | `ZA3112` |');

		failsOnPython(
			'ruleMap',
			(text) => text.replace(row, swapped),
			/Rule-map\.md: the default half of ZA3111 and ZA3112 is ZA3112, but ZA3111 is in a level/,
		);

		failsOnPython(
			'ruleMap',
			(text) => text.replace(row, row.replace('| `ZA3112` |', '| `ZA3111` |')),
			/Rule-map\.md: ZA3111 and ZA3112 are owned by ZA3111 when both are enabled, but ZA3112 removes the blank line/,
		);

		failsOnPython(
			'ruleMap',
			(text) => text.replace(/^\| The blank line between two `case` clauses.*\n/m, ''),
			/Rule-map\.md: ZA3111 names the opposite ZA3112 in py\/metadata\.json, but the pair table has no row for it/,
		);

		failsOnPythonMetadata(
			(metadata) => (rule(metadata, 'ZA3112').opposite = 'ZA3001'),
			/Rule-map\.md: the pair table pairs ZA3112 with ZA3111, but py\/metadata\.json names ZA3001/,
		);

		failsOnPythonMetadata(
			(metadata) => (rule(metadata, 'ZA3201').opposite = null),
			/Rule-map\.md: the pair table pairs ZA3201 with ZA3202, but py\/metadata\.json names no opposite/,
		);

		failsOnPythonMetadata(
			(metadata) => (rule(metadata, 'ZA3202').role = 'separate'),
			/Rule-map\.md: ZA3201 and ZA3202 are owned by ZA3202 when both are enabled, but no half removes the blank line/,
		);
	});

	it('fails with the file when a page has a rule that the metadata lacks, or the metadata a rule that has no page', () => {
		failsOnPythonMetadata(
			(metadata) => (metadata.rules = metadata.rules.filter((entry) => entry.code !== 'ZA3012')),
			/ZA3012 has a page but py\/metadata\.json does not list it/,
		);

		failsOnPythonMetadata(
			(metadata) =>
				metadata.rules.push({ code: 'ZA3999', name: 'new-rule', level: 'stanza', opposite: null, role: 'separate', formatter_undoes: false }),

			/ZA3999 is listed in py\/metadata\.json but has no row in the rule table/,
		);
	});

	it('fails with the file when py/metadata.json is not the file the build reads', () => {
		failsOnPython('metadata', () => '{', /^py\/metadata\.json: is not JSON/);
		failsOnPython('metadata', () => '[]', /^py\/metadata\.json: the file is not an object/);

		failsOnPythonMetadata((metadata) => (metadata.format = 2), /^py\/metadata\.json: has format 2, but this build reads format 1/);
		failsOnPythonMetadata((metadata) => delete (metadata as Partial<MetadataJson>).keys, /^py\/metadata\.json: keys is not a list of strings/);

		failsOnPythonMetadata(
			(metadata) => (option(metadata, 'max-loose-run-size').max = '1000'),
			/^py\/metadata\.json: options.max-loose-run-size\.max is not a whole number/,
		);

		failsOnPythonMetadata(
			(metadata) => delete option(metadata, 'formatter').choices,
			/^py\/metadata\.json: options.formatter\.choices is not a list of strings/,
		);

		failsOnPythonMetadata(
			(metadata) => (option(metadata, 'formatter').kind = 'enum'),
			/^py\/metadata\.json: options.formatter\.kind is enum, which is none of number, word, words, list/,
		);

		failsOnPythonMetadata(
			(metadata) => (metadata.options['unlisted-key'] = { kind: 'list', default: [] }),
			/^py\/metadata\.json: options.unlisted-key describes a key that keys does not list/,
		);

		failsOnPythonMetadata((metadata) => delete rule(metadata, 'ZA3020').formatter_undoes, /formatter_undoes is not a boolean/);
		failsOnPythonMetadata((metadata) => delete rule(metadata, 'ZA3012').name, /^py\/metadata\.json: rules\[\d+\].name is not a string/);
		failsOnPythonMetadata((metadata) => (rule(metadata, 'ZA3012').opposite = 3), /^py\/metadata\.json: rules\[\d+\].opposite is not a string/);
	});

	it('names the configuration page when a Keys cell holds Markdown the renderer refuses', () => {
		failsOnPython(
			'configuration',
			(text) => text.replace('The most statements', 'The __most__ statements'),
			/docs\/python\/Configuration\.md: .*bold with underscores/,
		);
	});

	it('names the configuration page when a row of the Keys table has another number of cells than its header', () => {
		failsOnPython(
			'configuration',
			(text) => text.replace('| `max-loose-run-size` | `3` |', '| `max-loose-run-size` | `3` | extra | cells |'),
			/docs\/python\/Configuration\.md: .*another number of cells/,
		);
	});

	it('names the page of a rule whose metadata gives it another name', () => {
		failsOnPythonMetadata(
			(metadata) => (rule(metadata, 'ZA3012').name = 'guard-clauses'),
			/^docs\/python\/rules\/ZA3012-separate-guard-clauses\.md: ZA3012 is named guard-clauses/,
		);
	});
});

describe('a relative link of a guide page', () => {
	it('is resolved in the text and left alone in a code fence and a code span', () => {
		const page = [
			'See [the quirks](../../../js/eslint-plugin/docs/Quirks.md#gaps) and `items[i](event)`.',
			'',
			'```ts',
			'handlers[i](event);',
			'```',
			'',
			'After [it](Other.md).',
		].join('\n');

		const lines = resolveLinks('docs/js/rules/a.md', page).split('\n');

		expect(lines[0]).toBe(
			'See [the quirks](https://github.com/Nickelony/Stanza/blob/main/js/eslint-plugin/docs/Quirks.md#gaps) and `items[i](event)`.',
		);

		expect(lines[3]).toBe('handlers[i](event);');
		expect(lines[6]).toBe('After [it](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/Other.md).');
	});

	it('keeps a call in an example as the page writes it', () => {
		const sources = readJavascript(repositoryRoot);
		const page = sources.rules.find((source) => source.file.endsWith('/separate-guard-clauses.md'))!;

		page.text = page.text.replace('// Before\n', '// Before\nhandlers[i](event);\n');

		const rule = extractJavascript(sources).rules.find((candidate) => candidate.id === 'separate-guard-clauses')!;

		expect(rule.examples[0]!.before.code).toContain('handlers[i](event);');
	});
});

describe('a code fence of a guide page', () => {
	it('fails the build under a section that nothing reads', () => {
		failsOnJavascript(
			'rules:separate-guard-clauses.md',
			(text) => `${text.trimEnd()}\n\n## Notes\n\nA sentence.\n\n\`\`\`ts\nconst a = 1;\n\`\`\`\n`,
			/separate-guard-clauses\.md: the code fence under "## Notes"/,
		);
	});
});
