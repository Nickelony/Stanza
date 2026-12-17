import { readFileSync } from 'node:fs';
import { join } from 'node:path';

import { describe, expect, it } from 'vitest';

import { catalogReaders } from '../../build/catalogs.ts';
import { asParsed, mapStrings } from '../../build/plugin.ts';
import { highlightCatalog } from '../../build/render/highlight.ts';
import { languages } from '../../src/languages/index.ts';
import { hasEditorConfigTools, hasLevels, hasStylelintConfig, type LanguageId } from '../../src/languages/language.ts';
import { pages } from '../../src/languages/pages.ts';
import { emptyConfig } from '../../src/state/config.ts';
import type { Level } from '../../src/state/levels.ts';
import { isStylelintRule, type SourceCatalog } from '../../src/state/model.ts';
import { compactHtml } from '../../src/util/compact.ts';
import { realCatalog, realJavascript, realMarkup, realPython, repositoryRoot } from '../fixtures.ts';

const catalogs: Record<LanguageId, SourceCatalog> = {
	csharp: realCatalog,
	markup: realMarkup,
	js: realJavascript,
	python: realPython,
	rust: catalogReaders.rust.read(repositoryRoot),
	lua: catalogReaders.lua.read(repositoryRoot),
};

describe('the descriptor of a language', () => {
	it.each(languages.map((language) => [language.id, language] as const))('is consistent for %s', (_id, language) => {
		expect(language.ruleSettings).toContain('none');
		expect(language.ruleSettings.every((setting) => language.severityLabels[setting] !== undefined)).toBe(true);
		expect(language.severities.length === 0 || language.severities.includes(language.defaultSeverity)).toBe(true);
		expect(language.outputs.filter((block) => block.tools).length).toBeLessThanOrEqual(1);

		// The checkbox of a block sits in the bar of the block above it, so the first block is always written.
		expect(language.outputs[0]?.toggle).toBeUndefined();
	});

	it('offers the stylelint.config.mjs on the JS page alone, as a block that its checkbox adds under the eslint.config.mjs', () => {
		expect(languages.filter(hasStylelintConfig).map((language) => language.id)).toEqual(['js']);

		expect(languages.find((language) => language.id === 'js')!.outputs.map((block) => [block.title, block.toggle?.field ?? null])).toEqual([
			['eslint.config.mjs', null],
			['stylelint.config.mjs', 'stylelintConfig'],
		]);
	});

	it('offers the import, the conflict list and the file choices on the C# page and the Markup page alone', () => {
		expect(languages.filter(hasEditorConfigTools).map((language) => language.id)).toEqual(['csharp', 'markup']);
	});

	it('names each language once, and each page by its own path', () => {
		expect(new Set(languages.map((language) => language.id)).size).toBe(languages.length);
		expect(pages.map((page) => page.id)).toEqual(languages.map((language) => language.id));
		expect(new Set(pages.map((page) => page.path)).size).toBe(pages.length);
		expect(pages.every((page) => page.path === '' || /^[a-z]+[/]$/.test(page.path))).toBe(true);
		expect(Object.keys(catalogReaders).toSorted()).toEqual(languages.map((language) => language.id).toSorted());
	});

	it.each(languages.map((language) => [language.id, language] as const))('writes text for every output of %s', async (id, language) => {
		const { catalog } = await highlightCatalog(catalogs[id], id);
		const config = emptyConfig(language.defaultSeverity);

		for (const block of language.outputs) {
			const text = block.write(catalog, config);
			expect(text.length > 0 || block.empty !== null, block.title).toBe(true);
		}
	});

	it.each(languages.map((language) => [language.id] as const))('reads the same catalog for %s as the tests do', (id) => {
		expect(catalogReaders[id].read(repositoryRoot)).toEqual(catalogs[id]);
	});
});

