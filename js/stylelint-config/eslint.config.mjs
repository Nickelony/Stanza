import js from '@eslint/js';

import stanza from '../eslint-plugin/dist/index.js';

// The package lints its own files with the Stanza preset of the plugin in ../eslint-plugin, so that package must be built first.
export default [
	{ ignores: ['node_modules/**'] },
	js.configs.recommended,
	stanza.configs.stanza,
	{ rules: { curly: ['error', 'all'], 'stanza/keep-statement-runs-together': 'error', 'stanza/keep-member-runs-together': 'error' } },
];
