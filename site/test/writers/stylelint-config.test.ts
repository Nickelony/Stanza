import { describe, expect, it } from 'vitest';

import { emptyConfig, rulesSetAgainstLevel, withLevel, withRowSetting, type Config } from '../../src/state/config.ts';
import { generateEslintConfig } from '../../src/writers/eslint-config.ts';
import { generateStylelintConfig, stylelintRuleLines } from '../../src/writers/stylelint-config.ts';
import { realJavascript } from '../fixtures.ts';

const configFor = (changes: Partial<Config>): Config => ({ ...emptyConfig('error'), ...changes });
const written = (changes: Partial<Config>): string => generateStylelintConfig(realJavascript, configFor(changes));
const rule = (id: string) => realJavascript.rules.find((candidate) => candidate.id === id)!;

describe('the stylelint.config.mjs the JS page writes', () => {
	it('extends stylelint-config-stanza and writes nothing else while the form leaves the CSS rules on', () => {
		expect(written({})).toBe(['export default {', "\textends: ['stylelint-config-stanza'],", '};', ''].join('\n'));
		expect(written({ level: 'none', rules: { 'separate-await-runs': 'none' } })).toBe(written({}));
	});

	it('writes null for a rule the visitor turns off, in the order of the config', () => {
		expect(written({ rules: { 'declaration-empty-line-before': 'none', 'rule-empty-line-before': 'none' } })).toBe(
			[
				'export default {',
				"\textends: ['stylelint-config-stanza'],",
				'\trules: {',
				"\t\t'rule-empty-line-before': null,",
				"\t\t'declaration-empty-line-before': null,",
				'\t},',
				'};',
				'',
			].join('\n'),
		);
	});

	it('leaves the CSS rules out of the eslint.config.mjs, which stays what it is without them', () => {
		const off = configFor({ rules: { 'rule-empty-line-before': 'none' }, stylelintConfig: true });

		expect(generateEslintConfig(realJavascript, off)).toBe(generateEslintConfig(realJavascript, configFor({})));
		expect(generateEslintConfig(realJavascript, off)).not.toContain('empty-line-before');
	});

	it('shows in the status box the entry of a rule that is off, and none for a rule that is on', () => {
		const off = configFor({ rules: { 'rule-empty-line-before': 'none' } });

		expect(stylelintRuleLines(rule('rule-empty-line-before'), off)).toEqual(["'rule-empty-line-before': null,"]);
		expect(stylelintRuleLines(rule('at-rule-empty-line-before'), off)).toEqual([]);
	});
});

describe('the Stylelint config checkbox', () => {
	it('is ticked by a CSS rule that the visitor sets apart from its default, and by nothing else', () => {
		const start = configFor({});

		expect(withRowSetting(start, rule('rule-empty-line-before'), 'none').stylelintConfig).toBe(true);
		expect(withRowSetting(start, rule('rule-empty-line-before'), 'default').stylelintConfig).toBe(false);
		expect(withRowSetting(start, rule('separate-await-runs'), 'none').stylelintConfig).toBe(false);
	});

	it('stays unticked once the visitor unticks it, and the CSS rule keeps its setting', () => {
		const ticked = withRowSetting(configFor({}), rule('rule-empty-line-before'), 'none');
		const unticked = { ...ticked, stylelintConfig: false };

		expect(withRowSetting(unticked, rule('separate-await-runs'), 'none')).toMatchObject({
			stylelintConfig: false,
			rules: { 'rule-empty-line-before': 'none', 'separate-await-runs': 'none' },
		});
	});
});

describe('a level the visitor picks on the JS page', () => {
	it('drops the rules of JS Stanza the visitor set, and keeps the CSS rules, which follow no level', () => {
		const config = configFor({ rules: { 'rule-empty-line-before': 'none', 'separate-await-runs': 'error' }, stylelintConfig: true });

		expect(rulesSetAgainstLevel(realJavascript, config).map((entry) => entry.id)).toEqual(['separate-await-runs']);
		expect(withLevel(config, 'strong', realJavascript)).toEqual({ ...config, level: 'strong', rules: { 'rule-empty-line-before': 'none' } });
	});
});
