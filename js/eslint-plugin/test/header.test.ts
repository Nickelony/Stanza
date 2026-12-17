import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import { crlf, fix, lines, settled } from './helpers.ts';

const on = {
	'separate-file-header': 'error',
	'separate-directives': 'error',
	'separate-import-section': 'error',
	'keep-two-units-together': 'error',
} as const;

const off = {
	'separate-directives': 'error',
	'separate-import-section': 'error',
	'keep-two-units-together': 'error',
} as const;

describe('the file header beside the rules that share the top of a file', () => {
	it('settles a shebang, a header and an import in one pass, whatever order the fixes come in', () => {
		const code = lines('#!/usr/bin/env node', '// h', "import a from 'a';", 'run(a);');
		const expected = lines('#!/usr/bin/env node', '', '// h', '', "import a from 'a';", '', 'run(a);');

		assert.equal(settled(code, on), expected);
		assert.equal(settled(crlf(code), on), crlf(expected));
	});

	it('settles a shebang, a header and a directive', () => {
		const code = lines('#!/usr/bin/env node', '// h', "'use strict';", 'run();');
		const expected = lines('#!/usr/bin/env node', '', '// h', '', "'use strict';", '', 'run();');

		assert.equal(settled(code, on), expected);
		assert.equal(settled(crlf(code), on), crlf(expected));
	});

	it('settles a header above a directive', () => {
		assert.equal(settled(lines('// h', "'use strict';", 'run();'), on), lines('// h', '', "'use strict';", '', 'run();'));
	});

	it('leaves the two statements below a header to the pair rule, in one pass', () => {
		const code = lines('/*! lic */', 'const a = 1;', '', 'const b = 2;');
		const expected = lines('/*! lic */', '', 'const a = 1;', 'const b = 2;');

		assert.equal(settled(code, on), expected);
		assert.equal(settled(crlf(code), on), crlf(expected));
	});

	it('reads a header the same with the rule silenced as with the rule off', () => {
		const code = lines('/* eslint-disable stanza/separate-file-header */ /*! lic */', 'const a = 1;', '', 'const b = 2;');
		assert.equal(fix(code, on), fix(code, off));
	});

	it('reads a header the same with the rule silenced above imports as with the rule off', () => {
		const code = lines('/* eslint-disable stanza/separate-file-header */ // h', "import a from 'a';", "import b from 'b';", 'run(a, b);');
		assert.equal(fix(code, on), fix(code, off));
	});
});

describe('where a header ends', () => {
	const rules = { 'separate-file-header': 'error' } as const;

	it('ends at the last license marker above a statement, so the comment that describes it stays with it', () => {
		assert.equal(settled(lines('/*! lic */', '// Describes a.', 'const a = 1;'), rules), lines('/*! lic */', '', '// Describes a.', 'const a = 1;'));
	});

	it('ends at a ts-check flag above a statement', () => {
		assert.equal(
			settled(lines('// @ts-check', '// Describes a.', 'const a = 1;'), rules),
			lines('// @ts-check', '', '// Describes a.', 'const a = 1;'),
		);
	});

	it('ends at the last marker when several comments follow it', () => {
		const code = lines('// @ts-check', '/*! lic */', '// Describes a.', '// Still a.', 'const a = 1;');
		assert.equal(settled(code, rules), lines('// @ts-check', '/*! lic */', '', '// Describes a.', '// Still a.', 'const a = 1;'));
	});

	it('takes every comment above an import', () => {
		assert.equal(
			settled(lines('/*! lic */', '// About a.', "import a from 'a';"), rules),
			lines('/*! lic */', '// About a.', '', "import a from 'a';"),
		);
	});

	it('ends a header above export * from, as an import does', () => {
		assert.equal(settled(lines('// h', "export * from './a';"), rules), lines('// h', '', "export * from './a';"));
	});

	it('ends a header above export { a } from, as an import does', () => {
		assert.equal(settled(lines('// h', "export { a } from './a';"), rules), lines('// h', '', "export { a } from './a';"));
	});

	it('leaves a comment above a local export alone', () => {
		const code = lines('// h', 'export { a };');
		assert.equal(settled(code, rules), code);
	});
});

describe('the file header beside keep-jsdoc-block-with-declaration', () => {
	const header = { 'separate-file-header': 'error' } as const;
	const jsdoc = { 'keep-jsdoc-block-with-declaration': 'error' } as const;
	const both = { ...header, ...jsdoc };

	const cases: [label: string, code: string, expected: string][] = [
		[
			'a block with a file-level tag above a declaration is a header to both rules',
			lines('/** @file Runs the jobs. */', 'export function run() {}'),
			lines('/** @file Runs the jobs. */', '', 'export function run() {}'),
		],

		[
			'a block with a file-level tag and a blank line below it is a header to both rules',
			lines('/** @module jobs */', '', 'export function run() {}'),
			lines('/** @module jobs */', '', 'export function run() {}'),
		],

		[
			'a block that names a tag in mid-line documents its declaration to both rules',
			lines('/** Runs under the @license of the package. */', '', 'export function run() {}'),
			lines('/** Runs under the @license of the package. */', 'export function run() {}'),
		],

		[
			'a block without a tag documents its declaration to both rules',
			lines('/** Runs the jobs. */', '', 'export function run() {}'),
			lines('/** Runs the jobs. */', 'export function run() {}'),
		],
	];

	for (const [label, code, expected] of cases) {
		it(`settles where ${label}, whichever rule fixes first`, () => {
			assert.equal(settled(code, both), expected);
			assert.equal(fix(fix(code, header), jsdoc), expected);
			assert.equal(fix(fix(code, jsdoc), header), expected);
		});
	}
});
