import { blobUrl } from '../address/links.ts';
import { generatePyproject, tomlOptionLines, tomlRuleLines } from '../writers/toml.ts';

import type { Language } from './language.ts';

const enabled = 'stanza-py reports what the rule finds, and fix writes it.';

export const python: Language = {
	id: 'python',
	title: 'Python Stanza configurator',

	description:
		'Pick a level for the Python Stanza rules, tune each rule and key, see the code before and after, and copy the [tool.stanza] table of your pyproject.toml.',

	pageHost: 'on GitHub',
	docs: { lead: 'The rule pages are in the', name: 'repository', href: `${blobUrl}/docs/python/rules` },
	ruleFilterPlaceholder: 'Filter rules by ID or name',
	formatterPicker: false,
	severities: [],
	defaultSeverity: 'error',
	severityHints: {},

	levelHints: {
		minimal:
			'Applies the blank-line cap and adds a blank line below a class docstring. Removes padding below a decorator, below a block header, before a clause keyword and between single-line list elements.',

		recommended: 'Minimal, plus a blank line after imports and no blank line between a function docstring and its body. This is the default.',

		stanza:
			'Recommended, plus the file header, region markers, closing region marker names, empty regions and suppression blocks. Stanza groups runs and members, keeps a guard with its binding and lays out multi-line constructs and two-unit bodies. It separates multi-line case clauses and keeps single-line case clauses together. It adds await, yield, assignment, guard, jump, comment, type, subscription, base call, import group and separating element rules, and rules that gather loose runs and name call arguments. last-word = "formatter" turns off import group separation and picks the tight element rules.',

		none: 'Enables no rule. Enable rules one by one below.',
	},

	elsewhere: null,

	// Python Stanza reports no severity, so a rule is enabled or disabled, and the labels of the severities it lacks never show.
	ruleSettings: ['error', 'none'],
	severityLabels: { error: 'Enabled', warning: 'Enabled', suggestion: 'Enabled', silent: 'Enabled', none: 'Disabled' },
	stateLabels: { error: 'Enabled', warning: 'Enabled', suggestion: 'Enabled', silent: 'Enabled', none: 'Disabled', off: 'Off' },

	statusText: {
		error: enabled,
		warning: enabled,
		suggestion: enabled,
		silent: enabled,
		none: 'Disabled: the rule reports nothing.',
		off: 'Off at this level: the rule reports nothing until enable lists it.',
	},

	replacedText: (opposite) => `Off: ${opposite} is enabled and owns the gap, so the rule reports nothing unless enable lists it too.`,

	outputs: [
		{
			title: 'pyproject.toml',
			note: 'the [tool.stanza] table',
			label: 'Generated [tool.stanza] table',
			syntax: 'toml',
			compact: false,
			empty: null,
			file: { name: 'pyproject-stanza.toml', hint: 'The file holds only the table, which you copy into your pyproject.toml.' },
			tools: false,
			write: generatePyproject,
		},
	],

	ruleLines: tomlRuleLines,
	optionLines: (_catalog, option, config) => tomlOptionLines(option, config),
};
