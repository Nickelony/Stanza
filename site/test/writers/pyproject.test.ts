import { describe, expect, it } from 'vitest';

import { checkOption, effectiveState, emptyConfig, type Config } from '../../src/state/config.ts';
import { generatePyproject, tomlOptionLines, tomlRuleLines } from '../../src/writers/toml.ts';
import { realPython } from '../fixtures.ts';

const written = (changes: Partial<Config>): string => generatePyproject(realPython, { ...emptyConfig('error'), ...changes });
const rule = (id: string) => realPython.rules.find((candidate) => candidate.id === id)!;
const option = (key: string) => realPython.options.find((candidate) => candidate.key === key)!;

describe('the Python reader', () => {
	it.each([
		['report-only', 'ZA9999'],
		['report-only', 'ZA3020, unknown'],
		['receiver-roots', 'self.'],
		['receiver-roots', 'foo, cls.'],
	])('refuses %s containing %s', (key, value) => expect(checkOption(option(key), value).ok).toBe(false));

	it.each([
		['report-only', 'za3020, SEPARATE-IMPORT-GROUPS'],
		['receiver-roots', 'self.log, cls.db.*, *, Self.'],
		['guard-roots', 'self.'],
	])('accepts %s containing %s', (key, value) => expect(checkOption(option(key), value)).toEqual({ ok: true, value }));
});

describe('the formatter preset', () => {
	const preset: Config = { ...emptyConfig('error', 'stanza'), options: { 'last-word': 'formatter' } };

	it('keeps an explicit import group rule in the output', () => {
		expect(effectiveState(rule('ZA3020'), preset)).toBe('off');
		expect(written({ ...preset, rules: { ZA3020: 'error' } })).toContain('enable = ["ZA3020"]');
		expect(written({ ...preset, rules: { ZA3020: 'none' } })).not.toContain('disable');
	});

	it.each([
		['ZA3141', 'ZA3142'],
		['ZA3151', 'ZA3152'],
		['ZA3161', 'ZA3162'],
	])('swaps %s for %s before applying explicit choices', (separate, tight) => {
		expect(effectiveState(rule(separate), preset)).toBe('off');
		expect(effectiveState(rule(tight), preset)).toBe('error');
		expect(effectiveState(rule(tight), { ...preset, level: 'recommended' })).toBe('off');
		expect(effectiveState(rule(tight), { ...preset, options: { 'last-word': 'stanza' } })).toBe('off');

		const changed: Config = { ...preset, rules: { [separate]: 'error' } };

		expect(effectiveState(rule(tight), changed)).toBe('off');
		expect(tomlRuleLines(realPython, rule(separate), changed)).toEqual([`enable = ["${separate}"]`]);
		expect(written({ ...preset, rules: { [tight]: 'none' } })).toContain(`disable = ["${tight}"]`);
		expect(written({ ...preset, rules: { [tight]: 'error' } })).not.toContain('enable');
		expect(written({ ...preset, rules: { [separate]: 'error', [tight]: 'error' } })).toContain(`enable = ["${separate}", "${tight}"]`);
	});
});

