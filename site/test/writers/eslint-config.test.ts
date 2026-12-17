import { createRequire } from 'node:module';

import stanza from 'eslint-plugin-stanza';
import { describe, expect, it } from 'vitest';

import { emptyConfig, type Config } from '../../src/state/config.ts';
import { optionId } from '../../src/state/model.ts';
import { eslintOptionLines, eslintRuleLines, generateEslintConfig } from '../../src/writers/eslint-config.ts';
import { realJavascript } from '../fixtures.ts';

const header = [
	"import prettier from 'eslint-config-prettier';",
	"import stanza from 'eslint-plugin-stanza';",
	"import tseslint from 'typescript-eslint';",
	'',
	'export default [',
	"\t{ files: ['**/*.{ts,tsx,mts,cts,jsx}'], languageOptions: { parser: tseslint.parser } },",
	'\tprettier,',
];

const configFor = (changes: Partial<Config>): Config => ({ ...emptyConfig('error'), ...changes });
const written = (changes: Partial<Config>): string => generateEslintConfig(realJavascript, configFor(changes));
const rule = (id: string) => realJavascript.rules.find((candidate) => candidate.id === id)!;
const option = (id: string) => realJavascript.options.find((candidate) => optionId(candidate) === id)!;

/** The identity of the option that the entry of a rule takes under the key. */
const own = (ruleId: string, key: string): string => `${ruleId}.${key}`;
const typeImports = own('separate-import-groups', 'typeImports');
const maxLooseRunSize = 'maxLooseRunSize';

