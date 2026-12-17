import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import { Linter } from 'eslint';

import rule from '../../src/rules/keep-jsdoc-block-with-declaration.ts';
import { createConfig, createRuleTester, crlf, lines, readSuppressedMessages, stable } from '../helpers.ts';

const name = 'keep-jsdoc-block-with-declaration';
const doc = '/** Describes it. */';

/** The declarations a JSDoc block documents, each as the unit that stands below the block; a member has an indent and its class around it. */
const declarations: [label: string, below: string[], indent?: string][] = [
	['a function', ['function f() {}']],
	['an async function', ['async function f() {}']],
	['a generator', ['function* f() {}']],
	['a class', ['class A {}']],
	['an abstract class', ['abstract class A {}']],
	['a const declaration', ['const a = 1;']],
	['a let declaration', ['let a = 1;']],
	['a var declaration', ['var a = 1;']],
	['a declaration of an arrow function', ['const f = () => {};']],
	['a multi-line declaration', ['const f = {', '  a: 1,', '};']],
	['an interface', ['interface I {}']],
	['a type alias', ['type T = string;']],
	['an enum', ['enum E {}']],
	['a const enum', ['const enum E {}']],
	['a namespace', ['namespace N {}']],
	['an ambient module', ["declare module 'x' {}"]],
	['an ambient declaration', ['declare const a: number;']],
	['an overload signature', ['function f(a: string): void;']],
	['an exported function', ['export function f() {}']],
	['an exported class', ['export class A {}']],
	['an exported const', ['export const a = 1;']],
	['an exported type', ['export type T = string;']],
	['an exported interface', ['export interface I {}']],
	['an exported enum', ['export enum E {}']],
	['an exported ambient declaration', ['export declare function f(): void;']],
	['a default export of a function', ['export default function f() {}']],
	['a default export of a class', ['export default class A {}']],
	['a default export of an expression', ['export default {};']],
	['a default export of an identifier', ['export default a;']],
	['a decorated class', ['@dec()', 'class A {}']],
	['a decorated exported class', ['@dec()', 'export class A {}']],
	['a method', ['m() {}'], '  '],
	['a static method', ['static m() {}'], '  '],
	['a getter', ['get a() {', '    return 1;', '  }'], '  '],
	['a constructor', ['constructor() {}'], '  '],
	['a class field', ['a = 1;'], '  '],
	['a private field', ['#a = 1;'], '  '],
	['an abstract member', ['abstract m(): void;'], '  '],
	['a decorated member', ['@dec()', 'a = 1;'], '  '],
	['an index signature of a class', ['[key: string]: number;'], '  '],
	['an accessor field', ['accessor a = 1;'], '  '],
];

/** The units that stand in a container of their own, with the lines that open and close it. */
const members: [label: string, open: string, close: string, below: string[]][] = [
	['a property of an object literal', 'const o = {', '};', ['a: 1,']],
	['a method of an object literal', 'const o = {', '};', ['m() {},']],
	['a shorthand property', 'const o = {', '};', ['a,']],
	['a computed property', 'const o = {', '};', ['[key]: 1,']],
	['a member of an enum', 'enum E {', '}', ['A,']],
	['a property signature of an interface', 'interface I {', '}', ['a: string;']],
	['a method signature of an interface', 'interface I {', '}', ['m(): void;']],
	['a call signature of an interface', 'interface I {', '}', ['(): void;']],
	['a construct signature of an interface', 'interface I {', '}', ['new (): I;']],
	['an index signature of an interface', 'interface I {', '}', ['[key: string]: number;']],
	['a property signature of a type literal', 'type T = {', '};', ['a: string;']],
	['a declaration of an ambient module', "declare module 'x' {", '}', ['export const a: number;']],
	['a declaration of a function body', 'function f() {', '}', ['const a = 1;']],
];