describe('the descriptor of the Markup page', () => {
	const byId = (id: LanguageId) => languages.find((language) => language.id === id)!;

	it('has no level, no severity picker and no formatter, and writes the .editorconfig alone', () => {
		expect(languages.filter(hasLevels).map((language) => language.id)).toEqual(['csharp', 'js', 'python', 'rust', 'lua']);

		const markup = byId('markup');

		expect(markup.severities).toEqual([]);
		expect(markup.formatterPicker).toBe(false);
		expect(markup.outputs.map((block) => block.title)).toEqual(['.editorconfig']);
		expect(markup.ruleSettings).toEqual(byId('csharp').ruleSettings);
		expect(markup.everySettingHint).toBeTruthy();
	});

	it('shares the .editorconfig block of the C# page, so both write and import the same file', () => {
		expect(byId('markup').outputs[0]).toBe(byId('csharp').outputs[1]);
	});

	it('sits second in the header, after C#, and answers its own address', () => {
		expect(pages.map((page) => page.id)).toEqual(['csharp', 'markup', 'js', 'python', 'rust', 'lua']);
		expect(pages[1]).toMatchObject({ name: 'Markup', path: 'markup/' });
	});

	it('points each of the two pages at the other, and nowhere else', () => {
		expect(byId('csharp').elsewhere?.id).toBe('markup');
		expect(byId('markup').elsewhere?.id).toBe('csharp');
		expect(byId('js').elsewhere).toBeNull();
		expect(byId('python').elsewhere).toBeNull();
	});

	it('names in its note the rules and the key that its catalog sends to the other page', () => {
		const { rules, options } = realCatalog.elsewhere!;

		expect(byId('csharp').elsewhere!.lead).toContain(`${rules[0]} to ${rules.at(-1)}`);
		expect(options.length).toBeGreaterThan(0);
		expect(byId('markup').elsewhere!.lead).toContain(realMarkup.elsewhere!.options[0]);
	});

	it('is the only page whose catalog holds the rules without a level', () => {
		expect(realMarkup.rules.every((rule) => rule.level === 'no-level')).toBe(true);
		expect(realCatalog.rules.some((rule) => rule.level === 'no-level')).toBe(false);
		expect(realJavascript.rules.some((rule) => rule.level === 'no-level')).toBe(false);
		expect(realPython.rules.some((rule) => rule.level === 'no-level')).toBe(false);
	});
});

/**
 * The words of a level hint that name each rule a level enables, by the rule's name.
 * A rule of a level fails the tests below until it has a row here.
 * The row's words must be whole words of its own level's hint and of no other level's hint, so a rule that moves to another level fails too.
 */
const sharedHints = {
	'separate-file-header': 'file header',
	'separate-import-section': 'imports',
	'separate-region-markers': 'region markers',
	'collapse-extra-blank-lines': 'extra blank lines',
	'remove-block-padding': 'block padding',
	'keep-single-line-elements-together': 'single-line elements',
	'remove-empty-regions': 'empty regions',
	'separate-multi-line-constructs': 'multi-line constructs',
	'separate-documented-siblings': 'documented siblings',
	'separate-declaration-runs': 'declarations',
	'separate-invocation-runs': 'calls',
	'separate-assertion-runs': 'assertions',
	'separate-commented-siblings': 'commented siblings',
	'name-closing-region-marker': 'closing region names',
	'separate-guard-clauses': 'guards',
	'separate-jump-statements': 'jumps',
	'separate-assignment-runs': 'assignments',
	'separate-local-function-runs': 'local functions',
	'keep-two-units-together': 'two-unit bodies',
	'gather-loose-statements': 'loose runs',
};

type GuideId = 'js' | 'python' | 'rust' | 'lua';

