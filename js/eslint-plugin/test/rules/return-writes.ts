import assert from 'node:assert/strict';

import { Linter } from 'eslint';

import { createConfig, lines, readPresetRules } from '../helpers.ts';

const rules = { ...readPresetRules('stanza'), 'keep-jump-with-binding': 'error' } as const;

for (const returnGaps of ['unrelated', 'multiline-or-unrelated']) {
	for (const filename of ['effect.js', 'effect.ts']) {
		const config = createConfig(rules, { stanza: { returnGaps } });

		if (filename.endsWith('.js')) {
			delete config[0]!.languageOptions!.parser;
		}

		for (const jump of ['return el.x = 2;', 'return () => { el.onclick = null; };']) {
			const code = lines('function effect() {', 'log();', '', 'const el = ref.current;', '', jump, '}');
			const linter = new Linter();
			const messages = linter.verify(code, config, { filename });

			assert.deepEqual(
				messages.map((message) => message.ruleId),
				['stanza/keep-jump-with-binding'],
			);

			const result = linter.verifyAndFix(code, config, { filename });

			assert.equal(result.output, code.replace('\n\nreturn', '\nreturn'));
			assert.deepEqual(result.messages, []);
			assert.equal(linter.verifyAndFix(result.output, config, { filename }).fixed, false);
		}
	}
}
