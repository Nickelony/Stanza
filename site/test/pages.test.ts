import { existsSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';

import { describe, expect, it } from 'vitest';

import { catalogReaders } from '../build/catalogs.ts';
import { previewImages } from '../build/preview.ts';
import { jsSourcePaths } from '../build/readers/source.ts';

import { repositoryRoot } from './fixtures.ts';

/** The preview images are read by the preview plugin rather than by the extraction, so `sourcePaths` does not list them. */
const previewPaths = Object.values(previewImages).map((image) => `assets/icons/${image.source}`);

/** The logo of each page, which `src/icons` copies under the ID of its language. */
const pageLogos = {
	csharp: 'assets/icons/Stanza.svg',
	markup: 'assets/icons/Stanza-Mu.svg',
	js: 'assets/icons/Stanza-JS.svg',
	python: 'assets/icons/Stanza-Py.svg',
	rust: 'assets/icons/Stanza-Rs.svg',
	lua: 'assets/icons/Stanza-Lua.svg',
};

const workflowPath = '.github/workflows/pages.yml';

/** The lint loads JS Stanza from its build and links the packages from `js/`, so the source and the package files of the plugin count, the stylelint config's too, and the format check runs `js/format.mjs`. */
const lintPaths = [
	'js/eslint-plugin/src/**',
	'js/eslint-plugin/package.json',
	'js/eslint-plugin/package-lock.json',
	'js/eslint-plugin/tsconfig.json',
	'js/eslint-plugin/tsconfig.build.json',
	'js/stylelint-config/index.mjs',
	'js/stylelint-config/syntax.mjs',
	'js/stylelint-config/emotion-tag.mjs',
	'js/stylelint-config/package.json',
	'js/stylelint-config/package-lock.json',
	'js/format.mjs',
];

const read = (file: string): string => readFileSync(join(repositoryRoot, file), 'utf8');

/** A file the site reads is named once, and a folder of them by its files: `folder/**`, as the workflow writes it. */
const asWorkflowPath = (path: string): string => (statSync(join(repositoryRoot, path)).isDirectory() ? `${path}/**` : path);

/**
 * The `paths` list of each event in the `on:` block of the workflow, read as the workflow is written:
 * `on:` at the left edge, an event two spaces in, `paths:` four in, and one quoted entry per line six in.
 * The site has no YAML parser, so a line of any other shape in that block fails here rather than being skipped.
 */
function readPathFilters(text: string): Map<string, string[]> {
	const filters = new Map<string, string[]>();
	const lines = text.split(/\r?\n/);
	const start = lines.indexOf('on:');

	expect(start, 'the workflow has an on: block').toBeGreaterThanOrEqual(0);

	let event = '';
	let inPaths = false;

	for (const line of lines.slice(start + 1)) {
		if (line.trim() === '' || line.trimStart().startsWith('#')) {
			continue;
		}

		if (!line.startsWith(' ')) {
			break;
		}

		const eventMatch = /^ {2}([a-z_]+):/.exec(line);
		const entry = /^ {6}- '([^']+)'$/.exec(line);

		if (eventMatch) {
			event = eventMatch[1]!;
			inPaths = false;
		} else if (/^ {4}paths:$/.test(line)) {
			inPaths = true;
			filters.set(event, []);
		} else if (inPaths && entry) {
			filters.get(event)!.push(entry[1]!);
		} else if (!/^ {4}\S/.test(line)) {
			throw new Error(`Unexpected line in the on: block of ${workflowPath}: ${line}`);
		} else {
			inPaths = false;
		}
	}

	return filters;
}

/** The first link target of each row of the table under "What the build reads", as a path from the repository root. */
function readTablePaths(text: string): string[] {
	const section = /^## What the build reads\r?\n([\s\S]*?)(?=^## )/m.exec(text)?.[1];

	expect(section, 'the README has a "What the build reads" section').toBeDefined();

	const rows = section!.split(/\r?\n/).filter((line) => line.startsWith('|') && !/^\|\s*(?:File|-+)\s*\|/.test(line));

	return rows.map((row) => {
		const target = /\]\(\.\.\/([^)]+)\)/.exec(row)?.[1];

		expect(target, `the table row has a link to a file: ${row}`).toBeDefined();

		return target!;
	});
}

/** The workflow watches the source of generated metadata, which the build table links. */
const inputPath = (path: string): string => (path === jsSourcePaths.metadata ? 'js/eslint-plugin/src/metadata.ts' : path);

const sourceFiles = [
	...new Set([...Object.values(catalogReaders).flatMap((reader) => reader.paths.map(inputPath)), ...previewPaths, ...Object.values(pageLogos)]),
];

describe('the Pages workflow', () => {
	const filters = readPathFilters(read(workflowPath));

	// The config of stylelint-config-stanza is read by the build and loaded by the lint, and the workflow names it once.
	const expected = [
		...new Set([
			'site/**',
			...sourceFiles.filter((path) => !path.startsWith('js/eslint-plugin/src/')).map(asWorkflowPath),
			...lintPaths,
			'verify.ps1',
			workflowPath,
		]),
	].sort();

	it.each(['push', 'pull_request'])('filters a %s on the files the site reads and lints with, the site and the gate scripts', (event) => {
		expect(filters.get(event)?.toSorted()).toEqual(expected);
	});

	it('runs the site gate before uploading the site', () => {
		const workflow = read(workflowPath);
		const gate = workflow.indexOf('run: ./verify.ps1 -Only site');

		expect(gate).toBeGreaterThanOrEqual(0);
		expect(gate).toBeLessThan(workflow.indexOf('uses: actions/upload-pages-artifact@'));
	});

	it('filters only the push and the pull request', () => {
		expect([...filters.keys()].sort()).toEqual(['pull_request', 'push']);
	});

	it('names only paths that exist', () => {
		for (const path of expected) {
			expect(existsSync(join(repositoryRoot, path.replace(/\/\*\*$/, ''))), path).toBe(true);
		}
	});
});

describe('the table of what the build reads in the site README', () => {
	it('lists the files the site reads and the logo, and nothing else', () => {
		expect(readTablePaths(read('site/README.md')).toSorted()).toEqual([...sourceFiles].sort());
	});
});

describe('the logos of the pages', () => {
	it.each(Object.entries(pageLogos))('show the %s page a byte-for-byte copy of %s', (id, logo) => {
		expect(readFileSync(join(repositoryRoot, 'site/src/icons', `${id}.svg`))).toEqual(readFileSync(join(repositoryRoot, logo)));
	});
});
