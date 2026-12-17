import { describe, expect, it } from 'vitest';

import { stanzaReader } from '../../build/readers/stanza.ts';
import { decodeHash, encodeHash } from '../../src/address/hash.ts';
import { lua, rust } from '../../src/languages/stanza.ts';
import { checkOption, effectiveState, emptyConfig } from '../../src/state/config.ts';
import { generateToml, tomlOptionLines, tomlRuleLines } from '../../src/writers/toml.ts';
import { repositoryRoot } from '../fixtures.ts';

describe.each([
	['rust', rust, 'rustfmt'],
	['lua', lua, 'stylua'],
] as const)('the [%s] table', (table, language, formatter) => {
	const catalog = stanzaReader(table).read(repositoryRoot);
	const decode = (hash: string) => decodeHash(catalog, hash, language);

	it('downloads just the table at the defaults, even with redundant settings', () => {
		expect(language.outputs[0]?.file?.name).toBe('stanza.toml');
		expect(generateToml(table, catalog, emptyConfig(language.defaultSeverity))).toBe(`[${table}]\n`);

		const { config } = decode(
			'level=recommended&formatter=auto&exclude=[]&receiver-roots=[]&region-padding=padded&return-gaps=multiline&receiver-comparison=root&remove-block-padding=e&separate-receiver-groups=n',
		);

		expect(generateToml(table, catalog, config)).toBe(`[${table}]\n`);
	});

	it.each(['none', 'minimal', 'recommended', 'stanza'])('resolves the %s level and opt-in rules independently of the formatter', (level) => {
		const { config } = decode(`level=${level}&formatter=${formatter}`);

		for (const rule of catalog.rules) {
			const enabled =
				['none', 'minimal', 'recommended', 'stanza', 'opt-in'].indexOf(rule.level) <= ['none', 'minimal', 'recommended', 'stanza'].indexOf(level);

			expect(effectiveState(rule, config), rule.id).toBe(enabled ? 'error' : 'off');
		}

		expect(generateToml(table, catalog, config)).toBe(
			`[${table}]\n${level === 'recommended' ? '' : `level = "${level}"\n`}formatter = "${formatter}"\n`,
		);
	});

	it('shares rule changes, the selection, options and quoted globs, and previews the lines it writes', () => {
		const state = decode(
			`level=stanza&remove-block-padding=n&separate-receiver-groups=e&sel=receiver-roots&receiver-roots=db,cache&receiver-comparison=path&exclude=src%5Cgen%22*,vendor/**&formatter=${formatter}&region-padding=tight&return-gaps=multiline-or-unrelated`,
		);

		expect(state.selection).toEqual({ kind: 'option', id: 'receiver-roots' });
		expect(decode(encodeHash(catalog, state, language))).toEqual(state);

		const output = generateToml(table, catalog, state.config);

		expect(output).toBe(`[${table}]
level = "stanza"
enable = ["separate-receiver-groups"]
disable = ["remove-block-padding"]
exclude = ["src\\\\gen\\"*", "vendor/**"]
formatter = "${formatter}"
receiver-comparison = "path"
receiver-roots = ["db", "cache"]
region-padding = "tight"
return-gaps = "multiline-or-unrelated"
`);

		for (const option of catalog.options) {
			expect(output.split('\n')).toContain(tomlOptionLines(option, state.config)[0]);
		}

		for (const rule of catalog.rules.filter((rule) => rule.id in state.config.rules)) {
			expect(output.split('\n')).toContain(tomlRuleLines(catalog, rule, state.config)[0]);
		}
	});

	it('reads the return gap choice and rejects an unknown value', () => {
		const state = decode('return-gaps=unrelated&sel=return-gaps');

		expect(decode(encodeHash(catalog, state, language))).toEqual(state);
		expect(generateToml(table, catalog, state.config)).toBe(`[${table}]\nreturn-gaps = "unrelated"\n`);
		expect(decode('return-gaps=unknown').config).toEqual(emptyConfig('error'));
	});

	it('refuses a bad name, mixed wildcards, an unknown formatter or an unsupported severity from a shared link', () => {
		const roots = catalog.options.find((option) => option.key === 'receiver-roots')!;

		for (const value of ['cache.x', '_', '*,cache', 'db,,cache', '8bad', 'db,']) {
			expect(checkOption(roots, value).ok).toBe(false);

			expect(decode(`receiver-roots=${value}&formatter=${table === 'lua' ? 'rustfmt' : 'stylua'}&remove-block-padding=w`).config).toEqual(
				emptyConfig('error'),
			);
		}

		expect(checkOption(roots, '_cache,δ2')).toEqual({ ok: true, value: '_cache, δ2' });
		expect(checkOption(roots, '*')).toEqual({ ok: true, value: '*' });
	});
});
