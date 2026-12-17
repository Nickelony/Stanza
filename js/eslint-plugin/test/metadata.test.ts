import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { it } from 'node:test';

import { readSharedSettings, settingTable } from '../src/analysis/environment.ts';
import { configs, rules } from '../src/index.ts';
import { optInRules } from '../src/presets.ts';

const metadata = JSON.parse(readFileSync(new URL('../dist/metadata.json', import.meta.url), 'utf8'));

it('keeps the metadata of the build in step with the registered rules and presets', () => {
	assert.deepEqual(Object.keys(metadata.rules), Object.keys(rules));
	assert.deepEqual(metadata.optIn, optInRules);

	for (const level of ['none', 'minimal', 'recommended', 'stanza'] as const) {
		assert.deepEqual(metadata.presets[level], configs[level].rules);
	}

	for (const [name, { meta }] of Object.entries(rules)) {
		assert.deepEqual(metadata.rules[name].schema, meta.schema, name);
		assert.deepEqual(metadata.rules[name].defaults, meta.defaultOptions, name);
		assert.equal(metadata.rules[name].opposite, meta.docs?.opposite, name);
	}
});

it('offers the defaults, choices and bounds the plugin reads', () => {
	const settings = readSharedSettings({});
	assert.deepEqual(Object.keys(metadata.settings).sort(), Object.keys(settings).sort());

	for (const [key, value] of Object.entries(settings)) {
		const setting = metadata.settings[key];
		const read = (given: unknown) => readSharedSettings({ stanza: { [key]: given } })[key as keyof typeof settings];

		assert.deepEqual(setting.defaultValue, value instanceof Set ? [...value] : value, key);
		assert.deepEqual(read(setting.defaultValue), value, key);

		if (typeof value === 'string') {
			const source = settingTable[key as keyof typeof settingTable];

			assert.ok('choices' in source, key);
			assert.deepEqual(setting.choices, source.choices, key);
			assert.ok(setting.choices.includes(value));

			for (const choice of setting.choices) {
				assert.equal(read(choice), choice);
			}

			assert.throws(() => read('unknown'));
		}

		if (typeof value === 'number') {
			assert.equal(read(setting.min), setting.min);
			assert.equal(read(setting.max), setting.max);
			assert.throws(() => read(setting.min - 1));
			assert.throws(() => read(setting.max + 1));
		}
	}
});
