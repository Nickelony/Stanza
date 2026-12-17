import { describe, expect, it } from 'vitest';

import { decodeHash, encodeHash } from '../../src/address/hash.ts';
import { findConflicts } from '../../src/editorconfig/conflicts.ts';
import { importEditorConfig } from '../../src/editorconfig/import.ts';
import { csharp } from '../../src/languages/csharp.ts';
import { markup } from '../../src/languages/markup.ts';
import {
	changedCount,
	emptyConfig,
	rulesSetAgainstLevel,
	ruleStateIn,
	withOption,
	withoutChanges,
	withRowSetting,
	type Config,
} from '../../src/state/config.ts';
import { ruleDefaultLabel } from '../../src/state/labels.ts';
import { ruleStatus, statusSentence } from '../../src/state/status.ts';
import { generateEditorConfig, writtenOptionLines, writtenRuleLines } from '../../src/writers/editorconfig.ts';
import { catalog, markupConfig, realCatalog, realMarkup } from '../fixtures.ts';

const stanza = emptyConfig('suggestion', 'stanza');
const line = (id: string, value: string) => `dotnet_diagnostic.${id}.severity = ${value}`;

describe('analyzer overrides after import', () => {
	it.each([
		['default', emptyConfig('warning', 'stanza')],
		['none', emptyConfig()],
	] as const)('keeps %s over a preset or parent warning after two downloads', (value, initial) => {
		const ids = ['ZA0017', 'ZA0903'];
		let input = ['[*.cs]', ...ids.map((id) => line(id, value))].join('\n');

		for (const severity of ['warning', 'error'] as const) {
			const result = importEditorConfig(realCatalog, input, initial);
			expect(result).toMatchObject({ rules: 2, skipped: [], refused: null });

			const hash = encodeHash(realCatalog, { config: { ...result.config, severity }, selection: null }, csharp);
			const { config } = decodeHash(realCatalog, hash, csharp);

			input = generateEditorConfig(realCatalog, config);

			expect(changedCount(realCatalog, config)).toBe(2);

			expect(
				rulesSetAgainstLevel(realCatalog, config)
					.map((rule) => rule.id)
					.sort(),
			).toEqual(ids);

			expect(input).not.toContain('left out');

			for (const id of ids) {
				const shown = { ...realCatalog.rules.find((rule) => rule.id === id)!, examples: [] };
				const status = ruleStatus(csharp, catalog([shown], []), shown, config);

				expect(status).toMatchObject({ off: true, line: line(id, value) });
				expect(input).toContain(line(id, value));
				expect(ruleStateIn(shown, withoutChanges(config), 'analyzer')).toBe(initial.level === 'stanza' ? severity : 'off');
			}
		}
	});

	it.each(['4', '0', '5'])('keeps an analyzer threshold of %s over a parent after two downloads', (value) => {
		const key = 'stanza_named_argument_min_arguments';
		const assignment = `${key} = ${value}`;

		let source = '[*.cs]\n' + assignment;

		for (let pass = 0; pass < 2; pass++) {
			const result = importEditorConfig(realCatalog, source, stanza);
			expect(result).toMatchObject({ skipped: [], refused: null, options: value === '4' ? 0 : 1 });

			const hash = encodeHash(realCatalog, { config: result.config, selection: null }, csharp);
			const { config } = decodeHash(realCatalog, hash, csharp);

			source = generateEditorConfig(realCatalog, config);

			expect(source).toBe(`[*.cs]\n${assignment}\n`);
			expect(generateEditorConfig(realCatalog, withOption(config, key, null))).not.toContain(key);
		}
	});

	it.each(['both', 'markup'])('ignores the %s scope for an analyzer-only option in a link', (section) => {
		const key = 'stanza_named_argument_min_arguments';
		const { config } = decodeHash(realCatalog, `${section}.${key}=4`, csharp);

		expect(generateEditorConfig(realCatalog, config)).not.toContain(key);
	});

	it('keeps a child enable over a parent suppression and follows the severity picker', () => {
		const base = emptyConfig('warning', 'stanza');
		const source = ['[*.cs]', line('ZA0017', 'warning'), line('ZA0903', 'warning')].join('\n');

		const { config } = importEditorConfig(realCatalog, source, base);

		for (const severity of ['warning', 'error'] as const) {
			const hash = encodeHash(realCatalog, { config: { ...config, severity }, selection: null }, csharp);
			const next = decodeHash(realCatalog, hash, csharp).config;

			expect(changedCount(realCatalog, next)).toBe(0);
			expect(generateEditorConfig(realCatalog, next)).toContain(line('ZA0017', severity));
			expect(generateEditorConfig(realCatalog, next)).toContain(line('ZA0903', severity));
		}
	});

	it('retains the level through a formatter that turns the rule off and on again', () => {
		const rule = realCatalog.rules.find((candidate) => candidate.csharp?.csharpier === 'off' && candidate.level === 'stanza')!;
		const assignment = line(rule.id, stanza.severity);

		const { config } = importEditorConfig(realCatalog, '[*.cs]\n' + assignment, stanza);

		const hash = encodeHash(realCatalog, { config: { ...config, formatter: 'csharpier' }, selection: null }, csharp);
		const next = decodeHash(realCatalog, hash, csharp).config;

		expect(ruleStateIn(rule, next, 'analyzer')).toBe('off');
		expect(generateEditorConfig(realCatalog, { ...next, formatter: 'stanza-format' })).toContain(assignment);
	});

	it('restores the shipped severity of a rule the preset raises', () => {
		const initial = emptyConfig('warning', 'stanza');
		const rule = realCatalog.rules.find((candidate) => candidate.id === 'ZA0015')!;

		const { config } = importEditorConfig(realCatalog, '[*.cs]\n' + line(rule.id, 'default'), initial);

		expect(ruleStateIn(rule, config, 'analyzer')).toBe('suggestion');
		expect(ruleStateIn(rule, withRowSetting(config, rule, 'default'), 'analyzer')).toBe('warning');
	});

	it.each([
		['stanza_markup_enabled', 'false'],
		['stanza_markup_profile', 'xml'],
		['stanza_markup_doc_reprint', 'members'],
	] as const)('keeps %s in each imported section even when only stanza-markup reads it', (key, value) => {
		const option = realMarkup.options.find((candidate) => candidate.key === key)!;
		const assignment = `${key} = ${value}`;

		for (const extension of ['cs', 'xml', '{cs,xml}']) {
			const result = importEditorConfig(realMarkup, `[*.${extension}]\n${assignment}`, markupConfig({}));
			expect(result).toMatchObject({ options: 1, refused: null, skipped: [] });

			const hash = encodeHash(realMarkup, { config: result.config, selection: null }, markup);
			const reopened = decodeHash(realMarkup, hash, markup).config;

			for (const markupSection of [false, true]) {
				const next = { ...reopened, markupSection, everySetting: true };
				const text = generateEditorConfig(realMarkup, next);

				const [cs, xml = ''] = text.split(/^\[\*\.(?!cs\])/m);

				const inCs = extension !== 'xml';
				const inXml = markupSection && extension !== 'cs';
				const preview = writtenOptionLines(option, next);

				expect(cs!.includes(assignment)).toBe(inCs);
				expect(xml.includes(assignment)).toBe(inXml);
				expect(text.includes('are left out')).toBe(!inCs && !inXml);
				expect(preview).toEqual(inCs || inXml ? [assignment] : []);

				if (inCs) {
					const scope = inXml ? 'both sections' : 'the C# section';
					expect(statusSentence({ ...option, examples: [] }, next, preview[0]!)).toContain(scope);
				}

				if (key === 'stanza_markup_profile' && inCs) {
					expect(cs).toContain('# stanza_markup_profile applies to every file');
				}

				if (markupSection) {
					expect(generateEditorConfig(realMarkup, importEditorConfig(realMarkup, text, next).config)).toBe(text);
				}
			}
		}
	});

	it.each([
		[realCatalog, csharp, stanza, 'stanza_doc_max_line_length', '70', '80'],
		[realMarkup, markup, markupConfig({}), 'stanza_markup_max_blank_lines', '3', '4'],
	] as const)('keeps $3 scoped when Markup section returns', (page, language, base, key, value, edit) => {
		const input = `[*.cs]\n${key} = ${value}`;
		const { config } = importEditorConfig(page, input, base);

		expect(config.markupSection).toBe(false);

		const hash = encodeHash(page, { config, selection: null }, language);
		const reopened = decodeHash(page, hash, language).config;
		const unrelated = withRowSetting(reopened, page.rules[0]!, 'error');

		for (const everySetting of [false, true]) {
			const next = { ...unrelated, everySetting, markupSection: true };
			const text = generateEditorConfig(page, next);

			const [cs, xml] = text.split('[*.{');

			expect(cs).toContain(`${key} = ${value}`);
			expect(xml ?? '').not.toContain(key);
			expect(generateEditorConfig(page, importEditorConfig(page, text, next).config)).toBe(text);
			expect(generateEditorConfig(page, withOption(next, key, edit)).split('[*.{')[1]).toContain(`${key} = ${edit}`);
		}
	});
});

