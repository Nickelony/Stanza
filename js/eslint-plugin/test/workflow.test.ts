import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { describe, it } from 'node:test';

const workflow = readFileSync(new URL('../../../.github/workflows/js.yml', import.meta.url), 'utf8').split(/\r?\n/);

/** The quoted entries under `paths:` of an event in the `on:` block, which the workflow writes two spaces in and six deep. */
function pathFilter(event: string): string[] {
	const start = workflow.indexOf(`  ${event}:`);

	assert.notEqual(start, -1, `the workflow has a ${event} trigger`);

	const block = workflow.slice(start + 1);
	const end = block.findIndex((line) => /^ {0,2}\S/.test(line));

	return block
		.slice(0, end)
		.map((line) => /^ {6}- '([^']+)'$/.exec(line)?.[1])
		.filter((path) => path !== undefined);
}

function readPackage(path: string) {
	return JSON.parse(readFileSync(new URL(path, import.meta.url), 'utf8')) as {
		scripts: Record<string, string>;
		engines: { node: string };
	};
}

describe('the format scripts of the repository JS', () => {
	const packages = [
		{ path: '../package.json', script: '../format.mjs', fix: 'eslint --fix --fix-type layout src test' },
		{ path: '../../stylelint-config/package.json', script: '../format.mjs', fix: 'eslint --fix --fix-type layout .' },
		{ path: '../../../site/package.json', script: '../js/format.mjs', fix: 'oxlint --fix .' },
	];

	for (const { path, script, fix } of packages) {
		it(`run Prettier and the Stanza fix through the shared script in ${path}, so Stanza keeps the last word`, () => {
			const { scripts } = readPackage(path);

			assert.equal(scripts.format, `node ${script} "${fix}"`);
			assert.equal(scripts['format:check'], `node ${script} --check "${fix}"`);
		});
	}
});

describe('the JS workflow', () => {
	for (const event of ['push', 'pull_request']) {
		it(`filters a ${event} on the packages, the pages they read and the gate scripts`, () => {
			assert.deepEqual(pathFilter(event), [
				'js/**',
				'docs/js/**',
				'docs/csharp/rules/**',
				'docs/markup/rules/**',
				'verify.ps1',
				'.github/workflows/js.yml',
			]);
		});
	}

	it('runs the locked gates and selects separate compatibility and pack gates', () => {
		const gates = workflow.filter((line) => line.trim().startsWith('run: ./verify.ps1')).map((line) => line.trim());
		assert.deepEqual(gates, ['run: ./verify.ps1 -Only js,stylelint', 'run: ./verify.ps1 -Only js-compat', 'run: ./verify.ps1 -Only js-build']);
	});

	it('tests each packed package at its declared Node.js minimum and keeps the latest peers on the build runtime', () => {
		const plugin = readPackage('../package.json').engines.node;
		const config = readPackage('../../stylelint-config/package.json').engines.node;

		const rows = workflow.flatMap((line) => {
			const row = /^\s*-\s*\{\s*node: '([^']*)', eslint: '([^']*)', stylelint: '([^']*)'/.exec(line);
			return row ? [row.slice(1)] : [];
		});

		assert.deepEqual(rows, [
			[plugin.replace(/^>=/, ''), '9', ''],
			[config.replace(/^>=/, ''), '9', '17'],
			['', 'latest', 'latest'],
		]);
	});

	it('switches to the selected Node.js minimum after packing and before installing the tarballs', () => {
		const start = workflow.indexOf('  pack-smoke:');
		assert.notEqual(start, -1);

		const steps = workflow
			.slice(start)
			.join('\n')
			.split(/^\s*-\s+/m);

		const pack = steps.findLastIndex((step) => /^\s*npm pack /m.test(step));
		const install = steps.findIndex((step) => /^\s*npm install /m.test(step));

		assert.ok(pack >= 0 && install > pack);

		const setup = steps.slice(pack + 1, install).find((step) => /^uses:\s*actions\/setup-node@/.test(step));

		assert.ok(setup);
		assert.match(setup, /^\s*if:\s*matrix\.node\s*!=\s*''\s*$/m);
		assert.match(setup, /^\s*node-version:\s*\$\{\{\s*matrix\.node\s*\}\}\s*$/m);
	});
});
