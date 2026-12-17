import { writeFileSync } from 'node:fs';

import { configs, rules } from './index.ts';
import { optInRules } from './presets.ts';

import { settingTable } from './analysis/environment.ts';

/** The site reads only data, so a preset contributes its entries without the plugin that links back to it. */
const metadata = {
	presets: {
		none: configs.none.rules,
		minimal: configs.minimal.rules,
		recommended: configs.recommended.rules,
		stanza: configs.stanza.rules,
	},

	optIn: optInRules,

	rules: Object.fromEntries(
		Object.entries(rules).map(([name, { meta }]) => [name, { schema: meta.schema, defaults: meta.defaultOptions, opposite: meta.docs?.opposite }]),
	),

	settings: Object.fromEntries(
		Object.entries(settingTable).map(([key, setting]) => [
			key,
			setting.defaultValue instanceof Set ? { defaultValue: [...setting.defaultValue] } : setting,
		]),
	),
};

writeFileSync(new URL('metadata.json', import.meta.url), JSON.stringify(metadata));