describe('the eslint.config.mjs the page writes', () => {
	it('sets the parser for TS, TSX and JSX and loads the chosen preset after eslint-config-prettier', () => {
		expect(written({})).toBe([...header, '\tstanza.configs.recommended,', '];', ''].join('\n'));

		for (const level of ['none', 'minimal', 'stanza'] as const) {
			expect(written({ level })).toContain(`\tstanza.configs.${level},\n];`);
		}
	});

	it('writes a rule the visitor sets apart from the level', () => {
		const text = written({ level: 'stanza', rules: { 'separate-guard-clauses': 'none', 'separate-directives': 'warning' } });

		expect(text).toBe(
			[
				...header,
				'\tstanza.configs.stanza,',
				'\t{',
				'\t\trules: {',
				"\t\t\t'stanza/separate-guard-clauses': 'off',",
				"\t\t\t'stanza/separate-directives': 'warn',",
				'\t\t},',
				'\t},',
				'];',
				'',
			].join('\n'),
		);
	});

	it('enables a rule the level leaves off, and gives the preset no entry for a rule set to what the level gives', () => {
		const text = written({ level: 'minimal', rules: { 'separate-await-runs': 'error', 'collapse-extra-blank-lines': 'error' } });

		expect(text).toContain("\t\t\t'stanza/separate-await-runs': 'error',");
		expect(text).not.toContain('collapse-extra-blank-lines');
		expect(written({ level: 'none', rules: { 'separate-jump-statements': 'none' } })).toBe(written({ level: 'none' }));
	});

	it('enables an opt-in rule with an entry of its own at every level, because no preset holds it', () => {
		for (const id of ['keep-statement-runs-together', 'keep-member-runs-together']) {
			for (const level of ['none', 'minimal', 'recommended', 'stanza'] as const) {
				expect(written({ level, rules: { [id]: 'error' } })).toContain(`\t\t\t'stanza/${id}': 'error',`);
			}

			expect(written({ level: 'stanza', rules: { [id]: 'warning' } })).toContain(`'stanza/${id}': 'warn',`);
			expect(written({ level: 'stanza', rules: { [id]: 'none' } })).toBe(written({ level: 'stanza' }));
			expect(written({ level: 'stanza' })).not.toContain(id);
		}

		const both = written({ level: 'stanza', rules: { 'keep-statement-runs-together': 'error', 'keep-member-runs-together': 'error' } });

		expect(both).toContain("\t\t\t'stanza/keep-statement-runs-together': 'error',\n\t\t\t'stanza/keep-member-runs-together': 'error',");
	});

	it('needs no entry for single-line object members at Stanza, and writes one at Minimal', () => {
		expect(written({ level: 'stanza', rules: { 'keep-single-line-object-members-together': 'error' } })).not.toContain(
			'keep-single-line-object-members-together',
		);

		expect(written({ level: 'minimal', rules: { 'keep-single-line-object-members-together': 'error' } })).toContain(
			"'stanza/keep-single-line-object-members-together': 'error',",
		);
	});

	it('writes every rule of the level at warn while the severity is warning, because each preset rule is an error', () => {
		const lines = written({ level: 'recommended', severity: 'warning' }).split('\n');
		const enabled = realJavascript.rules.filter((rule) => rule.level === 'minimal' || rule.level === 'recommended');

		for (const { id } of enabled) {
			expect(lines).toContain(`\t\t\t'stanza/${id}': 'warn',`);
		}

		expect(lines.filter((line) => line.includes("'stanza/"))).toHaveLength(enabled.length);
	});

	it('writes the tight half of a pair alone while the preset holds the separating half, because the plugin gives the gap to the tight half', () => {
		const tight = 'keep-multi-line-switch-cases-together';

		expect(rule('separate-multi-line-switch-cases').opposite).toBe(tight);

		expect(written({ level: 'stanza', rules: { [tight]: 'error' } })).toBe(
			[...header, '\tstanza.configs.stanza,', '\t{', '\t\trules: {', `\t\t\t'stanza/${tight}': 'error',`, '\t\t},', '\t},', '];', ''].join('\n'),
		);

		expect(
			eslintRuleLines(realJavascript, rule('separate-multi-line-switch-cases'), configFor({ level: 'stanza', rules: { [tight]: 'error' } })),
		).toEqual([]);
	});

	it('writes the separating half of a pair as the level gives it while the tight half is enabled, whatever the severity', () => {
		const lines = written({ level: 'stanza', severity: 'warning', rules: { 'keep-multi-line-switch-cases-together': 'warning' } }).split('\n');

		expect(lines).toContain("\t\t\t'stanza/keep-multi-line-switch-cases-together': 'warn',");
		expect(lines).toContain("\t\t\t'stanza/keep-single-line-switch-cases-together': 'warn',");

		const stanza = written({ level: 'stanza', severity: 'warning', rules: { 'keep-multi-line-jsx-children-together': 'error' } });

		expect(stanza).toContain("\t\t\t'stanza/separate-multi-line-jsx-children': 'warn',");
		expect(stanza).toContain("\t\t\t'stanza/keep-multi-line-jsx-children-together': 'error',");
	});

	it('preserves an explicit separating half even when it matches the preset, and writes an explicit off', () => {
		const tight = { 'keep-multi-line-switch-cases-together': 'error' } as const;

		expect(written({ level: 'stanza', rules: { ...tight, 'separate-multi-line-switch-cases': 'error' } })).toContain(
			"'stanza/separate-multi-line-switch-cases': 'error',",
		);

		expect(written({ level: 'stanza', rules: { ...tight, 'separate-multi-line-switch-cases': 'none' } })).toContain(
			"\t\t\t'stanza/separate-multi-line-switch-cases': 'off',",
		);
	});

	it('writes the options of a rule that differ from its default', () => {
		const text = written({ level: 'stanza', options: { [typeImports]: 'true' } });

		expect(text).toContain("\t\t\t'stanza/separate-import-groups': ['error', { typeImports: true }],");
		expect(written({ level: 'stanza', options: { [typeImports]: 'false' } })).toBe(written({ level: 'stanza' }));
	});

	it('writes an option at the Stanza level in the entry of its rule, with the severity of the rule', () => {
		expect(written({ level: 'stanza', options: { [typeImports]: 'true' } })).toContain("['error', { typeImports: true }],");
		expect(written({ level: 'stanza', severity: 'warning', options: { [typeImports]: 'true' } })).toContain("['warn', { typeImports: true }],");
	});

	it('writes a word option of a rule quoted, and leaves the default word out', () => {
		const padding = own('separate-region-markers', 'regionPadding');

		expect(option(padding)).toMatchObject({ kind: 'enum', defaultValue: 'padded', choices: ['padded', 'tight'] });

		expect(written({ level: 'stanza', options: { [padding]: 'tight' } })).toContain(
			"			'stanza/separate-region-markers': ['error', { regionPadding: 'tight' }],",
		);

		expect(written({ level: 'stanza', options: { [padding]: 'padded' } })).toBe(written({ level: 'stanza' }));
	});

	it('leaves the options of a rule that is off out', () => {
		const text = written({ level: 'stanza', rules: { 'separate-import-groups': 'none' }, options: { [typeImports]: 'true' } });

		expect(text).toContain("'stanza/separate-import-groups': 'off',");
		expect(text).not.toContain('typeImports');
	});

	it('writes the settings the rules share under settings.stanza, as lists of strings', () => {
		const text = written({ options: { assertionRoots: 'expect, should', testRoots: 'describe, it' } });

		const block = [
			'\t\tsettings: {',
			'\t\t\tstanza: {',
			"\t\t\t\tassertionRoots: ['expect', 'should'],",
			"\t\t\t\ttestRoots: ['describe', 'it'],",
			'\t\t\t},',
			'\t\t},',
		];

		expect(text).toContain(block.join('\n'));
		expect(written({ options: { assertionRoots: option('assertionRoots').defaultValue! } })).toBe(written({}));
	});

	it('writes the guard roots under settings.stanza, once, whatever rules read them', () => {
		const text = written({ level: 'stanza', options: { guardRoots: 'check, invariant' } });

		expect(text.match(/guardRoots/g)).toHaveLength(1);
		expect(text).toContain("\t\t\tstanza: {\n\t\t\t\tguardRoots: ['check', 'invariant'],\n\t\t\t},");
		expect(text).not.toContain("'stanza/separate-guard-clauses'");
		expect(text).not.toContain("'stanza/separate-base-call'");
		expect(written({ level: 'stanza', options: { guardRoots: option('guardRoots').defaultValue! } })).toBe(written({ level: 'stanza' }));
	});

	it('writes the limit of a loose run under settings.stanza, once, and not in the entry of a rule', () => {
		const text = written({ level: 'stanza', options: { [maxLooseRunSize]: '5' } });

		expect(text).toContain('\t\tsettings: {\n\t\t\tstanza: {\n\t\t\t\tmaxLooseRunSize: 5,\n\t\t\t},\n\t\t},');
		expect(text.match(/maxLooseRunSize/g)).toHaveLength(1);
		expect(text).not.toContain('rules:');
		expect(written({ level: 'stanza', options: { [maxLooseRunSize]: '0' } })).toContain('maxLooseRunSize: 0,');
		expect(written({ level: 'stanza', severity: 'warning', options: { [maxLooseRunSize]: '5' } })).toContain('maxLooseRunSize: 5,');
	});

	it('writes the limit only while it differs from the default', () => {
		expect(written({ level: 'stanza', options: { [maxLooseRunSize]: option(maxLooseRunSize).defaultValue! } })).toBe(written({ level: 'stanza' }));
		expect(written({ level: 'stanza' })).not.toContain('maxLooseRunSize');
	});

	it('writes the limit whether or not a rule that gathers loose runs is enabled, because the setting belongs to no rule', () => {
		const options = { [maxLooseRunSize]: '5' };

		expect(written({ level: 'recommended', options })).toContain('maxLooseRunSize: 5,');

		expect(written({ level: 'stanza', rules: { 'gather-loose-statements': 'none', 'gather-loose-members': 'none' }, options })).toContain(
			'maxLooseRunSize: 5,',
		);
	});

	it('writes the settings in the order of their keys, the limit beside the roots', () => {
		const text = written({ level: 'stanza', options: { [maxLooseRunSize]: '5', guardRoots: 'check', assertionRoots: 'expect' } });
		expect(text).toContain("\t\t\t\tassertionRoots: ['expect'],\n\t\t\t\tguardRoots: ['check'],\n\t\t\t\tmaxLooseRunSize: 5,\n");
	});

	it('sets each list rule independently over a preset', () => {
		const text = written({
			level: 'stanza',

			rules: {
				'keep-single-line-object-members-together': 'none',
				'separate-multi-line-object-members': 'warning',
				'separate-multi-line-arguments': 'none',
			},
		});

		expect(text).toContain("'stanza/keep-single-line-object-members-together': 'off',");
		expect(text).toContain("'stanza/separate-multi-line-object-members': 'warn',");
		expect(text).toContain("'stanza/separate-multi-line-arguments': 'off',");
		expect(text).not.toContain('keep-single-line-arguments-together');
	});

	it('keeps the option of a rule at its severity and drops it while the rule is off', () => {
		const options = { [typeImports]: 'true' };

		expect(written({ level: 'stanza', severity: 'warning', options })).toContain("'stanza/separate-import-groups': ['warn', { typeImports: true }],");

		const off = written({ level: 'stanza', rules: { 'separate-import-groups': 'none' }, options });

		expect(off).toContain("'stanza/separate-import-groups': 'off',");
		expect(off).not.toContain('typeImports');
	});

	it('escapes a quote and a backslash in a value, so the file stays valid JavaScript', () => {
		const backslash = String.fromCharCode(92);
		const text = written({ options: { assertionRoots: `it's, a${backslash}b` } });

		expect(text).toContain(`assertionRoots: ['it${backslash}'s', 'a${backslash}${backslash}b'],`);
	});

	it.each([
		['js', ''],
		['ts', ' id: number = 1; '],
		['jsx', ' view = <div />; '],
		['tsx', ' view: object = <div />; '],
	])('checks and fixes a .%s file with the generated preset', (extension, member) => {
		const fromPlugin = createRequire(new URL('../../../js/eslint-plugin/package.json', import.meta.url));
		const { Linter } = fromPlugin('eslint');

		const linter = new Linter({ configType: 'flat' });

		const body = written({ severity: 'warning', options: { assertionRoots: 'expect' } })
			.replace(/^import .*;\n/gm, '')
			.replace('export default', 'return');

		const entries = new Function('prettier', 'stanza', 'tseslint', body)({}, stanza, fromPlugin('typescript-eslint'));
		const filename = 'src/order.' + extension;
		const declaration = 'export class Order {' + member + '}\n';
		const source = '/** Order. */\n\n' + declaration;
		const fixed = '/** Order. */\n' + declaration;

		expect(linter.verify(source, entries, filename)).toMatchObject([{ ruleId: 'stanza/keep-jsdoc-block-with-declaration', severity: 1 }]);
		expect(linter.verifyAndFix(source, entries, { filename })).toMatchObject({ fixed: true, output: fixed, messages: [] });
		expect(linter.verifyAndFix(fixed, entries, { filename })).toMatchObject({ fixed: false, output: fixed, messages: [] });
	});
});

