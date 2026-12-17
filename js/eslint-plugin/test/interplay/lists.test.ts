import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import { lines, readPresetRules, reporters, stable } from '../helpers.ts';

describe('the list rules', () => {
	// Each sample holds a blank line between two single-line elements, then a multi-line element right after them.
	const samples = [
		{
			kind: 'object-members',
			joined: lines('const o = {', '  a: 1,', '  b: 2,', '', '  c: {', '    d: 1,', '  },', '};'),
			code: lines('const o = {', '  a: 1,', '', '  b: 2,', '  c: {', '    d: 1,', '  },', '};'),
			tight: lines('const o = {', '  a: 1,', '  b: 2,', '  c: {', '    d: 1,', '  },', '};'),
			apart: lines('const o = {', '  a: 1,', '', '  b: 2,', '', '  c: {', '    d: 1,', '  },', '};'),
		},

		{
			kind: 'array-elements',
			joined: lines('const a = [', '  1,', '  2,', '', '  [', '    3,', '  ],', '];'),
			code: lines('const a = [', '  1,', '', '  2,', '  [', '    3,', '  ],', '];'),
			tight: lines('const a = [', '  1,', '  2,', '  [', '    3,', '  ],', '];'),
			apart: lines('const a = [', '  1,', '', '  2,', '', '  [', '    3,', '  ],', '];'),
		},

		{
			kind: 'enum-members',
			joined: lines('enum E {', '  A = 1,', '  B = 2,', '', '  C = f(', '    3,', '  ),', '}'),
			code: lines('enum E {', '  A = 1,', '', '  B = 2,', '  C = f(', '    3,', '  ),', '}'),
			tight: lines('enum E {', '  A = 1,', '  B = 2,', '  C = f(', '    3,', '  ),', '}'),
			apart: lines('enum E {', '  A = 1,', '', '  B = 2,', '', '  C = f(', '    3,', '  ),', '}'),
		},

		{
			kind: 'arguments',
			joined: lines('create(', '  a,', '  b,', '', '  (key) => {', '    warn(key);', '  },', ');'),
			code: lines('create(', '  a,', '', '  b,', '  (key) => {', '    warn(key);', '  },', ');'),
			tight: lines('create(', '  a,', '  b,', '  (key) => {', '    warn(key);', '  },', ');'),
			apart: lines('create(', '  a,', '', '  b,', '', '  (key) => {', '    warn(key);', '  },', ');'),
		},

		{
			kind: 'parameters',
			joined: lines('function make(', '  a: string,', '  b: string,', '', '  c: {', '    d: number;', '  },', ') {}'),
			code: lines('function make(', '  a: string,', '', '  b: string,', '  c: {', '    d: number;', '  },', ') {}'),
			tight: lines('function make(', '  a: string,', '  b: string,', '  c: {', '    d: number;', '  },', ') {}'),
			apart: lines('function make(', '  a: string,', '', '  b: string,', '', '  c: {', '    d: number;', '  },', ') {}'),
		},
	] as const;

	for (const { kind, code, joined, tight, apart } of samples) {
		const keep = `keep-single-line-${kind}-together`;
		const separate = `separate-multi-line-${kind}`;

		it(`judges the gaps of ${kind} independently of the other lists`, () => {
			const all = samples.map((sample) => sample.code).join('');

			for (const [rules, expected] of [
				[{ [keep]: 'error' }, tight],
				[{ [separate]: 'error' }, apart],
				[{ [keep]: 'error', [separate]: 'error' }, joined],
			] as const) {
				assert.equal(stable(all, rules), all.replace(code, expected));
			}
		});

		it(`keeps single-line ${kind} together and separates multi-line ones only at Stanza`, () => {
			assert.deepEqual(reporters(code, readPresetRules('none')), []);

			for (const level of ['minimal', 'recommended'] as const) {
				assert.deepEqual(reporters(code, readPresetRules(level)), []);
			}

			assert.deepEqual(reporters(code, readPresetRules('stanza')), [`stanza/${keep}`, `stanza/${separate}`]);
			assert.equal(stable(code, { ...readPresetRules('stanza'), [keep]: 'off' }), apart);
		});
	}

	it('keeps the array tight while separating the arguments around it', () => {
		const code = lines('run(', '  a,', '  [', '    b,', '', '    c,', '  ],', ');');
		const rules = { 'keep-single-line-array-elements-together': 'warn', 'separate-multi-line-arguments': 'error' } as const;

		assert.equal(stable(code, rules), lines('run(', '  a,', '', '  [', '    b,', '    c,', '  ],', ');'));
	});
});