describe('editing a shared severity after import', () => {
	it.each([false, true])('follows the picker across repeated downloads with Every setting %s', (everySetting) => {
		let config: Config = { ...stanza, everySetting };

		for (const severity of ['error', 'warning', 'suggestion'] as const) {
			const result = importEditorConfig(realCatalog, generateEditorConfig(realCatalog, config), config);
			expect(result.refused).toBeNull();

			const edited = { ...result.config, severity };
			const hash = encodeHash(realCatalog, { config: edited, selection: null }, csharp);

			config = decodeHash(realCatalog, hash, csharp).config;

			expect(changedCount(realCatalog, config)).toBe(0);

			for (const rule of realCatalog.rules.filter((rule) => rule.csharp?.readByMarkup && rule.level === 'stanza')) {
				expect(ruleStateIn(rule, config, 'analyzer')).toBe(severity);
				expect(writtenRuleLines(rule, config)).toEqual([line(rule.id, severity)]);
			}
		}
	});

	it('keeps an explicit override, a reset and a suppression across severity changes', () => {
		const lines = [line('ZA0903', 'warning'), line('ZA0908', 'default'), line('ZA0910', 'none')];
		const { config } = importEditorConfig(realCatalog, ['[*.{cs,xml}]', ...lines].join('\n'), stanza);
		const edited: Config = { ...config, severity: 'error' };

		for (const section of generateEditorConfig(realCatalog, edited).split('[*.xml]')) {
			for (const assignment of lines) {
				expect(section).toContain(assignment);
			}
		}

		expect(changedCount(realCatalog, edited)).toBe(3);
	});

	for (const [page, language, base, first, second] of [
		[realMarkup, markup, markupConfig({}), 'ZA2001', 'ZA2002'],
		[realMarkup, markup, markupConfig({}), 'ZA2008', 'ZA2009'],
		[realCatalog, csharp, emptyConfig(), 'ZA0907', 'ZA0908'],
	] as const) {
		for (const [kept, edited] of [
			[first, second],
			[second, first],
		] as const) {
			it.each([false, true])(`keeps ${kept} on its own side with Every setting %s`, (everySetting) => {
				const opposite = page.rules.find((candidate) => candidate.id === edited)!;

				for (const extension of ['xml', 'cs']) {
					const source = `[*.${extension}]\n${line(kept, 'warning')}`;
					let config = importEditorConfig(page, source, { ...base, everySetting }).config;

					for (const setting of ['none', 'error', 'default'] as const) {
						const next = withRowSetting({ ...config, markupSection: true }, opposite, setting);
						config = decodeHash(page, encodeHash(page, { config: next, selection: null }, language), language).config;
						const text = generateEditorConfig(page, config);

						expect(changedCount(page, config)).toBe(changedCount(page, next));
						expect(text).toBe(generateEditorConfig(page, next));

						const [cs, xml] = text.split(/^\[\*\.(?!cs\])/m);

						expect(extension === 'cs' ? cs : xml).toContain(line(kept, 'warning'));
						expect((extension === 'cs' ? xml : cs) ?? '').not.toContain(line(kept, 'warning'));

						const back = importEditorConfig(page, text, config);

						expect(back.refused).toBeNull();
						expect(generateEditorConfig(page, back.config)).toBe(text);
					}
				}
			});
		}
	}

	it('releases a generated suppression when its opposite goes back to default', () => {
		const picks = markupConfig({ rules: { ZA2002: 'warning' } });
		const { config } = importEditorConfig(realMarkup, generateEditorConfig(realMarkup, picks), picks);

		const opposite = realMarkup.rules.find((candidate) => candidate.id === 'ZA2002')!;
		const edited = withRowSetting(config, opposite, 'default');

		expect(generateEditorConfig(realMarkup, edited)).toBe(generateEditorConfig(realMarkup, markupConfig({})));
	});

	it.each(['none', 'suggestion', 'default'])('keeps an explicit XML %s when the XML opposite goes back to default', (value) => {
		const source = ['[*.xml]', line('ZA2001', value), line('ZA2002', 'warning')].join('\n');
		const { config } = importEditorConfig(realMarkup, source, markupConfig({}));

		const opposite = realMarkup.rules.find((candidate) => candidate.id === 'ZA2002')!;
		const edited = withRowSetting(config, opposite, 'default');

		const [cs, xml] = generateEditorConfig(realMarkup, edited).split('[*.xml]');

		expect(cs).not.toContain('ZA2001');
		expect(xml).toContain(line('ZA2001', value));
	});

	it('keeps an analyzer-only level line scoped when markup is turned back on', () => {
		const source = '[*.cs]\n' + line('ZA0908', 'suggestion');
		const { config } = importEditorConfig(realCatalog, source, stanza);
		const next: Config = { ...config, severity: 'error', markupSection: true };
		const [cs, xml] = generateEditorConfig(realCatalog, next).split('[*.{');

		expect(cs).toContain(line('ZA0908', 'error'));
		expect(xml).not.toContain('ZA0908');
		expect(changedCount(realCatalog, next)).toBe(0);
	});

	it('uses the scoped assignment when a link disagrees with its row', () => {
		const config = decodeHash(realMarkup, 'markup.ZA2009=none&ZA2009=w&extensions=xml', markup).config;
		const tight = realMarkup.rules.find((candidate) => candidate.id === 'ZA2009')!;

		expect(ruleStateIn(tight, config, 'markup')).toBe('none');
		expect(writtenRuleLines(tight, config)).toEqual([line('ZA2009', 'none')]);
		expect(changedCount(realMarkup, config)).toBe(0);
	});
});

