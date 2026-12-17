import { describe, expect, it } from 'vitest';

import { decodeHash, encodeHash, openingState, patchFromHash, withoutView } from '../../src/address/hash.ts';
import { csharp } from '../../src/languages/csharp.ts';
import { javascript } from '../../src/languages/javascript.ts';
import { markup } from '../../src/languages/markup.ts';
import { pages } from '../../src/languages/pages.ts';
import { python } from '../../src/languages/python.ts';
import { emptyConfig } from '../../src/state/config.ts';
import type { AppState } from '../../src/state/store.ts';
import { generateEslintConfig } from '../../src/writers/eslint-config.ts';
import { generatePyproject } from '../../src/writers/toml.ts';
import { markupConfig, realCatalog, realJavascript, realMarkup, realPython, sample } from '../fixtures.ts';

describe('the address hash', () => {
	it('round-trips a configuration and a selection', () => {
		const config = {
			...emptyConfig(),
			everySetting: true,
			markupSection: false,
			rules: { ZA0018: 'warning' as const, ZA0002: 'none' as const },
			options: { stanza_assertion_roots: 'Verify, Assert' },
		};

		const hash = encodeHash(sample, { config, selection: { kind: 'rule', id: 'ZA0018' } }, csharp);

		expect(hash).toBe('ZA0002=n&ZA0018=w&stanza_assertion_roots=Verify%2C+Assert&all=1&markup=0&sel=ZA0018');
		expect(decodeHash(sample, `#${hash}`, csharp)).toEqual({ config, selection: { kind: 'rule', id: 'ZA0018' } });
	});

	it('carries the level, the formatter and the severity, and drops each that is the default', () => {
		const config = { ...emptyConfig(), level: 'stanza' as const, formatter: 'csharpier' as const, severity: 'error' as const };
		const hash = encodeHash(sample, { config, selection: null }, csharp);

		expect(hash).toBe('level=stanza&formatter=csharpier&severity=error');
		expect(decodeHash(sample, `#${hash}`, csharp).config).toMatchObject({ level: 'stanza', formatter: 'csharpier', severity: 'error' });
		expect(encodeHash(sample, { config: { ...emptyConfig(), level: 'recommended' }, selection: null }, csharp)).toBe('');
		expect(decodeHash(sample, '#level=huge&formatter=other&severity=info', csharp).config).toMatchObject(emptyConfig());
	});

	it('drops a key the catalog does not know, a letter that is no severity, and a value the page does not allow', () => {
		const state = decodeHash(sample, '#ZA9999=w&ZA0002=x&ZA0018=s&stanza_max_line_length=wide&stanza_multi_line_member_part=body&sel=ZA9999', csharp);

		expect(state.config.rules).toEqual({ ZA0018: 'suggestion' });
		expect(state.config.options).toEqual({ stanza_multi_line_member_part: 'body' });
		expect(state.selection).toBeNull();
	});

	it('selects an option by its key', () => {
		expect(decodeHash(sample, '#sel=stanza_max_line_length', csharp).selection).toEqual({ kind: 'option', id: 'stanza_max_line_length' });
	});
});

describe('an address the visitor edits', () => {
	const current: AppState = {
		config: { ...emptyConfig(), rules: { ZA0002: 'none' } },
		selection: { kind: 'rule', id: 'ZA0018' },
		query: 'blank',
		changedOnly: true,
		variant: 1,
		view: 'form',
		survey: null,
		threshold: 95,
	};

	it('replaces the configuration and opens the selection it names on the first variant', () => {
		const next = { ...current, ...patchFromHash(sample, 'ZA0018=e&sel=stanza_max_line_length', csharp) };

		expect(next.config.rules).toEqual({ ZA0018: 'error' });
		expect(next.selection).toEqual({ kind: 'option', id: 'stanza_max_line_length' });
		expect(next.variant).toBe(0);
	});

	it('opens the selection on the first variant when it names the one already shown', () => {
		expect({ ...current, ...patchFromHash(sample, 'sel=ZA0018', csharp) }.variant).toBe(0);
	});

	it('keeps the selection and its variant when it names none, or one the catalog lacks', () => {
		for (const hash of ['ZA0002=e', 'ZA0002=e&sel=ZA9999', '']) {
			const next = { ...current, ...patchFromHash(sample, hash, csharp) };

			expect(next.selection).toEqual(current.selection);
			expect(next.variant).toBe(1);
		}
	});

	it('clears the filter when it names a selection the filter would hide', () => {
		const next = { ...current, ...patchFromHash(sample, 'sel=ZA0002', csharp) };
		expect([next.query, next.changedOnly]).toEqual(['', false]);
	});

	it('keeps Changed only when it names a selection that is a changed row', () => {
		const next = { ...current, ...patchFromHash(sample, 'ZA0002=n&sel=ZA0002', csharp) };
		expect([next.query, next.changedOnly]).toEqual(['', true]);
	});

	it('leaves the filter alone when it names no selection', () => {
		const next = { ...current, ...patchFromHash(sample, 'ZA0002=e', csharp) };
		expect([next.query, next.changedOnly]).toEqual(['blank', true]);
	});
});

