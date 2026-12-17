import { describe, expect, it } from 'vitest';

import { extractStanza, readStanza } from '../../../build/readers/stanza.ts';
import { blobUrl } from '../../../src/address/links.ts';
import { repositoryRoot } from '../../fixtures.ts';

describe.each(['rust', 'lua'] as const)('the %s catalog', (language) => {
	const sources = readStanza(repositoryRoot, language);
	const catalog = extractStanza(sources);
	const formatter = language === 'rust' ? 'rustfmt' : 'stylua';

	it('keeps the families of the map that have rules in this language, in heading order', () => {
		expect(catalog.groups).toEqual([
			'Layout - Blank lines',
			'Layout - Runs',
			'Layout - Imports and headers',
			'Layout - Keepers',
			'Layout - List elements',
			'Layout - Clauses and blocks',
			'Layout - Directives',
			...(language === 'rust' ? ['Layout - Attributes and decorators'] : []),
			'Layout - Documentation comments and docstrings',
		]);

		const byName = new Map(catalog.rules.map((rule) => [rule.id, rule]));

		expect(byName.get('separate-import-section')).toMatchObject({
			group: 'Layout - Imports and headers',
			level: language === 'rust' ? 'stanza' : 'recommended',
		});

		expect(byName.get(language === 'rust' ? 'keep-doc-comment-with-item' : 'keep-doc-comment-with-declaration')?.group).toBe(
			'Layout - Documentation comments and docstrings',
		);

		const native = language === 'rust' ? 'separate-multi-line-tail-expressions' : 'separate-multi-line-arguments';
		expect(byName.get(native)).toMatchObject({ group: language === 'rust' ? 'Layout - Blank lines' : 'Layout - List elements', level: 'opt-in' });
	});

	it('reads every page once, with its examples and local links', () => {
		expect(catalog.rules.map((rule) => rule.id).toSorted()).toEqual(sources.rules.map((page) => page.file.split('/').at(-1)!.slice(0, -3)));

		for (const rule of catalog.rules) {
			expect(rule.pageUrl).toBe(`${blobUrl}/docs/${language}/rules/${rule.id}.md`);
			expect(rule.onByDefault).toBe(['minimal', 'recommended'].includes(rule.level));
			expect(rule.examples[0]?.before.lang).toBe(language);
			expect(rule.summary).not.toMatch(/`|<code>/);
		}

		const receiver = catalog.rules.find((rule) => rule.id === 'separate-receiver-groups')!;

		expect(receiver.options).toEqual(['receiver-comparison', 'receiver-roots']);
		expect(receiver.examples[0]?.before.code).toContain(language === 'rust' ? 'item.' : 'item:');
		expect(JSON.stringify(receiver.parts)).toContain('keep-receiver-groups-together.md');
	});

	it('rejects missing and duplicate rows, broken links and a level that disagrees with the page', () => {
		const extract = (text: string) => extractStanza({ ...sources, ruleMap: { ...sources.ruleMap, text } });
		const { text } = sources.ruleMap;
		const row = /^\| `separate-guard-clauses`.*\r?\n/m;

		expect(() => extract(text.replace(row, ''))).toThrow(/separate-guard-clauses has a page but no row/);
		expect(() => extract(text.replace(row, '$&$&'))).toThrow(/separate-guard-clauses appears twice/);
		expect(() => extract(text.replace(`docs/${language}/rules/separate-guard-clauses.md`, 'wrong.md'))).toThrow(/invalid .* rule link/);
		expect(() => extract(text.replace('stanza in Rust, recommended in Lua', 'minimal'))).toThrow(/map gives separate-import-section/);
		expect(() => extract(text.replace('| `separate-guard-clauses` |', '| `wrong-name` |'))).toThrow(/no matching rule/);
	});

	it('checks the shared keys and reads the formatter of its own tool', () => {
		expect(catalog.options.map((option) => option.key)).toEqual([
			'exclude',
			'formatter',
			'receiver-comparison',
			'receiver-roots',
			'region-padding',
			'return-gaps',
		]);

		expect(catalog.options.find((option) => option.key === 'formatter')).toMatchObject({
			choices: ['auto', formatter, 'none'],
			defaultValue: 'auto',
			pageUrl: `${blobUrl}/docs/${language}/Configuration.md#keys`,
		});

		expect(catalog.options.find((option) => option.key === 'region-padding')).toMatchObject({
			choices: ['padded', 'tight'],
			defaultValue: 'padded',
			rules: ['separate-region-markers'],
		});

		expect(catalog.options.find((option) => option.key === 'return-gaps')).toMatchObject({
			choices: ['multiline', 'multiline-or-unrelated', 'unrelated'],
			defaultValue: 'multiline',
			rules: ['separate-jump-statements'],
		});
	});

	it('links a shared key to the local rule and the shared configuration to Rust', () => {
		const description = (key: string) => catalog.options.find((option) => option.key === key)!.descriptionHtml;

		expect(description('region-padding')).toContain(`href="${blobUrl}/docs/${language}/rules/separate-region-markers.md#options"`);
		expect(description('region-padding')).toContain('data-select="separate-region-markers"');
		expect(description('receiver-roots')).toContain(`href="${blobUrl}/docs/rust/Configuration.md#receiver-groups"`);
	});

	it.each([
		['"format": 1', '"format": 2', /format 2/],
		['"default-level": "recommended"', '"default-level": "minimal"', /default level/],
		['"minimal"', '"unknown"', /levels/],
		['"table":', '"other":', /table/],
		['"role": "keep"', '"role": "other"', /unknown role/],
		['"collapse-extra-blank-lines"', '"absent"', /no page/],
		['"collapse-extra-blank-lines"', '"remove-block-padding"', /twice/],
		['"level": "minimal"', '"level": "stanza"', /page says minimal/],
		['"opposite": null', '"opposite": "other"', /opposite/],
		['"multiline-or-unrelated"', '"other"', /effect of return-gaps/],
		['"default": "root"', '"default": "path"', /default of receiver-comparison/],
		['"receiver-roots": {', '"bad": {', /does not list/],
		['"exclude",', '', /missing key/],
		[`"${formatter}"`, '"other"', /effect of formatter/],
	] as const)('rejects drift in metadata at %s', (part, replacement, message) => {
		const metadata = { ...sources.metadata, text: sources.metadata.text.replace(part, replacement) };
		expect(() => extractStanza({ ...sources, metadata })).toThrow(message);
	});

	it('fails on a page missing from either side and on a wrong default', () => {
		expect(() => extractStanza({ ...sources, rules: sources.rules.slice(1) })).toThrow(/no page/);
		const metadata = { ...sources.metadata, text: sources.metadata.text.replace(/\{\s+"level": "minimal"[^}]+\},/, '') };
		expect(() => extractStanza({ ...sources, metadata })).toThrow(/has a page but no row/);
		const configuration = { ...sources.configuration, text: sources.configuration.text.replace('`"recommended"`', '`"minimal"`') };
		expect(() => extractStanza({ ...sources, configuration })).toThrow(/Configuration.md: the level/);
	});
});

it('rejects two Lua links swapped between families at the same level', () => {
	const sources = readStanza(repositoryRoot, 'lua');
	const link = (name: string) => `[\`${name}\`](../../docs/lua/rules/${name}.md)`;
	const first = link('remove-empty-regions');
	const second = link('keep-single-line-elements-together');
	const text = sources.ruleMap.text.replace(first, 'SWAP').replace(second, first).replace('SWAP', second);

	expect(() => extractStanza({ ...sources, ruleMap: { ...sources.ruleMap, text } })).toThrow(
		/expected the lua rule keep-single-line-elements-together/,
	);
});

it('rejects the Lua doc comment rule under the Rust attribute rule', () => {
	const sources = readStanza(repositoryRoot, 'lua');
	const link = '[`keep-doc-comment-with-declaration`](../../docs/lua/rules/keep-doc-comment-with-declaration.md)';

	const text = sources.ruleMap.text
		.replace(link, 'None')
		.replace('keep-attribute-with-item.md) | None |', `keep-attribute-with-item.md) | ${link} |`);

	expect(() => extractStanza({ ...sources, ruleMap: { ...sources.ruleMap, text } })).toThrow(/expected the lua rule keep-attribute-with-item/);
});