describe('the owner in a markup section', () => {
	const input = ['[*.xml]', line('ZA2008', 'warning'), line('ZA2009', 'warning')].join('\n');
	const { config } = importEditorConfig(realMarkup, input, markupConfig({}));

	it('warns only when the section enables both halves', () => {
		expect(findConflicts(realMarkup, config)).toMatchObject([{ kind: 'pair', owner: 'ZA2008', message: expect.stringContaining('stanza-markup') }]);
		expect(findConflicts(realMarkup, { ...config, markupSection: false })).toEqual([]);
		expect(findConflicts(realMarkup, { ...config, options: { stanza_markup_enabled: 'false' } })).toEqual([]);
	});

	it.each([false, true])('can name a different owner for each section with Every setting %s', (everySetting) => {
		const source = ['[*.{cs,xml}]', line('ZA0907', 'warning'), '[*.xml]', line('ZA0908', 'warning')].join('\n');
		const result = importEditorConfig(realCatalog, source, { ...stanza, everySetting });

		expect(findConflicts(realCatalog, result.config)).toMatchObject([
			{ owner: 'ZA0907', message: expect.stringContaining('in the analyzer') },
			{ owner: 'ZA0908', message: expect.stringContaining('in stanza-markup') },
		]);
	});

	it('shows the owner in the preview of the other half', () => {
		const pair = realMarkup.pairs.find((candidate) => candidate.first === 'ZA2008')!;

		const rules = realMarkup.rules
			.filter((candidate) => candidate.opposite === pair.first || candidate.opposite === pair.second)
			.map((candidate) => ({ ...candidate, examples: [] }));

		const status = ruleStatus(markup, catalog(rules, [], [pair]), rules[1]!, config);

		expect(status.off).toBe(true);
		expect(status.text).toContain('ZA2008');
	});
});