describe('the lines the preview shows for JS', () => {
	it('gives the entry of the rule for the rule and for the option it takes', () => {
		const config = configFor({ level: 'stanza', options: { [typeImports]: 'true' } });
		const entry = "'stanza/separate-import-groups': ['error', { typeImports: true }],";

		expect(eslintRuleLines(realJavascript, rule('separate-import-groups'), config)).toEqual([entry]);
		expect(eslintOptionLines(realJavascript, option(typeImports), config)).toEqual([entry]);
		expect(eslintOptionLines(realJavascript, option(maxLooseRunSize), config)).toEqual([]);
	});

	it('gives the limit of a loose run and the guard roots as settings, and nothing for the rules that read them', () => {
		const limit = configFor({ level: 'stanza', options: { [maxLooseRunSize]: '5' } });

		expect(eslintOptionLines(realJavascript, option(maxLooseRunSize), limit)).toEqual(['maxLooseRunSize: 5,']);
		expect(eslintRuleLines(realJavascript, rule('gather-loose-statements'), limit)).toEqual([]);
		expect(eslintRuleLines(realJavascript, rule('gather-loose-members'), limit)).toEqual([]);

		expect(eslintOptionLines(realJavascript, option('guardRoots'), configFor({ options: { guardRoots: 'check' } }))).toEqual([
			"guardRoots: ['check'],",
		]);
	});

	it('gives the setting for a setting, and nothing for a rule the level gives as written', () => {
		const config = configFor({ options: { assertionRoots: 'expect' } });

		expect(eslintOptionLines(realJavascript, option('assertionRoots'), config)).toEqual(["assertionRoots: ['expect'],"]);
		expect(eslintRuleLines(realJavascript, rule('separate-directives'), configFor({}))).toEqual([]);
	});
});

describe('an explicit empty list in the eslint.config.mjs', () => {
	it('writes assertionRoots as an empty array under settings.stanza, though its default lists names', () => {
		expect(option('assertionRoots').defaultValue).not.toBeNull();

		const text = written({ options: { assertionRoots: '[]' } });

		expect(text).toContain('\t\tsettings: {\n\t\t\tstanza: {\n\t\t\t\tassertionRoots: [],\n\t\t\t},\n\t\t},');
	});

	it('writes no entry for a list whose default is already empty', () => {
		expect(option('receiverRoots').defaultValue).toBeNull();
		expect(eslintOptionLines(realJavascript, option('receiverRoots'), configFor({ options: { receiverRoots: '[]' } }))).toEqual([]);
		expect(written({ options: { receiverRoots: '[]' } })).not.toContain('receiverRoots');
	});

	it('writes it for an option beside a list of names', () => {
		const text = written({ options: { assertionRoots: '[]', testRoots: 'describe, it' } });

		expect(text).toContain('\t\t\t\tassertionRoots: [],');
		expect(text).toContain("\t\t\t\ttestRoots: ['describe', 'it'],");
	});
});
