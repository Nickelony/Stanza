import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import { Linter, SourceCode, type Rule } from 'eslint';

import { registerClaimant } from '../src/analysis/session.ts';
import plugin, { rules } from '../src/index.ts';

import { applyFix, createConfig, fixOneByOne, lines, settled } from './helpers.ts';

function nestedLint(config: Linter.Config[]): Rule.RuleModule {
	return {
		create(context) {
			new Linter().verify(context.sourceCode, config);
			return {};
		},
	};
}

describe('linting the same SourceCode again', () => {
	const code = lines('function f(x) {', '  log(1);', '  log(x);', '  return x;', '}');
	const jump = 'separate-jump-statements';
	const calls = 'separate-invocation-runs';

	it('reports and fixes a jump after a run with no findings and no rule in common', () => {
		const linter = new Linter();

		assert.deepEqual(linter.verify(code, createConfig({ 'separate-guard-clauses': 'error' })), []);

		const source = linter.getSourceCode();
		const config = createConfig({ [jump]: 'error' });
		const expected = new Linter().verify(code, config);
		const actual = linter.verify(source, config);

		assert.deepEqual(actual, expected);
		assert.ok(actual[0]?.fix);
		assert.equal(applyFix(code, actual[0].fix), code.replace('  return', '\n  return'));
	});

	it('shares one owner when a new rule registers before a rule from the last run', () => {
		const linter = new Linter();

		linter.verify(code, createConfig({ [jump]: 'error' }));

		const source = linter.getSourceCode();
		const config = createConfig({ [calls]: 'error', [jump]: 'error' });
		const expected = new Linter().verify(code, config);

		assert.deepEqual(
			expected.map((message) => message.ruleId),
			[`stanza/${calls}`],
		);

		assert.deepEqual(linter.verify(source, config), expected);
		assert.deepEqual(linter.verify(source, config), expected);
	});

	it('keeps the outer owner when another rule lints the source during registration', () => {
		const hook = nestedLint(createConfig({ 'separate-guard-clauses': 'error' }));

		const expected = new Linter().verify(code, createConfig({ [calls]: 'error', [jump]: 'error' }));

		const actual = new Linter().verify(code, {
			plugins: { stanza: plugin as never, other: { rules: { hook } } },
			rules: { [`stanza/${calls}`]: 'error', 'other/hook': 'error', [`stanza/${jump}`]: 'error' },
		});

		assert.deepEqual(actual, expected);
	});

	it('keeps region padding local to each pass, including the fix that removes an empty region', () => {
		const text = lines('// #region A', '// #region E', '// #endregion E', 'b();', '// #endregion A');
		const tight = createConfig({ 'separate-region-markers': ['error', { regionPadding: 'tight' }] });
		const hook = nestedLint(tight);
		const linter = new Linter();

		for (const remove of ['off', 'error'] as const) {
			const outer = { 'stanza/separate-region-markers': 'error', 'stanza/remove-empty-regions': remove } as const;
			const plugins = { stanza: plugin as never, other: { rules: { hook } } };
			const expected = new Linter().verify(text, { plugins, rules: outer });

			assert.deepEqual(linter.verify(text, { plugins, rules: { ...outer, 'other/hook': 'error' } }), expected);

			const source = linter.getSourceCode();

			assert.deepEqual(linter.verify(source, tight), new Linter().verify(text, tight));
			assert.deepEqual(linter.verify(source, { plugins, rules: outer }), expected);
		}
	});

	it('starts fresh after a program listener runs even when the settings object is reused', () => {
		const linter = new Linter();

		linter.verify(code, createConfig({}));

		const sourceCode = linter.getSourceCode();
		const settings = {};
		const reports: string[] = [];

		for (const name of [calls, jump] as const) {
			const context = { id: `stanza/${name}`, sourceCode, settings, options: [], report: () => reports.push(name) };
			rules[name].create(context as unknown as Rule.RuleContext).Program?.(sourceCode.ast);
		}

		assert.deepEqual(reports, [calls, jump]);
	});

	it('discards registrations when another rule throws before the program runs', () => {
		const linter = new Linter();
		const text = lines('check(1);', 'check(2);', 'log(1);');

		linter.verify(text, createConfig({}));

		const source = linter.getSourceCode();

		const fail = {
			create() {
				throw new Error('interrupted');
			},
		};

		const interrupted: Linter.Config = {
			plugins: { stanza: plugin as never, other: { rules: { fail } } },
			rules: { 'stanza/separate-guard-clauses': 'error', 'other/fail': 'error' },
		};

		assert.throws(() => linter.verify(source, interrupted), /interrupted/);

		const config = createConfig({ 'separate-assertion-runs': 'error' }, { stanza: { assertionRoots: ['check'] } });

		assert.deepEqual(linter.verify(source, config), new Linter().verify(text, config));
	});

	it('reads the new settings when the plugin runs under another name', () => {
		const linter = new Linter();
		const text = lines('check(1);', 'check(2);', 'log(1);');

		assert.deepEqual(linter.verify(text, createConfig({ 'separate-assertion-runs': 'error' })), []);

		const config: Linter.Config = {
			plugins: { layout: plugin as never },
			rules: { 'layout/separate-assertion-runs': 'error' },
			settings: { stanza: { assertionRoots: ['check'] } },
		};

		const expected = new Linter().verify(text, config);

		assert.deepEqual(
			expected.map((message) => message.ruleId),
			['layout/separate-assertion-runs'],
		);

		assert.deepEqual(linter.verify(linter.getSourceCode(), config), expected);
	});
});

