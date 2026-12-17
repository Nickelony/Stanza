import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import { parseForESLint } from '@typescript-eslint/parser';
import { Linter } from 'eslint';
import tseslint from 'typescript-eslint';

import rule from '../../src/rules/keep-backing-field-with-property.ts';
import { createConfig, createRuleTester, lines, readPresetRules, readSilencedRuleIds, settled, stable } from '../helpers.ts';

const name = 'keep-backing-field-with-property';
const keeper = { [name]: 'error' } as const;
const field = '#x = 0;';
const getter = 'get size() { return this.#x; }';
const setter = 'set size(n) { this.#x = n; }';
const error = { messageId: 'extraBlankLine' };

function body(...members: string[]): string {
	return lines('class C {', ...members, '}');
}

createRuleTester().run(name, rule as never, {
	valid: [
		body(field, getter, setter),
		body(field, '', 'get x() { return 1; }'),
		body(field, '', 'get [key]() { return this.#x; }'),
		body(field, '', 'static get size() { return this.#x; }'),
		body(field, '', getter, '', 'set other(n) { this.#x = n; }'),
		body(field, '', getter, 'constructor() { this.#x = 1; }'),
		body('other = this.#x;', field, '', getter),
		body(field, '', getter, 'read(c) { return c.#x; }'),
		body(field, '', getter, 'has(c) { return #x in c; }'),
		body(field, '', getter, 'read() { return class { f(c) { return c.#x; } }; }'),
		body(field, '', 'get x() { return function () { return this.#x; }; }'),
		body(field, '', 'get size() { return this["#x"]; }'),
		body(field, '', '/** Count. */', getter),
		body(field + ' // count', '', getter),
		body(field, '', '// region x', getter, '// endregion'),
		body('protected x = 1;', '', 'get size() { return this.x; }'),
		body('x = 1;', '', 'get size() { return this.x; }'),
		body('private x = 1;', '', 'get size() { const x = 2; return x; }'),
		body('private x = 1;', '', 'get size() { return other.x; }'),
		body('private static x = 1;', '', 'get size() { return C.x; }'),
		body('private static x = 1;', '', 'static get size() { const C = other; return C.x; }'),
		body('private x = 1;', '', 'get size() { return this.x; }', 'read() { return this["x"]; }'),
		body('private x = 1;', '', 'get size() { return this.x; }', 'read(k) { return this[k]; }'),
		body('private x = 1;', '', 'get size() { return this.x; }', 'read() { const { x } = this; }'),
		body('private x = 1;', '', 'get size() { return this.x; }', 'static { new C().x = 1; }'),
	],

	invalid: [
		{ code: body(field, '', getter, '', setter), output: body(field, getter, setter), errors: [error, error] },
		{ code: body(field, '', setter, '', getter), output: body(field, setter, getter), errors: [error, error] },
		{ code: body(field, '', setter), output: body(field, setter), errors: [error] },
		{ code: body(field, '', getter), output: body(field, getter), errors: [error] },

		{
			code: body(field, '', getter, '', 'set size(n) { log(n); }'),
			output: body(field, getter, '', 'set size(n) { log(n); }'),
			errors: [error],
		},

		{
			code: body(field, '', getter, '', '// Assign.', setter),
			output: body(field, getter, '', '// Assign.', setter),
			errors: [error],
		},

		{
			code: body('private _name = "";', '', '@audit get name() { return this._name; }', '', 'set name(s) { this._name = s; }'),
			output: body('private _name = "";', '@audit get name() { return this._name; }', 'set name(s) { this._name = s; }'),
			errors: [error, error],
		},

		{
			code: body('private static x = 1;', '', 'static get size() { return C.x; }'),
			output: body('private static x = 1;', 'static get size() { return C.x; }'),
			errors: [error],
		},

		{
			code: body('static #x = 1;', '', 'static get size() { return this.#x; }'),
			output: body('static #x = 1;', 'static get size() { return this.#x; }'),
			errors: [error],
		},
	],
});