describe('the [tool.stanza] table the page writes', () => {
	it('is an empty table while the form follows the level', () => {
		expect(written({})).toBe('[tool.stanza]\n');
		expect(written({ options: { 'return-gaps': 'multiline' } })).toBe('[tool.stanza]\n');
	});

	it('writes the level unless it is the default', () => {
		expect(written({ level: 'stanza' })).toBe('[tool.stanza]\nlevel = "stanza"\n');
		expect(written({ level: 'none' })).toBe('[tool.stanza]\nlevel = "none"\n');
		expect(written({ level: 'recommended' })).toBe('[tool.stanza]\n');
	});

	it('lists the rules it adds to the level in enable and the rules it removes in disable, by code', () => {
		const text = written({ level: 'minimal', rules: { ZA3009: 'error', ZA3001: 'none', ZA3012: 'error', ZA3051: 'none' } });
		expect(text).toBe(['[tool.stanza]', 'level = "minimal"', 'enable = ["ZA3012", "ZA3009"]', 'disable = ["ZA3051"]', ''].join('\n'));
	});

	it('writes no entry for a rule set to what the level gives, or disabled where the level leaves it off', () => {
		expect(written({ rules: { ZA3019: 'error', ZA3016: 'none' } })).toBe('[tool.stanza]\n');
	});

	it('writes the keys that differ from their default, as TOML', () => {
		const options = { 'max-loose-run-size': '5', exclude: 'migrations/**, build/', 'guard-roots': 'check_argument' };

		expect(written({ options })).toBe(
			['[tool.stanza]', 'exclude = ["migrations/**", "build/"]', 'guard-roots = ["check_argument"]', 'max-loose-run-size = 5', ''].join('\n'),
		);
	});

	it('enables an opt-in rule at every level, because no level holds it', () => {
		for (const level of ['none', 'minimal', 'recommended', 'stanza'] as const) {
			expect(written({ level, rules: { ZA3055: 'error' } })).toContain('enable = ["ZA3055"]');
		}

		expect(written({ level: 'stanza', rules: { ZA3055: 'none' } })).toBe(['[tool.stanza]', 'level = "stanza"', ''].join('\n'));
	});

	it('writes a number key as a number, only while it differs from its default', () => {
		expect(written({ options: { 'max-loose-run-size': '0' } })).toBe(['[tool.stanza]', 'max-loose-run-size = 0', ''].join('\n'));
		expect(written({ options: { 'max-loose-run-size': '3' } })).toBe('[tool.stanza]\n');
	});

	it('writes the formatter as a string, only while it differs from its default', () => {
		expect(written({ options: { formatter: 'black' } })).toBe(['[tool.stanza]', 'formatter = "black"', ''].join('\n'));
		expect(written({ options: { formatter: 'none' } })).toBe(['[tool.stanza]', 'formatter = "none"', ''].join('\n'));
		expect(written({ options: { formatter: 'ruff' } })).toBe(['[tool.stanza]', 'formatter = "ruff"', ''].join('\n'));
		expect(written({ options: { formatter: 'auto' } })).toBe('[tool.stanza]\n');
	});

	it('writes the default list of a key only when the visitor changes it', () => {
		expect(written({ options: { 'assertion-roots': option('assertion-roots').defaultValue! } })).toBe('[tool.stanza]\n');
		expect(written({ options: { 'assertion-roots': 'expect' } })).toBe('[tool.stanza]\nassertion-roots = ["expect"]\n');
	});

	it('writes the number of the call rules as a number, only while it differs from its default', () => {
		expect(written({ options: { 'named-argument-min-arguments': '3' } })).toBe('[tool.stanza]\nnamed-argument-min-arguments = 3\n');
		expect(written({ options: { 'named-argument-min-arguments': '0' } })).toBe('[tool.stanza]\nnamed-argument-min-arguments = 0\n');
		expect(written({ options: { 'named-argument-min-arguments': '4' } })).toBe('[tool.stanza]\n');
	});

	it('writes the words of the call rules as strings, only while they differ from their defaults', () => {
		const options = {
			'named-argument-match': 'require',
			'named-argument-literals': 'bool',
			'named-argument-methods': 'private',
		};

		expect(written({ options })).toBe(
			['[tool.stanza]', 'named-argument-literals = "bool"', 'named-argument-match = "require"', 'named-argument-methods = "private"', ''].join('\n'),
		);

		expect(written({ options: { 'named-argument-match': 'allow', 'named-argument-literals': 'keywords', 'named-argument-methods': 'all' } })).toBe(
			'[tool.stanza]\n',
		);
	});

	it('writes the sources as a list of strings, only while they differ from the three of the default', () => {
		expect(option('named-argument-sources').defaultValue).toBe('project, stdlib, installed');
		expect(written({ options: { 'named-argument-sources': 'project, stdlib, installed' } })).toBe('[tool.stanza]\n');
		expect(written({ options: { 'named-argument-sources': 'project' } })).toBe('[tool.stanza]\nnamed-argument-sources = ["project"]\n');

		expect(written({ options: { 'named-argument-sources': 'stdlib, installed' } })).toBe(
			'[tool.stanza]\nnamed-argument-sources = ["stdlib", "installed"]\n',
		);
	});

	it('writes the lists of globs and directories as strings', () => {
		expect(written({ options: { 'named-argument-ignore': 'log.*, print' } })).toBe('[tool.stanza]\nnamed-argument-ignore = ["log.*", "print"]\n');
		expect(written({ options: { 'source-roots': 'src, lib' } })).toBe('[tool.stanza]\nsource-roots = ["src", "lib"]\n');
	});

	it('escapes a quote and a backslash in a string, as a TOML basic string needs', () => {
		const backslash = String.fromCharCode(92);
		const text = written({ options: { exclude: `a"b, c${backslash}d` } });

		expect(text).toBe(`[tool.stanza]\nexclude = ["a${backslash}"b", "c${backslash}${backslash}d"]\n`);
	});
});

describe('the lines the preview shows for Python', () => {
	it('gives the list a rule joins, and the line of a key', () => {
		const config: Config = {
			...emptyConfig('error'),
			level: 'stanza',
			rules: { ZA3012: 'none', ZA3016: 'none' },
			options: { 'guard-roots': 'check_argument' },
		};

		expect(tomlRuleLines(realPython, rule('ZA3012'), config)).toEqual(['disable = ["ZA3012", "ZA3016"]']);
		expect(tomlRuleLines(realPython, rule('ZA3001'), config)).toEqual([]);
		expect(tomlOptionLines(option('guard-roots'), config)).toEqual(['guard-roots = ["check_argument"]']);
		expect(tomlOptionLines(option('exclude'), config)).toEqual([]);
		expect(tomlOptionLines(option('formatter'), { ...config, options: { formatter: 'black' } })).toEqual(['formatter = "black"']);
	});
});

describe('an explicit empty list in the [tool.stanza] table', () => {
	it.each(['assertion-roots', 'subscription-roots', 'named-argument-sources'])(
		'writes %s as a TOML empty array, though its default lists names',

		(key) => {
			expect(option(key).defaultValue).not.toBeNull();
			expect(written({ options: { [key]: '[]' } })).toBe(`[tool.stanza]\n${key} = []\n`);
			expect(tomlOptionLines(option(key), { ...emptyConfig('error'), options: { [key]: '[]' } })).toEqual([`${key} = []`]);
		},
	);

	it('keeps the other lists and the other keys beside it', () => {
		const options = { 'assertion-roots': '[]', 'guard-roots': 'check' };
		expect(written({ options })).toBe(['[tool.stanza]', 'assertion-roots = []', 'guard-roots = ["check"]', ''].join('\n'));
	});

	it('writes no line for a list whose default is already empty', () => {
		const options = { 'guard-roots': '[]', exclude: '[]', 'receiver-roots': '[]' };

		expect(option('guard-roots').defaultValue).toBeNull();
		expect(written({ options })).toBe('[tool.stanza]\n');
		expect(tomlOptionLines(option('guard-roots'), { ...emptyConfig('error'), options })).toEqual([]);
	});
});