describe('the address hash of JS and Python', () => {
	it('round-trips a JS configuration, with the severity warn written only when it is not the default', () => {
		const config = {
			...emptyConfig('error'),
			level: 'stanza' as const,
			severity: 'warning' as const,
			rules: { 'separate-await-runs': 'none' as const },
			options: { 'separate-import-groups.typeImports': 'true', assertionRoots: 'expect, should' },
		};

		const hash = encodeHash(realJavascript, { config, selection: { kind: 'option', id: 'separate-import-groups.typeImports' } }, javascript);

		expect(hash).toBe(
			'separate-await-runs=n&assertionRoots=expect%2C+should&separate-import-groups.typeImports=true&level=stanza&severity=warning&sel=separate-import-groups.typeImports',
		);

		expect(decodeHash(realJavascript, hash, javascript)).toEqual({
			config,
			selection: { kind: 'option', id: 'separate-import-groups.typeImports' },
		});

		expect(encodeHash(realJavascript, { config: emptyConfig('error'), selection: null }, javascript)).toBe('');
	});

	it.each(['multiline-or-unrelated', 'unrelated'])('round-trips returnGaps through a link and writes %s in the shared settings', (returnGaps) => {
		const config = { ...emptyConfig('error'), options: { returnGaps } };
		const hash = encodeHash(realJavascript, { config, selection: null }, javascript);
		const restored = decodeHash(realJavascript, hash, javascript);

		expect(restored.config).toEqual(config);
		expect(generateEslintConfig(realJavascript, restored.config)).toContain(`returnGaps: '${returnGaps}',`);
	});

	it('round-trips independent severities for the list rules', () => {
		const keep = 'keep-single-line-object-members-together';
		const separate = 'separate-multi-line-arguments';
		const config = { ...emptyConfig('error'), rules: { [keep]: 'none', [separate]: 'warning' } } as const;
		const hash = encodeHash(realJavascript, { config, selection: { kind: 'rule', id: keep } }, javascript);

		expect(decodeHash(realJavascript, hash, javascript)).toEqual({ config, selection: { kind: 'rule', id: keep } });
	});

	it('drops what only the C# page has, and a severity the language lacks', () => {
		const state = decodeHash(
			realJavascript,
			'#all=1&markup=0&formatter=csharpier&severity=suggestion&separate-await-runs=s&separate-jump-statements=w',
			javascript,
		);

		expect(state.config).toMatchObject({ everySetting: false, markupSection: true, formatter: 'stanza-format', severity: 'error' });
		expect(state.config.rules).toEqual({ 'separate-jump-statements': 'warning' });
	});

	it('round-trips the Stylelint config checkbox as css, and a CSS rule that is off', () => {
		const config = { ...emptyConfig('error'), rules: { 'rule-empty-line-before': 'none' as const }, stylelintConfig: true };
		const hash = encodeHash(realJavascript, { config, selection: { kind: 'rule', id: 'rule-empty-line-before' } }, javascript);

		expect(hash).toBe('rule-empty-line-before=n&css=1&sel=rule-empty-line-before');
		expect(decodeHash(realJavascript, hash, javascript)).toEqual({ config, selection: { kind: 'rule', id: 'rule-empty-line-before' } });

		// A CSS rule set by a hand-edited address leaves the box as the address gives it.
		expect(decodeHash(realJavascript, 'rule-empty-line-before=n', javascript).config).toMatchObject({ stylelintConfig: false });
	});

	it('takes css as a key that no rule or option of the JS page takes, and reads it on the JS page alone', () => {
		expect(realJavascript.rules.map((rule) => rule.id)).not.toContain('css');
		expect(realJavascript.options.map((option) => option.key)).not.toContain('css');

		for (const [catalog, language] of [
			[realCatalog, csharp],
			[realMarkup, markup],
			[realPython, python],
		] as const) {
			expect(decodeHash(catalog, 'css=1', language).config.stylelintConfig).toBe(false);

			expect(
				encodeHash(catalog, { config: { ...emptyConfig(language.defaultSeverity), stylelintConfig: true }, selection: null }, language),
			).not.toContain('css');
		}
	});

	it('drops a severity for a CSS rule, which is on or off', () => {
		const state = decodeHash(realJavascript, 'rule-empty-line-before=w&at-rule-empty-line-before=e&declaration-empty-line-before=n', javascript);
		expect(state.config.rules).toEqual({ 'declaration-empty-line-before': 'none' });
	});

	it.each(['multiline-or-unrelated', 'unrelated'])('round-trips the Python return gap %s without enabling the rule', (value) => {
		const state = decodeHash(realPython, `return-gaps=${value}`, python);

		expect(encodeHash(realPython, state, python)).toBe(`return-gaps=${value}`);
		expect(generatePyproject(realPython, state.config)).toBe(`[tool.stanza]\nreturn-gaps = "${value}"\n`);
	});

	it('round-trips a Python configuration, which has a level, rules that are on or off, and keys', () => {
		const config = {
			...emptyConfig('error'),
			level: 'minimal' as const,
			rules: { ZA3012: 'error' as const, ZA3001: 'none' as const },
			options: { 'max-loose-run-size': '5' },
		};

		const hash = encodeHash(realPython, { config, selection: { kind: 'rule', id: 'ZA3012' } }, python);

		expect(hash).toBe('ZA3001=n&ZA3012=e&max-loose-run-size=5&level=minimal&sel=ZA3012');
		expect(decodeHash(realPython, hash, python)).toEqual({ config, selection: { kind: 'rule', id: 'ZA3012' } });
		expect(decodeHash(realPython, '#ZA3001=w&severity=warning', python).config).toMatchObject({ rules: {}, severity: 'error' });
	});
});

