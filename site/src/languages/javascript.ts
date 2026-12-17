import { blobUrl } from '../address/links.ts';
import { isStylelintRule } from '../state/model.ts';
import { eslintOptionLines, eslintRuleLines, generateEslintConfig } from '../writers/eslint-config.ts';
import { generateStylelintConfig, stylelintRuleLines } from '../writers/stylelint-config.ts';

import type { Language } from './language.ts';

const warn = 'Reports as a warning, which fails the run only under --max-warnings.';

export const javascript: Language = {
	id: 'js',
	title: 'JS Stanza configurator',

	description:
		'Pick a level and a severity for the JS Stanza ESLint rules, tune each rule and option, see the code before and after, and copy the eslint.config.mjs that loads them and the stylelint.config.mjs of the CSS rules.',

	pageHost: 'on GitHub',
	docs: { lead: 'The rule pages are in the', name: 'repository', href: `${blobUrl}/docs/js/rules` },
	ruleFilterPlaceholder: 'Filter rules by name',
	formatterPicker: false,
	severities: ['warning', 'error'],
	defaultSeverity: 'error',

	severityHints: {
		warning: 'ESLint reports the rules and exits with 0 unless --max-warnings is set.',
		error: 'ESLint reports the rules and exits with 1.',
	},

	levelHints: {
		minimal:
			'Removes extra blank lines, gaps between single-line declarators or stacked case labels, and gaps between a JSDoc block or decorator and its declaration.',

		recommended: 'Minimal, plus a blank line after the file header and after imports, following the Google style guides.',

		stanza:
			'Recommended, plus the shebang, directives, region markers, closing region marker names, empty regions and suppression blocks. Stanza groups runs, members, tests, documented siblings and commented siblings. It lays out two-unit bodies, multi-line constructs, single-line switch cases, multi-line switch cases, single-line list elements, multi-line list elements, multi-line declarators and JSX children. It adds import group, await, yield, assignment, guard, base call, jump and modifier rules, and rules that gather loose runs. The prettier config turns the separating declarator rule off.',

		none: 'Registers the plugin and enables no rule of JS Stanza; enable rules one by one below. No level enables the opt-in rules.',
	},

	elsewhere: null,
	ruleSettings: ['error', 'warning', 'none'],
	severityLabels: { error: 'Error', warning: 'Warn', suggestion: 'Warn', silent: 'Warn', none: 'Off (Disabled)' },
	stateLabels: { error: 'Error', warning: 'Warn', suggestion: 'Warn', silent: 'Warn', none: 'Disabled', off: 'Off' },

	statusText: {
		error: 'Reports as an error, which makes ESLint exit with 1.',
		warning: warn,
		suggestion: warn,
		silent: warn,
		none: 'Disabled: the rule is off and reports nothing.',
		off: 'Off at this level: the rule reports nothing until an entry enables it.',
	},

	replacedText: (opposite) => `Off: ${opposite} is enabled and owns the gap, so the rule reports nothing there.`,

	outputs: [
		{
			title: 'eslint.config.mjs',
			note: 'needs eslint-config-prettier and typescript-eslint',
			label: 'Generated eslint.config.mjs',
			syntax: 'js',
			compact: false,
			empty: null,
			file: { name: 'eslint.config.mjs', hint: null },
			tools: false,
			write: generateEslintConfig,
		},

		{
			title: 'stylelint.config.mjs',
			note: 'for the CSS rules',
			label: 'Generated stylelint.config.mjs',
			syntax: 'js',
			compact: true,
			empty: null,
			file: { name: 'stylelint.config.mjs', hint: null },
			tools: false,

			toggle: {
				field: 'stylelintConfig',
				label: 'Stylelint config',
				hint: 'Add the stylelint.config.mjs that extends stylelint-config-stanza and turns off the CSS rules you turn off.',
			},

			write: generateStylelintConfig,
		},
	],

	ruleLines: (catalog, rule, config) => (isStylelintRule(rule) ? stylelintRuleLines(rule, config) : eslintRuleLines(catalog, rule, config)),
	optionLines: eslintOptionLines,
};