describe('shared defaults and scoped links', () => {
	const rules = realCatalog.rules.filter((rule) => rule.csharp?.readByMarkup && rule.level === 'stanza');
	const reopen = (config: Config) => decodeHash(realCatalog, encodeHash(realCatalog, { config, selection: null }, csharp), csharp).config;

	it.each(['cs', '{cs,xml}', 'xml'])('applies an analyzer reset only where the section covers C# in %s', (extension) => {
		for (const rule of rules) {
			const input = '[*.' + extension + ']\n' + line(rule.id, 'default');
			const result = importEditorConfig(realCatalog, input, stanza);
			const config = reopen({ ...result.config, severity: 'error' });
			const shown = { ...rule, examples: [] };
			const status = ruleStatus(csharp, catalog([shown], []), shown, config);

			expect(ruleStateIn(rule, config, 'analyzer')).toBe(extension === 'xml' ? 'error' : 'off');
			expect(status.off).toBe(extension !== 'xml');
			expect(status.line).toContain(line(rule.id, 'default'));
			expect(ruleDefaultLabel(rule, config, csharp)).toBe('Level (Error)');
		}
	});

	it('does not claim the preset still enables the reset half', () => {
		const input = ['[*.cs]', line('ZA0908', 'default'), line('ZA0907', 'warning')].join('\n');
		const { config } = importEditorConfig(realCatalog, input, stanza);

		expect(findConflicts(realCatalog, reopen({ ...config, severity: 'error' }))).toEqual([]);
	});

	it.each(['suggestion', 'warning', 'error'] as const)('keeps an XML literal when the picker passes through %s', (severity) => {
		for (const rule of rules) {
			const input = '[*.xml]\n' + line(rule.id, severity);
			const { config } = importEditorConfig(realCatalog, input, stanza);

			const through = reopen({ ...config, severity });
			const next: Config = { ...through, severity: 'suggestion' };

			expect(ruleStateIn(rule, next, 'markup')).toBe(severity);
			expect(ruleStateIn(rule, next, 'analyzer')).toBe('suggestion');
			expect(generateEditorConfig(realCatalog, next)).toBe(generateEditorConfig(realCatalog, config));
		}
	});

	it('ignores a contradictory row when deciding whether to follow the picker', () => {
		const config = decodeHash(realCatalog, 'level=stanza&both.ZA0908=suggestion&ZA0908=w', csharp).config;
		const edited: Config = { ...config, severity: 'error' };

		expect(changedCount(realCatalog, edited)).toBe(0);
		expect(generateEditorConfig(realCatalog, edited)).toContain(line('ZA0908', 'error'));
	});

	it('does not count the contradictory option a scoped default replaces', () => {
		const config = decodeHash(realMarkup, 'analyzer.stanza_markup_scope=all&stanza_markup_scope=containers', markup).config;

		expect(changedCount(realMarkup, config)).toBe(0);
		expect(generateEditorConfig(realMarkup, config)).toContain('stanza_markup_scope = all');
	});
});