describe('the address hash of the Markup page', () => {
	const none = markupConfig({});

	it('round-trips a configuration of rules, keys and the two checkboxes, and holds no level', () => {
		const config = {
			...none,
			everySetting: true,
			markupSection: false,
			rules: { ZA2001: 'none' as const, ZA2002: 'warning' as const },
			options: { stanza_markup_scope: 'containers', stanza_markup_separated_elements: 'Separator, Divider' },
		};

		const hash = encodeHash(realMarkup, { config, selection: { kind: 'rule', id: 'ZA2002' } }, markup);

		expect(hash).toBe(
			'ZA2001=n&ZA2002=w&stanza_markup_scope=containers&stanza_markup_separated_elements=Separator%2C+Divider&all=1&markup=0&sel=ZA2002',
		);

		expect(decodeHash(realMarkup, `#${hash}`, markup)).toEqual({ config, selection: { kind: 'rule', id: 'ZA2002' } });
	});

	it('writes nothing for the configuration the page opens on', () => {
		expect(encodeHash(realMarkup, { config: none, selection: null }, markup)).toBe('');
		expect(decodeHash(realMarkup, '', markup).config).toEqual(none);
	});

	it('keeps the none level whatever the address says, and drops the picks it lacks', () => {
		const state = decodeHash(realMarkup, '#level=stanza&formatter=csharpier&severity=error&ZA2002=s', markup);

		expect(state.config).toMatchObject({ level: 'none', formatter: 'stanza-format', severity: 'suggestion' });
		expect(state.config.rules).toEqual({ ZA2002: 'suggestion' });
	});

	it('never writes the none level into the address, though the form holds it', () => {
		expect(encodeHash(realMarkup, { config: { ...none, level: 'none' }, selection: null }, markup)).not.toContain('level');
	});

	it('drops a rule, a key and a selection of the C# page, and the Markup page ones from the C# page', () => {
		const fromMarkup = decodeHash(realMarkup, '#ZA0002=w&stanza_max_line_length=120&stanza_markup_literals=all&sel=ZA0002', markup);

		expect(fromMarkup.config.rules).toEqual({});
		expect(fromMarkup.config.options).toEqual({});
		expect(fromMarkup.selection).toBeNull();

		const fromCsharp = decodeHash(realCatalog, '#ZA2002=w&stanza_markup_scope=all&stanza_markup_literals=all&sel=ZA2002', csharp);

		expect(fromCsharp.config.rules).toEqual({});
		expect(fromCsharp.config.options).toEqual({ stanza_markup_literals: 'all' });
		expect(fromCsharp.selection).toBeNull();
	});

	it('selects a key of the page by its name', () => {
		expect(decodeHash(realMarkup, '#sel=stanza_markup_enabled', markup).selection).toEqual({ kind: 'option', id: 'stanza_markup_enabled' });
	});

	it('has its own address among the pages, and takes the level only where there is one', () => {
		expect(pages.find((page) => page.id === 'markup')).toEqual({ id: 'markup', name: 'Markup', path: 'markup/' });
		expect(decodeHash(realCatalog, '#level=stanza', csharp).config.level).toBe('stanza');
		expect(decodeHash(realMarkup, '#level=stanza', markup).config.level).toBe('none');
	});

	it.each([
		['Python', realPython, python, 'assertion-roots', generatePyproject, 'assertion-roots = []'],
		['JS', realJavascript, javascript, 'assertionRoots', generateEslintConfig, 'assertionRoots: []'],
	] as const)(
		'keeps an explicit empty list of %s apart from a default, through the link, and writes it as a native empty list',

		(_name, catalog, language, key, generate, line) => {
			const config = { ...emptyConfig(language.defaultSeverity), options: { [key]: '[]' } };
			const hash = encodeHash(catalog, { config, selection: null }, language);

			expect(hash).toBe(`${key}=%5B%5D`);

			// The text that comes out of the link is what the visitor gets, so the written file shows whether `[]` was read as an empty list.
			const decoded = decodeHash(catalog, `#${hash}`, language).config;

			expect(decoded.options).toEqual({ [key]: '[]' });
			expect(generate(catalog, decoded)).toContain(line);
			expect(generate(catalog, decoded)).not.toContain('"[]"');
			expect(generate(catalog, decoded)).not.toContain("'[]'");
			expect(decodeHash(catalog, `#${key}=`, language).config.options).toEqual({});
		},
	);
});