const hintWords: Record<GuideId, Record<string, string>> = {
	rust: {
		...sharedHints,
		'keep-doc-comment-with-item': 'doc comments',
		'keep-attribute-with-item': 'attributes',
		'keep-single-line-match-arms-together': 'single-line match arms',
		'separate-multi-line-elements': 'multi-line elements',
		'separate-multi-line-fields-and-variants': 'fields, variants',
		'separate-multi-line-match-arms': 'variants and match arms',
		'separate-item-groups': 'item groups',
		'separate-import-groups': 'import groups',
		'separate-visibility-groups': 'visibility groups',
		'separate-documented-fields-and-variants': 'documented fields and variants',
		'separate-await-runs': 'awaits',
		'gather-loose-members': 'loose runs',
	},

	lua: {
		...sharedHints,
		'keep-doc-comment-with-declaration': 'doc comments',
		'separate-multi-line-table-fields': 'multi-line table fields',
		'separate-suppression-blocks': 'suppression blocks',
		'remove-suppression-block-padding': 'suppression blocks',
	},

	js: {
		'separate-directives': 'directives',
		'separate-file-header': 'file header',
		'separate-import-section': 'imports',
		'separate-region-markers': 'region markers',
		'remove-empty-regions': 'empty regions',
		'separate-suppression-blocks': 'suppression blocks',
		'remove-suppression-block-padding': 'suppression blocks',
		'name-closing-region-marker': 'closing region marker',
		'keep-single-line-object-members-together': 'single-line list elements',
		'keep-single-line-array-elements-together': 'single-line list elements',
		'keep-single-line-enum-members-together': 'single-line list elements',
		'keep-single-line-arguments-together': 'single-line list elements',
		'keep-single-line-parameters-together': 'single-line list elements',
		'keep-single-line-switch-cases-together': 'single-line switch cases',
		'keep-stacked-case-labels-together': 'stacked case labels',
		'keep-jsdoc-block-with-declaration': 'JSDoc block',
		'keep-single-line-declarators-together': 'single-line declarators',
		'keep-decorator-with-declaration': 'decorator',
		'collapse-extra-blank-lines': 'extra blank lines',
		'separate-multi-line-constructs': 'multi-line',
		'separate-multi-line-switch-cases': 'multi-line switch cases',
		'separate-declaration-runs': 'runs',
		'separate-invocation-runs': 'runs',
		'separate-assertion-runs': 'runs',
		'separate-member-groups': 'members',
		'separate-test-blocks': 'tests',
		'separate-documented-siblings': 'documented siblings',
		'keep-two-units-together': 'two-unit',
		'separate-import-groups': 'import group',
		'separate-await-runs': 'await',
		'separate-yield-runs': 'yield',
		'separate-assignment-runs': 'assignment',
		'separate-guard-clauses': 'guard',
		'separate-base-call': 'base call',
		'separate-jump-statements': 'jump',
		'separate-commented-siblings': 'commented siblings',
		'separate-commented-jsx-children': 'commented siblings',
		'separate-modifier-groups': 'modifier',
		'separate-multi-line-object-members': 'multi-line list elements',
		'separate-multi-line-array-elements': 'multi-line list elements',
		'separate-multi-line-enum-members': 'multi-line list elements',
		'separate-multi-line-arguments': 'multi-line list elements',
		'separate-multi-line-parameters': 'multi-line list elements',
		'separate-multi-line-declarators': 'multi-line declarators',
		'separate-multi-line-jsx-children': 'JSX children',
		'keep-single-line-jsx-children-together': 'JSX children',
		'gather-loose-statements': 'gather loose runs',
		'gather-loose-members': 'gather loose runs',
	},

	python: {
		'separate-file-header': 'file header',
		'separate-import-section': 'imports',
		'separate-region-markers': 'region markers',
		'remove-empty-regions': 'empty regions',
		'separate-suppression-blocks': 'suppression blocks',
		'remove-suppression-block-padding': 'suppression blocks',
		'name-closing-region-marker': 'closing region marker',
		'keep-guard-with-binding': 'guard with its binding',
		'keep-single-line-cases-together': 'single-line case clauses',
		'keep-clause-keywords-adjacent': 'before a clause keyword',
		'remove-block-padding': 'below a block header',
		'separate-class-docstring': 'below a class docstring',
		'keep-docstring-with-body': 'function docstring',
		'collapse-extra-blank-lines': 'blank-line cap',
		'keep-decorator-with-definition': 'below a decorator',
		'keep-single-line-collection-elements-together': 'list elements',
		'keep-single-line-arguments-together': 'list elements',
		'keep-single-line-parameters-together': 'list elements',
		'separate-import-groups': 'import group',
		'separate-multi-line-collection-elements': 'separating element',
		'separate-multi-line-arguments': 'separating element',
		'separate-multi-line-parameters': 'separating element',
		'separate-multi-line-constructs': 'multi-line constructs',
		'separate-multi-line-cases': 'multi-line case clauses',
		'separate-declaration-runs': 'runs',
		'separate-invocation-runs': 'runs',
		'separate-assertion-runs': 'runs',
		'separate-member-groups': 'members',
		'keep-two-units-together': 'two-unit',
		'separate-same-type-declaration-runs': 'type',
		'separate-await-runs': 'await',
		'separate-yield-runs': 'yield',
		'separate-subscription-runs': 'subscription',
		'separate-assignment-runs': 'assignment',
		'separate-guard-clauses': 'guard',
		'separate-jump-statements': 'jump',
		'separate-base-call': 'base call',
		'separate-commented-siblings': 'comment',
		'gather-loose-statements': 'gather loose runs',
		'gather-loose-members': 'gather loose runs',
		'name-call-arguments': 'name call arguments',
		'name-literal-arguments': 'name call arguments',
	},
};

