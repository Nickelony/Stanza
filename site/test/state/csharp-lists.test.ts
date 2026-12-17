import { describe, expect, it } from 'vitest';

import { decodeHash } from '../../src/address/hash.ts';
import { importEditorConfig } from '../../src/editorconfig/import.ts';
import { csharp } from '../../src/languages/csharp.ts';
import { markup } from '../../src/languages/markup.ts';
import { checkOption, emptyConfig } from '../../src/state/config.ts';
import { generateEditorConfig } from '../../src/writers/editorconfig.ts';
import { markupConfig, realCatalog, realMarkup } from '../fixtures.ts';

for (const [key, raw, expected, invalid] of [
	['stanza_assertion_roots', ' None , ', 'None,', ['*', 'a.b', 'Assert, @foo', '1x', '𐐀']],
	['stanza_guard_roots', '_\t,\tδ2 ,, x\u0300', '_, δ2, x\u0300', ['*', 'a.b', 'a b']],
	['stanza_receiver_roots', '*, db', '*, db', ['a.b', 'db, x-y', 'db, @foo']],

	[
		'stanza_doc_langwords',
		' TrUe ,, Null,\tFALSE, default',
		'TrUe, Null, FALSE, default',
		['None,', 'false, none', 'bool', 'null,\uFEFFtrue', '\uFEFFtrue', 'true\uFEFF', 'true,\u2028null', 'null,\vtrue', 'tr\tue'],
	],

	['stanza_format_report_only', 'ca1822  \t ab_2,ZA0001', 'ca1822, ab_2, ZA0001', ['None,', 'ZA 0206', 'a1b2', '_A1', 'a1, B', 'a1\u00a0b2']],
	['stanza_doc_lowercase_words', ' npm, é2_a, iPhone, ᾀ', 'npm, é2_a, iPhone, ᾀ', ['Npm', 'npm, Foo', 'ßeta', 'ı', 'a-b', '_x', 'a\u0300']],
	['stanza_markup_separated_elements', 'ui:List.Item, _é-2, a·b', 'ui:List.Item, _é-2, a·b', ['a:b:c', 'a:', ':b', '1abc', 'a b', 'a:2', 'ℤ']],
	['stanza_doc_weak_line_end_words', 'a b ,\tc', 'a b, c', ['a\tb', 'a\u2029', 'a,\u000bb']],
] as const) {
	const isMarkup = key.startsWith('stanza_markup_');
	const catalog = isMarkup ? realMarkup : realCatalog;
	const language = isMarkup ? markup : csharp;
	const config = isMarkup ? markupConfig({}) : emptyConfig();
	const option = catalog.options.find((o) => o.key === key)!;
	const read = (value: string) => importEditorConfig(catalog, '[*.cs]\n' + key + ' = ' + value, config);
	const hash = (value: string) => decodeHash(catalog, '#' + new URLSearchParams({ [key]: value }), language).config.options[key];

	describe(key, () => {
		for (const bad of invalid) {
			it('rejects ' + bad + ' in the form, the address and the file', () => {
				expect(checkOption(option, bad).ok, bad).toBe(false);
				expect(hash(bad), bad).toBeUndefined();

				const result = read(bad);

				expect(result.skipped, bad).toHaveLength(1);
				expect(result.config.options[key]).toBeUndefined();
			});
		}

		it('preserves the normalized list across the form, address and file', () => {
			expect(checkOption(option, raw)).toEqual({ ok: true, value: expected });
			expect(hash(raw)).toBe(expected);

			const imported = read(raw);

			expect(imported.skipped).toEqual([]);
			expect(imported.config.options[key]).toBe(expected);

			const written = generateEditorConfig(catalog, imported.config);
			expect(written).toContain(key + ' = ' + expected);
			const back = importEditorConfig(catalog, written, config);

			expect(back.config.options[key]).toBe(expected);
			expect(generateEditorConfig(catalog, back.config)).toBe(written);
		});

		it('distinguishes a whole sentinel from a listed name', () => {
			expect(hash(' NoNe ')).toBe('none');
			expect(hash(' UnSeT ')).toBe('unset');

			if (key !== 'stanza_doc_langwords' && key !== 'stanza_format_report_only') {
				expect(hash('none,')).toBe('none,');
				expect(hash('unset,')).toBe('unset,');
			}
		});
	});
}
