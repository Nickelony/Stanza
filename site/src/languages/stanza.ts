import { blobUrl } from '../address/links.ts';
import { generateToml, tomlOptionLines, tomlRuleLines } from '../writers/toml.ts';

import type { Language } from './language.ts';

function stanza(id: 'rust' | 'lua', levelHints: NonNullable<Language['levelHints']>): Language {
	const name = id === 'rust' ? 'Rust' : 'Lua';
	const enabled = `${id === 'rust' ? 'stanza-rs' : 'stanza-lua'} reports what the rule finds, and fix writes it.`;
	const labels = { error: 'Enabled', warning: 'Enabled', suggestion: 'Enabled', silent: 'Enabled', none: 'Disabled' };

	return {
		id,
		title: `Stanza configurator for ${name}`,
		description: `Pick a level for ${name}, see the code before and after each fix, and copy the [${id}] table into stanza.toml.`,
		pageHost: 'on GitHub',
		docs: { lead: 'The rule pages are in the', name: 'repository', href: `${blobUrl}/docs/${id}/rules` },
		ruleFilterPlaceholder: 'Filter rules by name',
		formatterPicker: false,
		severities: [],
		defaultSeverity: 'error',
		severityHints: {},
		levelHints,
		elsewhere: null,
		ruleSettings: ['error', 'none'],
		severityLabels: labels,
		stateLabels: { ...labels, off: 'Off' },

		statusText: {
			error: enabled,
			warning: enabled,
			suggestion: enabled,
			silent: enabled,
			none: 'Disabled. The rule reports nothing.',
			off: 'Off at this level. Choose Enabled to turn it on.',
		},

		outputs: [
			{
				title: 'stanza.toml',
				note: `the [${id}] table`,
				label: `Generated [${id}] table`,
				syntax: 'toml',
				compact: false,
				empty: null,
				file: { name: 'stanza.toml', hint: `The file holds only the [${id}] table. Keep the other table if the file has one.` },
				tools: false,
				write: (catalog, config) => generateToml(id, catalog, config),
			},
		],

		ruleLines: tomlRuleLines,
		optionLines: (_catalog, option, config) => tomlOptionLines(option, config),
	};
}

const none = 'Enables no rule. Enable rules one by one below. No level enables the opt-in rules.';

export const rust = stanza('rust', {
	none,
	minimal: 'Removes extra blank lines and block padding and keeps doc comments and attributes with their items.',
	recommended: 'The default. Enables the same rules as Minimal.',

	stanza:
		'Recommended, plus the file header, imports, import groups, region markers, empty regions and closing region names. Groups declarations, calls, assertions, assignments, awaits and local functions. Sets apart guards, jumps, multi-line constructs, fields, variants and match arms, item groups, visibility groups, documented fields and variants, documented siblings, commented siblings and multi-line elements. Keeps single-line elements, single-line match arms, two-unit bodies and loose runs together.',
});

export const lua = stanza('lua', {
	none,
	minimal: 'Removes extra blank lines and block padding and keeps doc comments with the code they document.',
	recommended: 'The default. Adds a blank line after the imports that open a file.',

	stanza:
		'Recommended, plus the file header, region markers, empty regions, closing region names and suppression blocks. Groups declarations, calls, assertions, assignments and local functions. Sets apart guards, jumps, multi-line constructs, documented siblings, commented siblings and multi-line table fields. Keeps single-line elements, two-unit bodies and loose runs together.',
});