describe('the survey screen in the address', () => {
	const form = { config: { ...emptyConfig(), level: 'stanza' as const }, selection: null };

	const loaded = {
		name: 'stanza-survey.json',
		data: { format: 1, files: 1, lines: 1, rules: {}, variants: {}, lineLengths: { bucket: 10, counts: [], over: 0 }, receivers: [] },
	};

	const stateIn = (view: AppState['view'], survey: AppState['survey'] = null): AppState => ({
		config: form.config,
		selection: null,
		query: '',
		changedOnly: false,
		variant: 0,
		view,
		survey,
		threshold: 95,
	});

	it('is written as survey=<screen> after the form, and the form alone as before', () => {
		expect(encodeHash(sample, { ...form, view: 'proposal' }, csharp)).toBe('level=stanza&survey=proposal');
		expect(encodeHash(sample, { ...form, view: 'form' }, csharp)).toBe('level=stanza');
		expect(encodeHash(sample, form, csharp)).toBe('level=stanza');
	});

	it('is read back, and a screen the page does not know reads as the form', () => {
		expect(decodeHash(sample, 'level=stanza&survey=check', csharp).view).toBe('check');
		expect(decodeHash(sample, 'survey=run', csharp).view).toBe('run');
		expect(decodeHash(sample, 'survey=form', csharp).view).toBeUndefined();
		expect(decodeHash(sample, 'survey=other', csharp).view).toBeUndefined();
	});

	it('is neither written nor read by a page with no survey', () => {
		expect(encodeHash(sample, { ...form, view: 'run' }, markup)).not.toContain('survey');
		expect(decodeHash(sample, 'survey=run', markup).view).toBeUndefined();
		expect(decodeHash(sample, 'survey=run', javascript).view).toBeUndefined();
	});

	it('is stripped to leave the form alone', () => {
		expect(withoutView('level=stanza&survey=check&sel=ZA0002')).toBe('level=stanza&sel=ZA0002');
		expect(withoutView('#survey=run')).toBe('');
	});

	it('opens a page on the screen that loads the file when the address names one that reads it', () => {
		expect(openingState(sample, 'survey=proposal', csharp).view).toBe('load');
		expect(openingState(sample, 'survey=check', csharp).view).toBe('load');
		expect(openingState(sample, 'survey=run', csharp).view).toBe('run');
		expect(openingState(sample, 'survey=load', csharp)).toMatchObject({ view: 'load', survey: null, threshold: 95 });
		expect(openingState(sample, '', csharp).view).toBe('form');
	});

	it('changes only the screen when the address differs from the form by its screen alone', () => {
		const current = stateIn('form', loaded);
		const hash = `${encodeHash(sample, current, csharp)}&survey=proposal`;

		// A change of the configuration or the filter would show as more than the view in the patch.
		expect(patchFromHash(sample, hash, csharp, current)).toEqual({ view: 'proposal' });
		expect(patchFromHash(sample, withoutView(hash), csharp, stateIn('proposal', loaded))).toEqual({ view: 'form' });
	});

	it('changes the form too when the visitor types another one', () => {
		const patch = patchFromHash(sample, 'ZA0002=e&survey=run', csharp, stateIn('form'));

		expect(patch.view).toBe('run');
		expect(patch.config?.rules).toEqual({ ZA0002: 'error' });
	});

	it('falls back to the screen that loads the file while none is loaded', () => {
		expect(patchFromHash(sample, 'level=stanza&survey=check', csharp, stateIn('form'))).toEqual({ view: 'load' });
		expect(patchFromHash(sample, 'level=stanza&survey=check', csharp, stateIn('form', loaded))).toEqual({ view: 'check' });
	});
});