/**
 * The rules that the level hints leave out on purpose: the core rules of Stylelint that the JS page lists,
 * which follow no level of JS Stanza, so no hint names them, and which Stylelint names, so no C# title does.
 */
const outsideTheLevels: Record<'js' | 'python', string[]> = {
	js: ['at-rule-empty-line-before', 'rule-empty-line-before', 'declaration-empty-line-before'],
	python: [],
};

describe('the level hints of the guide pages', () => {
	const levels: readonly Level[] = ['minimal', 'recommended', 'stanza'];

	// A Python rule has a code, so its name is in the title.
	const named = (id: GuideId) =>
		catalogs[id].rules
			.filter((rule) => (levels as readonly string[]).includes(rule.level))
			.map((rule) => ({ name: id === 'python' ? rule.title : rule.id, level: rule.level as Level }));

	// The levels are additive, so the words of a rule name its own level and no other.
	const expectEachAtItsLevel = (id: GuideId, summaries: Record<Level, string>) => {
		for (const { name, level } of named(id)) {
			const words = new RegExp(`\\b${hintWords[id][name] ?? `no hint words for ${name}`}\\b`);

			expect(summaries[level], `${name} at ${level}`).toMatch(words);

			for (const other of levels.filter((each) => each !== level)) {
				expect(summaries[other], `${name} also at ${other}`).not.toMatch(words);
			}
		}
	};

	it.each([['js'], ['python'], ['rust'], ['lua']] as const)('name in the hint of each level of %s the rules that level adds, and no others', (id) => {
		expectEachAtItsLevel(id, languages.find((language) => language.id === id)!.levelHints!);
	});

	// The Presets table of a readme states the levels again, so the same words guard its rows.
	it.each([
		['js', 'js/eslint-plugin/README.md'],
		['python', 'py/README.md'],
	] as const)('name in each level row of the readme of %s the rules that level adds, and no others', (id, path) => {
		const readme = readFileSync(join(repositoryRoot, path), 'utf8');
		const row = (level: Level) => readme.match(new RegExp(`^\\| \`${level}\` \\| (.+) \\|$`, 'm'))?.[1]?.replaceAll('`', '') ?? `no ${level} row`;

		expectEachAtItsLevel(id, { none: row('none'), minimal: row('minimal'), recommended: row('recommended'), stanza: row('stanza') });
	});

	// Every rule is either at a level or opt-in, which the tests above hold, or one of the rules left out on purpose, so none slips past them.
	it.each([['js'], ['python']] as const)('leave out of the hints of %s the core rules of Stylelint alone, which follow no level', (id) => {
		const unleveled = catalogs[id].rules.filter((rule) => !([...levels, 'opt-in'] as readonly string[]).includes(rule.level));

		expect(unleveled.map((rule) => rule.id)).toEqual(outsideTheLevels[id]);
		expect(catalogs[id].rules.filter(isStylelintRule).map((rule) => rule.id)).toEqual(outsideTheLevels[id]);
		expect(unleveled.every((rule) => rule.level === 'always' && !(rule.id in hintWords[id]))).toBe(true);
	});

	it.each([['js'], ['python'], ['rust'], ['lua']] as const)('hold hint words for the rules of a level of %s alone', (id) => {
		expect(Object.keys(hintWords[id]).toSorted()).toEqual(
			named(id)
				.map((rule) => rule.name)
				.toSorted(),
		);
	});
});

describe('the highlighted guide catalogs', () => {
	it.each([['js'], ['python'], ['rust'], ['lua']] as const)('colors the examples of %s and ships as one JSON string', async (id) => {
		const { catalog, css } = await highlightCatalog(catalogs[id], id);
		const html = catalog.rules.flatMap((rule) => rule.examples.flatMap((example) => example.before.lines.map((line) => line.html))).join('\n');

		expect(html).toContain('<span class="t');
		expect(css).toContain('.t0{color:');
		expect(() => asParsed(mapStrings(catalog, compactHtml))).not.toThrow();
	});
});
