import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';

import { Linter } from 'eslint';

import { createConfig, lines, readPresetRules, readSilencedRuleIds, settled, stable } from '../helpers.ts';

const jump = { 'separate-jump-statements': 'error' } as const;
const modes = ['multiline-or-unrelated', 'unrelated'];
const body = (...statements: string[]) => lines('async function finish(result) {', 'save(result);', '', ...statements, '}');

describe('returnGaps', () => {
	it('keeps a binding with a return that only writes its property without looping', () => {
		const script = fileURLToPath(new URL('./return-writes.ts', import.meta.url));
		execFileSync(process.execPath, [script], { timeout: 15000 });
	});

	it('does not build ranges of earlier gaps for a single line of array elements', (t) => {
		const from = t.mock.method(Array, 'from');
		const code = `const items = [${'1,'.repeat(100)}];`;

		assert.deepEqual(new Linter().verify(code, createConfig(readPresetRules('stanza'))), []);

		const ranges = from.mock.calls.filter(({ arguments: [input] }) => Object.getPrototypeOf(input) === Object.prototype && 'length' in input);
		assert.equal(ranges.length, 0);
	});

	it('defaults to the stanza length and rejects an unknown mode', () => {
		const code = body('audit();', 'return result;');

		assert.equal(stable(code, jump), code);
		assert.equal(stable(code, jump, { stanza: { returnGaps: 'multiline' } }), code);
		assert.throws(() => stable(code, jump, { stanza: { returnGaps: 'always' } }), /returnGaps/);
	});

	for (const returnGaps of modes) {
		const settings = { stanza: { returnGaps } };

		it(`keeps reads and bindings from anywhere on the line with ${returnGaps}`, () => {
			for (const [above, value] of [
				['result.refresh();', 'result'],
				['check(order);', 'order.total'],
				['check(order.total);', 'order'],
				['check(order.id);', 'transform(order.id)'],
				['order.total.refresh();', 'order.total'],
				['check(order.total);', 'order.total.value'],
				['check(order.total.value);', 'build(other, order.total)'],
				['check(order.total);', 'order?.total'],
				['check(order.total);', '(order as Order)!.total'],
				['order.total = load();', 'order.total'],
				['check(order.id);', 'order.total + order.id'],
				['check(this.result.id);', 'this.result'],
				['check(items[i]);', 'i'],
				['check(items[i]);', 'items'],
				['check(items);', 'items[i].label'],
				['check(order.id);', 'query(order.id).value'],
				['await check(result);', 'await use(result)'],
				['check(result); audit();', '() => result'],
				['check(result); return true;', 'result'],
				['check(() => result);', 'result'],
				['const { item: value } = load();', '{ value }'],
				['[result] = load();', 'result.value'],
				['result = load();', 'result!'],
				['array[result] = true;', 'result'],
				['if (active) result = load();', 'result'],
				['function build() {}', 'build'],
				['this.result.normalize();', 'this.result'],
				['(this as Service).result = load();', '() => this.result'],
				['this.result = load();', 'this.result += 1'],
				['check(this.x);', 'class { [this.x]() {} }'],
				['class C { [this.x] = 1; }', 'this.x'],
				['check(this.x);', '() => { for (const item of this.x) {} }'],
			] as const) {
				const code = body(above, `return ${value};`);
				assert.equal(stable(code, jump, settings), code);
			}
		});

		it(`splits unrelated statements with ${returnGaps}`, () => {
			for (const [above, value] of [
				['audit();', 'result'],
				['check(other.result);', 'result'],
				['check(order.id);', 'order.total'],
				['check(order.id);', 'order.identifier'],
				['check(order.id);', 'order?.total'],
				['check(order.id);', '(order as Order)!.total'],
				['check(order.id);', 'transform(order.total)'],
				['check(order.id);', 'order => order.id'],
				['check(order.total.amount);', 'order.total.currency'],
				['check(order.id);', 'order.id = 1'],
				['obj.audit();', 'obj.result'],
				['check(this.result.id);', 'this.result.total'],
				['check(items[i]);', 'other.items'],
				['check(items[i].label);', 'label'],
				['check(load().result);', 'result'],
				['check({ result: other });', 'result'],
				['check(result);', 'other.result'],
				['check(result);', 'result => result'],
				['check(result => result);', 'result'],
				['check(result);', 'other as typeof result'],
				['check<typeof result>();', 'result'],
				['check(result);', 'result = load()'],
				['result = load();', 'true'],
				['this.audit();', 'this.result'],
				['this.result = load();', 'result'],
				['this.result = load();', 'this.result = other'],
				['this.result = load();', '[this.result] = other'],
				['check(function () { return this.result; });', 'this.result'],
				['check(this.result);', 'class { value = this.result; }'],
				['interface Other extends result {}', 'result'],
				['check(this.x);', 'class { static { inspect(this.x); } }'],
				['check(this.x);', '() => { for (this.x of stuff) {} }'],
				['check(this.x);', '() => { for (this.x in stuff) {} }'],
			] as const) {
				const statement = `return ${value};`;
				assert.equal(stable(body(above, statement), jump, settings), body(above, '', statement));
			}
		});

		it(`distinguishes implements from extends with ${returnGaps}`, () => {
			const code = lines('class X {}', 'function f() {', 'start();', '', 'class C implements X {}', 'return X;', '}');
			const subclass = code.replace('implements', 'extends');

			assert.equal(stable(code, jump, settings), code.replace('return X;', '\nreturn X;'));
			assert.equal(stable(subclass, jump, settings), subclass);
		});

		it(`keeps value references visible through type-only JSX shadowing with ${returnGaps}`, () => {
			for (const value of ['<X,>() => <X/>', '() => { type X = string; return <X/>; }', '() => { interface X {} return <X.Card/>; }']) {
				const code = body('const X = load();', `return ${value};`);
				assert.equal(stable(code, jump, settings, 'file.tsx'), code);
			}
		});

		it(`resolves generic defaults before body locals with ${returnGaps}`, () => {
			for (const value of ['<X/>', 'X']) {
				for (const [expression, related] of [
					[`<X,>(a = ${value}) => { const X = inner; }`, true],
					[`function<X>(a = ${value}) { var X = inner; }`, true],
					[`function<X>(X: X, a = ${value}) { var X = inner; }`, false],
					[`<X,>() => { const X = inner; return ${value}; }`, false],
				] as const) {
					const above = 'const X = outer;';
					const statement = `return ${expression};`;
					const source = body(above, statement);

					assert.equal(stable(source, jump, settings, 'file.tsx'), related ? source : body(above, '', statement));
				}
			}
		});

		it(`distinguishes private names declared by different classes with ${returnGaps}`, () => {
			const code = lines(
				'class Host { #item; f(order) {',
				'start();',
				'',
				'check(order.#item);',
				'return class { #item; run() { return order.#item; } };',
				'} }',
			);

			const captured = code.replace('class { #item;', 'class { #other;');

			assert.equal(stable(code, jump, settings), code.replace('return class', '\nreturn class'));
			assert.equal(stable(captured, jump, settings), captured);
		});

		for (const filename of ['file.js', 'file.tsx']) {
			it(`resolves component tags in ${filename} with ${returnGaps}`, () => {
				const config = createConfig(jump, settings);
				const linter = new Linter();

				if (filename === 'file.js') {
					delete config[0]!.languageOptions!.parser;
				}

				for (const [above, value, related] of [
					['const X = load();', '<X/>', true],
					['class Y {}', 'Y', true],
					['class Y {}', '<Y/>', true],
					['class Y {}', 'Y => <Y/>', false],
					['const X = load();', 'function(a=<X/>) { const X=other; }', true],
					['const X = load();', 'function(X,a=<X/>) {}', false],
					['const X = load();', '() => { const X=other; return <X/>; }', false],
					['const X = load();', '<Panel><X/></Panel>', true],
					['const UI = load();', '<UI.Card/>', true],
					['prepare(UI.Button);', '<UI.Card/>', false],
					['prepare(UI.Card);', '<Panel><UI.Card/></Panel>', true],
					['prepare(order.id);', '<Card value={order.total}/>', false],
					['prepare(order.id);', '<Card value={order.id}/>', true],
					['const X = load();', '<Panel value={X}/>', true],
					['render(<X/>);', 'X', true],
					['const input = load();', '<input/>', false],
					['const X = load();', '<Panel X/>', false],
					['const Card = load();', '<UI.Card/>', false],
					['const X = load();', 'X => <X/>', false],
				] as const) {
					const statement = `return ${value};`;
					const source = body(above, statement);
					const result = linter.verifyAndFix(source, config, { filename });

					assert.deepEqual(result.messages, []);
					assert.equal(result.output, related ? source : body(above, '', statement));
					assert.equal(linter.verifyAndFix(result.output, config, { filename }).fixed, false);
				}
			});
		}

		it(`separates an unrelated two-unit return only while its pair keeper is off with ${returnGaps}`, () => {
			const small = lines('function f(x) {', 'audit();', 'return x;', '}');
			const split = small.replace('return x;', '\nreturn x;');
			const pair = { ...jump, 'keep-two-units-together': 'error' } as const;

			assert.equal(stable(small, jump), small);
			assert.equal(stable(small, jump, settings), split);
			assert.equal(stable(split, jump, settings), split);
			assert.equal(stable(small, pair, settings), small);
			assert.equal(stable(split, pair, settings), small);

			for (const code of [
				small.replace('audit();', 'audit(x);'),
				small.replace('return x;', 'return;'),
				small.replace('return x;', 'throw x;'),
				lines('/*! header */', 'audit();', 'throw x;'),
			]) {
				assert.equal(stable(code, jump, settings), code);
			}

			const comment = small.replace('audit();', 'audit(); // record');
			assert.equal(stable(comment, jump, settings), split.replace('audit();', 'audit(); // record'));

			const disabled = small.replace('return x;', 'return x; // eslint-disable-line stanza/separate-jump-statements');

			assert.deepEqual(readSilencedRuleIds(disabled, jump, settings), ['stanza/separate-jump-statements']);
			assert.equal(stable(disabled, jump, settings), disabled);
		});

		it(`leaves other jumps, existing blanks and silenced returns alone with ${returnGaps}`, () => {
			for (const code of [
				body('audit();', 'return;'),
				body('audit();', 'throw result;'),
				body('result.refresh();', 'result.normalize();', '', 'return result;'),
				body('outer: for (;;) {', 'audit();', 'work();', 'break outer;', '}'),
			]) {
				assert.equal(stable(code, jump, settings), code);
			}

			const disabled = body('audit();', '// eslint-disable-next-line stanza/separate-jump-statements', 'return result;');

			assert.deepEqual(readSilencedRuleIds(disabled, jump, settings), ['stanza/separate-jump-statements']);
			assert.equal(stable(disabled, jump, settings), disabled);
		});

		it(`keeps a binding and checks the return before gathering loose statements with ${returnGaps}`, () => {
			const rules = { ...jump, 'gather-loose-statements': 'error', 'keep-jump-with-binding': 'error' } as const;
			const loose = lines('function f() {', 'if (x) {', 'run();', '}', '', 'audit();', '', 'return 1;', '}');

			assert.equal(settled(loose, rules, { stanza: { returnGaps, maxLooseRunSize: 1 } }), loose);
			assert.equal(settled(body('result = load();', '', 'return result;'), rules, settings), body('result = load();', 'return result;'));
		});
	}

	it('distinguishes a private field from a public property', () => {
		const settings = { stanza: { returnGaps: 'unrelated' } };
		const code = lines('class C {', '#value;', 'finish() {', 'start();', '', 'this.#value.refresh();', 'return this.#value;', '}', '}');

		assert.equal(stable(code, jump, settings), code);

		const other = code.replace('this.#value.refresh()', 'this.value.refresh()');
		const sibling = code.replace('return this.#value;', 'return this.#value.total;');

		assert.equal(stable(sibling, jump, settings), sibling.replace('return', '\nreturn'));

		assert.equal(stable(other, jump, settings), other.replace('return', '\nreturn'));
	});

	it('respects a file override with the JavaScript parser', () => {
		const config = createConfig(jump, { stanza: { returnGaps: 'unrelated' } });
		const linter = new Linter();
		const code = body('audit();', 'return result;');

		delete config[0]!.languageOptions!.parser;
		config.push({ files: ['plain.js'], settings: { stanza: { returnGaps: 'multiline' } } });

		assert.equal(linter.verifyAndFix(code, config, { filename: 'plain.js' }).output, code);
		assert.equal(linter.verifyAndFix(code, config, { filename: 'split.js' }).output, body('audit();', '', 'return result;'));
	});

	it('exempts only a series of direct calls on the returned name in unrelated mode', () => {
		const settings = { stanza: { returnGaps: 'unrelated' } };
		const calls = ['await result.refresh();', 'result.normalize();'];
		const code = body(...calls, 'return result;');

		assert.equal(stable(code, jump, settings), code);
		assert.equal(stable(code, jump, { stanza: { returnGaps: 'multiline-or-unrelated' } }), body(...calls, '', 'return result;'));

		for (const call of ['other.run();', 'result.child.run();', 'result.run().end();', 'result?.run();', 'result[key]();', 'result.run(\nx\n);']) {
			assert.equal(
				stable(body(call, 'result.normalize();', 'return result;'), jump, settings),
				body(call, 'result.normalize();', '', 'return result;'),
			);
		}

		assert.equal(stable(body(...calls, 'return result.value;'), jump, settings), body(...calls, '', 'return result.value;'));

		const repeated = ['result.run();', 'result.run();'];
		const rules = { ...jump, 'separate-invocation-runs': 'error' } as const;

		assert.equal(settled(body(...repeated, 'return result;'), rules, settings), body(...repeated, '', 'return result;'));
	});
});