describe('the removals shared with collapse', () => {
	it('looks up the token after each decorator once per lint pass', (t) => {
		const getToken = t.mock.method(SourceCode.prototype, 'getTokenAfter');
		const followsDecorator = ([node, options]: readonly [{ type: string }, ...unknown[]]) => node.type === 'Decorator' && options === undefined;
		const linter = new Linter();
		const config = createConfig({ 'collapse-extra-blank-lines': 'error', 'keep-decorator-with-declaration': 'error' });
		const text = lines('@a()', '', '', 'class A {}');

		for (const pass of [1, 2]) {
			const messages = linter.verify(pass === 1 ? text : linter.getSourceCode(), config);

			assert.deepEqual(
				messages.map((message) => message.ruleId),
				['stanza/keep-decorator-with-declaration'],
			);

			assert.equal(getToken.mock.calls.filter(({ arguments: args }) => followsDecorator(args)).length, pass);
		}
	});

	it('leaves both gaps beside a silenced call to collapse while one fix joins the rest of the run', () => {
		const keeper = 'keep-statement-runs-together';
		const collapse = 'collapse-extra-blank-lines';
		const config = createConfig({ [keeper]: 'error', [collapse]: 'error', 'separate-invocation-runs': 'error' });
		const calls = Array<string>(67).fill('foo();');
		const marked = `foo(); // eslint-disable-line stanza/${keeper}`;
		const code = [...calls, marked, ...calls].join('\n\n\n');
		const joined = [calls.join('\n'), marked, calls.join('\n')];
		const linter = new Linter();
		const messages = linter.verify(code, config);
		const fixes = messages.filter((message) => message.fix !== undefined);

		assert.deepEqual(
			fixes.map((message) => message.ruleId),
			[`stanza/${keeper}`, `stanza/${collapse}`, `stanza/${collapse}`],
		);

		assert.ok(fixes[0]?.fix);
		assert.equal(applyFix(code, fixes[0].fix), joined.join('\n\n\n'));

		const expected = joined.join('\n\n');

		assert.equal(linter.verifyAndFix(code, config).output, expected);
		assert.equal(fixOneByOne(code, config, 'first'), expected);
		assert.equal(fixOneByOne(code, config, 'last'), expected);
	});

	for (const size of [10, 100]) {
		it(`reads each of the ${size - 1} grouped ranges once and settles in either fix order`, () => {
			const calls = Array<string>(size).fill('foo();');
			const code = calls.join('\n\n\n');

			const enabled = {
				'collapse-extra-blank-lines': 'error',
				'separate-invocation-runs': 'error',
				'keep-statement-runs-together': 'error',
			} as const;

			const linter = new Linter();

			linter.verify(code, createConfig({}));

			const sourceCode = linter.getSourceCode();
			const settings = {};

			for (const name of Object.keys(enabled) as (keyof typeof enabled)[]) {
				const context = { id: `stanza/${name}`, sourceCode, settings, options: [], report: () => {} };
				rules[name].create(context as unknown as Rule.RuleContext);
			}

			const name = 'collapse-extra-blank-lines';
			const session = registerClaimant(sourceCode as never, `stanza/${name}`, settings, { name });

			assert.equal(session.readOwnedRemovals().length, size - 1);
			assert.equal(settled(code, enabled), calls.join('\n'));
		});
	}
});

it('reads the line of each region edit once across all sibling gaps', () => {
	const linter = new Linter();
	const count = 100;
	const code = lines('// #region X', 'foo();', '// #endregion X').repeat(count);

	linter.verify(code, createConfig({}));

	const name = 'separate-region-markers';
	const session = registerClaimant(linter.getSourceCode() as never, 'stanza/' + name, {}, { name });
	const edits = session.readRegionEdits();

	let reads = 0;

	assert.equal(edits.length, 2 * count);

	for (const edit of edits) {
		const { line } = edit;

		Object.defineProperty(edit, 'line', {
			get() {
				reads += 1;
				return line;
			},
		});
	}

	session.getOwnedGaps(name);
	assert.equal(reads, edits.length);
});