describe(name, () => {
	const invalid = declarations.flatMap(([label, below, indent = '']) => {
		const open = indent === '' ? [] : ['class A {'];
		const close = indent === '' ? [] : ['}'];
		const indented = below.map((line) => `${indent}${line}`);

		return [1, 3].map((blanks) => ({
			code: lines(...open, `${indent}${doc}`, ...Array.from({ length: blanks }, () => ''), ...indented, ...close),
			output: lines(...open, `${indent}${doc}`, ...indented, ...close),
			errors: [{ messageId: 'separated' as const, line: open.length + 1, column: indent.length + 1, endLine: open.length + 1 }],
			name: `${label} below ${blanks} blank ${blanks === 1 ? 'line' : 'lines'}`,
		}));
	});

	for (const [label, open, close, below] of members) {
		const indented = below.map((line) => `  ${line}`);

		invalid.push({
			code: lines(open, `  ${doc}`, '', ...indented, close),
			output: lines(open, `  ${doc}`, ...indented, close),
			errors: [{ messageId: 'separated' as const, line: 2, column: 3, endLine: 2 }],
			name: label,
		});
	}

	for (const [label, text] of [
		['a tag in the middle of a line', '/** @param module the @module name */'],
		['a tag inside an example line', ['/**', ' * @example', ' * // @license MIT', ' */'].join('\n')],
		['an inline link tag', '/** See {@link License @license}. */'],
	] as const) {
		invalid.push({
			code: lines(text, '', 'const d = 1;'),
			output: lines(text, 'const d = 1;'),
			errors: [{ messageId: 'separated' as const, line: 1, column: 1, endLine: text.split('\n').length }],
			name: label,
		});
	}

	invalid.push(
		{
			code: lines('/** Mail me at a@copyright.org */', '', 'const d = 1;'),
			output: lines('/** Mail me at a@copyright.org */', 'const d = 1;'),
			errors: [{ messageId: 'separated' as const, line: 1, column: 1, endLine: 1 }],
			name: 'a block with an address that holds a tag name',
		},

		{
			code: lines('/** Names the module, not a tag: @modules */', '', 'const d = 1;'),
			output: lines('/** Names the module, not a tag: @modules */', 'const d = 1;'),
			errors: [{ messageId: 'separated' as const, line: 1, column: 1, endLine: 1 }],
			name: 'a block with a longer tag name',
		},

		{
			code: lines('const a = 1;', '/** Names it. */', '', '@dec', 'export class B {}'),
			output: lines('const a = 1;', '/** Names it. */', '@dec', 'export class B {}'),
			errors: [{ messageId: 'separated' as const, line: 2, column: 1, endLine: 2 }],
			name: 'a block above a decorated export',
		},
	);

	invalid.push({
		code: lines('switch (x) {', '  case 1:', `    ${doc}`, '', '    const a = 1;', '}'),
		output: lines('switch (x) {', '  case 1:', `    ${doc}`, '    const a = 1;', '}'),
		errors: [{ messageId: 'separated' as const, line: 3, column: 5, endLine: 3 }],
		name: 'a declaration of a case',
	});

	createRuleTester().run(name, rule as never, {
		valid: [
			{ code: lines(doc, 'function f() {}'), name: 'a block directly above its declaration' },
			{ code: lines('/**', ' * Describes it.', ' */', 'function f() {}'), name: 'a multi-line block directly above its declaration' },
			{ code: lines('/* Describes it. */', '', 'function f() {}'), name: 'a plain block' },
			{ code: lines('// Describes it.', '', 'function f() {}'), name: 'a line comment' },
			{ code: lines('/*! Describes it. */', '', 'function f() {}'), name: 'a banner block' },
			{ code: lines(doc, '', '', 'foo();'), name: 'a block above a statement that is no declaration' },
			{ code: lines(doc, '', 'a.b = function () {};'), name: 'a block above an assignment' },
			{ code: lines(doc, '', '(a as T).b();'), name: 'a block above an expression statement' },
			{ code: lines(doc, '', 'if (a) {', '  b();', '}'), name: 'a block above an if statement' },
			{ code: lines(doc, '', "import a from 'a';"), name: 'a block above an import' },
			{ code: lines(doc, '', 'export { a };'), name: 'a block above an export list' },
			{ code: lines(doc, '', "export * from 'a';"), name: 'a block above a re-export' },
			{ code: lines(doc, '', 'export = a;'), name: 'a block above an export assignment' },
			{ code: lines(doc, '', "'use strict';", '', 'run();'), name: 'a block above a directive' },
			{ code: lines('#!/usr/bin/env node', doc, '', "'use strict';"), name: 'a block between the shebang and a directive' },
			{ code: lines('/** @license MIT */', '', 'export function f() {}'), name: 'a license block' },
			{ code: lines('/**', ' * @license', ' * Copyright (c) Acme.', ' */', '', 'export const a = 1;'), name: 'a multi-line license block' },
			{ code: lines('/** @file The entry point. */', '', 'const a = 1;'), name: 'a file block' },
			{ code: lines('/** @fileoverview The entry point. */', '', 'const a = 1;'), name: 'a fileoverview block' },
			{ code: lines('/** @copyright Acme */', '', 'const a = 1;'), name: 'a copyright block' },
			{ code: lines('/** @preserve */', '', 'const a = 1;'), name: 'a preserve block' },
			{ code: lines('/** @module Entry point. */', '', 'const a = 1;'), name: 'a module block' },
			{ code: lines('/** @packageDocumentation */', '', 'const a = 1;'), name: 'a package documentation block' },
			{ code: lines('/** @overview The entry point. */', '', 'const a = 1;'), name: 'an overview block' },
			{ code: lines('/**', ' * Describes it.', ' * @license MIT', ' */', '', 'const a = 1;'), name: 'a block with a file tag on a later line' },

			{
				code: lines('for (', '  /** Names it. */', '', '  let i = 0;', '  i < 1;', '  i += 1', ') {}'),
				name: 'a block in the head of a for statement',
			},

			{ code: lines(doc, '// Another note.', '', 'function f() {}'), name: 'a block with a comment directly below it' },
			{ code: lines(doc, '', '// Another note.', 'function f() {}'), name: 'a block, a blank line and another comment' },
			{ code: lines(doc, '', '// Another note.', '', 'function f() {}'), name: 'a block with another comment among the blank lines' },
			{ code: lines(doc, '', '/** Another. */', 'function f() {}'), name: 'a block above another block' },
			{ code: lines(doc, '', '/* Another. */', 'function f() {}'), name: 'a block above a plain block' },
			{ code: lines(doc, '', '// eslint-disable-next-line no-console', 'const a = 1;'), name: 'a block above a tool directive' },
			{ code: lines(doc, '', '// @ts-expect-error', 'const a: number = "";'), name: 'a block above a type directive' },
			{ code: lines('a(); /** Trails. */', '', 'function f() {}'), name: 'a block that trails a statement' },
			{ code: lines('class A { /** Trails. */', '', '  a = 1;', '}'), name: 'a block that follows an opening brace on its line' },
			{ code: lines('const a = 1, /** Names b. */', '', '  b = 2;'), name: 'a block above a declarator' },
			{ code: lines('class A {', '  a = 1;', '  /** Ends it. */', '}'), name: 'a block that documents nothing below it' },
			{ code: lines('function f() {', '  run();', '', '  /** Ends it. */', '', '}'), name: 'a block above a closing brace' },
			{ code: lines('const a = 1;', '', '/** Ends the file. */'), name: 'a block at the end of the file' },
			{ code: lines('/** Ends the file. */'), name: 'a block alone in the file' },
			{ code: lines('', '/** Describes it. */', 'function f() {}'), name: 'a block with a blank line above it' },
			{ code: lines('const o = {', '  ...a,', '  /** Spreads. */', '', '  ...b,', '};'), name: 'a block above a spread element' },
			{ code: lines('f(', '  /** Names it. */', '', '  a,', ');'), name: 'a block above an argument' },
			{ code: lines('const [', '  /** Names it. */', '', '  a,', '] = b;'), name: 'a block above an element of a pattern' },
			{ code: lines('const {', '  /** Names it. */', '', '  a,', '} = b;'), name: 'a block above a property of a pattern' },
			{ code: lines('@dec()', doc, '', 'class A {}'), name: 'a block below a decorator, as below an attribute list in C#' },
			{ code: lines('@dec()', doc, '', 'export class A {}'), name: 'a block below a decorator above export' },
			{ code: lines('@dec()', doc, '', 'export default class A {}'), name: 'a block below a decorator above export default' },
			{ code: crlf(lines('/**', ' * Describes it.', ' * @license MIT', ' */', '', 'const a = 1;')), name: 'a license tag in a CRLF block' },
			{ code: '/**\r * Doc.\r * @license MIT\r */\r\rconst a = 1;\r', name: 'a license tag in a block with lone CR line ends' },
			{ code: '/**\u2028 * @license MIT\u2028 */\n\nconst a = 1;\n', name: 'a license tag after a line separator' },
			{ code: lines('/**', ' *', ' *	@file The entry point.', ' */', '', 'const a = 1;'), name: 'a file tag after a tab' },
			{ code: lines('/**@license MIT */', '', 'const a = 1;'), name: 'a license tag right after the opening' },
			{ code: lines('class A {', '  @dec()', `  ${doc}`, '', '  a = 1;', '}'), name: 'a block below the decorator of a member' },
			{ code: lines('switch (x) {', `  ${doc}`, '', '  case 1:', '    break;', '}'), name: 'a block above a case' },
			{ code: lines('class A {', `  ${doc}`, '', '  static {', '    run();', '  }', '}'), name: 'a block above a static block' },
			{ code: lines('/**/', '', 'const a = 1;'), name: 'an empty plain block' },
			{ code: lines('/*** Banner. */', '', 'const a = 1;'), name: 'a block that opens with three asterisks' },
			{ code: lines('/** @ts-ignore */', '', 'const a: number = "";'), name: 'a tool directive behind two asterisks' },
			{ code: lines('/** @ts-expect-error */', '', 'const a: number = "";'), name: 'a type directive behind two asterisks' },
		],

		invalid,
	});

	it('removes every blank line between a block and its declaration, a line of whitespace included, and no other text', () => {
		const code = lines('const a = 1;', '', '   /** Describes it. */  ', '  ', '', '\t', '   function f() {}');
		assert.equal(stable(code, { [name]: 'error' }), lines('const a = 1;', '', '   /** Describes it. */  ', '   function f() {}'));
	});

	it('keeps a CRLF file CRLF', () => {
		const code = crlf(lines(doc, '', '', 'function f() {', '  /** Inner. */', '', '  const a = 1;', '}'));
		assert.equal(stable(code, { [name]: 'error' }), crlf(lines(doc, 'function f() {', '  /** Inner. */', '  const a = 1;', '}')));
	});

	it('reports at the block, so a directive above the block silences it and the fix', () => {
		const linter = new Linter();
		const source = lines(`// eslint-disable-next-line stanza/${name}`, doc, '', 'function f() {}');
		const config = createConfig({ [name]: 'error' });

		assert.deepEqual(linter.verify(source, config, { filename: 'file.ts' }), []);
		assert.equal(readSuppressedMessages(linter).length, 1);
		assert.equal(new Linter().verifyAndFix(source, config, { filename: 'file.ts' }).output, source);
	});

	it('reads a JavaScript file as it reads a TypeScript one', () => {
		const code = lines('/**', ' * Adds.', ' * @param {number} a', ' */', '', 'export const add = (a) => a + 1;');
		const output = lines('/**', ' * Adds.', ' * @param {number} a', ' */', 'export const add = (a) => a + 1;');

		assert.equal(new Linter().verifyAndFix(code, createConfig({ [name]: 'error' }), { filename: 'file.js' }).output, output);
	});
});