describe(name, () => {
	for (const tag of ['this._view', 'this._view.Widget', 'other._view', 'this.Other']) {
		it('checks the field against the JSX tag ' + tag, () => {
			const source = body('private _view = () => null;', '', 'get view() { return this._view; }', 'render() { return <' + tag + ' />; }');
			const expected = tag === 'this.Other' ? source.replace('\n\n', '\n') : source;

			assert.equal(stable(source, keeper, {}, 'file.tsx'), expected);
		});
	}

	it('supports private names with the native JavaScript parser', () => {
		const first = createConfig(keeper)[0];
		const config = [{ ...first, languageOptions: { ecmaVersion: 'latest', sourceType: 'module' } }] as Linter.Config[];
		const result = new Linter().verifyAndFix(body(field, '', getter), config, { filename: 'file.js' });

		assert.deepEqual(result.messages, []);
		assert.equal(result.output, body(field, getter));
	});

	it('moves the member and multi-line borders above the field only once in either fix order', () => {
		const rules = { ...readPresetRules('stanza'), ...keeper, 'keep-member-runs-together': 'error' } as const;
		const get = 'get size() {\n  return this.#x;\n}';
		const source = body('other = 1;', field, '', get, '', setter, 'run() {}');
		const expected = body('other = 1;', '', field, get, setter, '', 'run() {}');
		const reports = new Linter().verify(source, createConfig(rules), { filename: 'file.ts' });

		assert.deepEqual(
			reports.map((report) => report.line),
			[3, 5, 9, 10],
		);

		assert.equal(settled(source, rules), expected);
		assert.equal(settled(body('other = 1;', field, get, setter, 'run() {}'), rules), expected);
	});

	it('leaves the member border in place when disabled or silenced', () => {
		const rules = { 'separate-member-groups': 'error' } as const;
		const source = body('other = 1;', field, getter, setter);
		const expected = body('other = 1;', field, '', getter, setter);
		const disabled = '/* eslint-disable stanza/' + name + ' */\n';

		assert.equal(stable(source, rules), expected);
		assert.equal(stable(disabled + source, { ...rules, ...keeper }), disabled + expected);
		assert.deepEqual(readSilencedRuleIds(disabled + source, keeper), ['stanza/' + name, 'stanza/' + name]);
	});

	it('counts a directive above a getter as used without changing the gap', () => {
		const source = body(field, '', '// eslint-disable-next-line stanza/' + name, getter);

		assert.deepEqual(readSilencedRuleIds(source, keeper), ['stanza/' + name]);
		assert.equal(stable(source, keeper), source);
	});

	it('reads the field keys in proportion to the number of pairs', () => {
		const counts: number[] = [];

		for (const size of [100, 200]) {
			let reads = 0;

			const parser = {
				...tseslint.parser,

				parseForESLint(code: string, options: Parameters<typeof parseForESLint>[1]) {
					const parsed = parseForESLint(code, options);
					const [declaration] = parsed.ast.body;

					for (const member of declaration?.type === 'ClassDeclaration' ? declaration.body.body : []) {
						if (member.type === 'PropertyDefinition') {
							const { key } = member;

							Object.defineProperty(member, 'key', {
								get: () => {
									reads += 1;
									return key;
								},
							});
						}
					}

					return parsed;
				},
			};

			const source = body(...Array.from({ length: size }, (_, index) => '#x' + index + ';\n\nget x' + index + '() { return this.#x' + index + '; }'));
			const first = createConfig(keeper)[0];
			const reports = new Linter().verify(source, [{ ...first, languageOptions: { ...first?.languageOptions, parser } }], { filename: 'file.ts' });

			assert.equal(reports.length, size);
			counts.push(reads);
		}

		assert.ok((counts[0] ?? 0) > 0);
		assert.ok((counts[1] ?? 0) <= (counts[0] ?? 0) * 2.5);
	});

	it('hands a single-line pair to the two-unit rule', () => {
		const reports = new Linter().verify(body(field, '', getter), createConfig({ ...keeper, 'keep-two-units-together': 'error' }), {
			filename: 'file.ts',
		});

		assert.deepEqual(
			reports.map((report) => report.ruleId),
			['stanza/keep-two-units-together'],
		);
	});
});
