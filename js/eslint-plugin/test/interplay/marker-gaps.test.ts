import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import { Linter } from 'eslint';
import tseslint from 'typescript-eslint';

import { configs } from '../../src/index.ts';
import { applyFix, createConfig, fixOneByOne, lines, readSuppressedMessages } from '../helpers.ts';

for (const parser of [undefined, tseslint.parser]) {
	describe('gap ownership with ' + (parser ? 'TypeScript' : 'Espree'), () => {
		const filename = parser ? 'file.tsx' : 'file.js';
		const options = { filename };

		const language: Linter.Config = {
			files: ['**/*.js', '**/*.tsx'],
			languageOptions: { ...(parser && { parser }), parserOptions: { ecmaFeatures: { jsx: true } } },
		};

		for (const level of ['recommended', 'stanza'] as const) {
			it(level + ' keeps a trailing directive on the line above the code it covers', () => {
				const linter = new Linter();
				const above = "import f from 'f';";

				for (const [rule, below] of [
					['no-var', 'var x = f();'],
					['eqeqeq', 'if (f() == 1) go();'],
				] as const) {
					for (const directive of ['// eslint-disable-next-line ' + rule, '/* eslint-disable-next-line ' + rule + ' */']) {
						const source = lines(above + ' ' + directive, below);
						const config: Linter.Config[] = [language, configs[level], { rules: { 'no-var': 'error', eqeqeq: 'error' } }];

						assert.deepEqual(linter.verify(source, config, options), []);

						assert.deepEqual(
							readSuppressedMessages(linter).map((message) => message.ruleId),
							[rule],
						);

						assert.equal(linter.verifyAndFix(source, config, options).output, source);
						assert.equal(linter.verifyAndFix(lines(above, directive, below), config, options).output, lines(above, '', directive, below));
					}
				}

				const note = above + ' // note';
				assert.equal(linter.verifyAndFix(lines(note, 'f();'), [language, configs[level]], options).output, lines(note, '', 'f();'));
			});
		}

		it('keeps a trailing directive that covers a region marker, including one that silences the padding itself', () => {
			const linter = new Linter();
			const config = [language, configs.stanza];

			for (const rule of ['name-closing-region-marker', 'separate-region-markers']) {
				const end = rule === 'name-closing-region-marker' ? '// #endregion' : '// #endregion X';
				const source = lines('// #region X', '', 'foo(); // eslint-disable-next-line stanza/' + rule, end);

				assert.deepEqual(linter.verify(source, config, options), []);

				assert.deepEqual(
					readSuppressedMessages(linter).map((message) => message.ruleId),
					['stanza/' + rule],
				);

				assert.equal(linter.verifyAndFix(source, config, options).output, source);
			}
		});

		it('counts a blank line below an empty region once, whichever action runs first', () => {
			const config = [language, configs.stanza];
			const linter = new Linter();
			const above = 'const x = <div>\u00a0<B /></div>;';
			const markers = ['// #region Empty', '// #endregion Empty'];

			for (const comment of ['/** Order */', '// Order']) {
				const below = [comment, 'export class A {}', 'go();'];
				const source = lines(above, ...markers, ...below);
				const expected = lines(above, '', ...below);
				const reports = linter.verify(source, config, options);

				const shape = () =>
					JSON.stringify(linter.getSourceCode().ast.body, (key, value) =>
						['parent', 'range', 'loc', 'start', 'end'].includes(key) ? undefined : value,
					);

				const before = shape();
				const sibling = comment.startsWith('/**') ? 'stanza/separate-documented-siblings' : 'stanza/separate-commented-siblings';

				assert.deepEqual(
					reports.map((message) => message.ruleId),
					['stanza/remove-empty-regions', sibling],
				);

				const action = reports[1]?.fix;
				assert.ok(action);

				const single = applyFix(source, action);

				assert.equal(single, lines(above, ...markers, '', ...below));

				assert.deepEqual(
					linter.verify(single, config, options).map((message) => message.ruleId),
					['stanza/remove-empty-regions'],
				);

				for (const order of ['first', 'last'] as const) {
					assert.equal(fixOneByOne(source, config, order, undefined, filename), expected);
				}

				assert.equal(linter.verifyAndFix(source, config, options).output, expected);
				assert.deepEqual(linter.verify(expected, config, options), []);
				assert.equal(shape(), before);
			}
		});
	});
}

it('requires a double slash for region markers in scripts', () => {
	const config: Linter.Config[] = createConfig({
		'name-closing-region-marker': 'error',
		'remove-empty-regions': 'error',
		'separate-region-markers': 'error',
	}).map((entry) => ({ ...entry, languageOptions: { sourceType: 'script' } }));

	const linter = new Linter();

	for (const opener of ['<!--', '-->']) {
		for (const code of [lines(opener + ' #region Section', 'go();', opener + ' #endregion'), lines('// #region Section', opener + ' #endregion')]) {
			assert.deepEqual(linter.verify(code, config), []);
			assert.equal(linter.verifyAndFix(code, config).output, code);
		}
	}

	const source = lines('// #region Section', '', 'go();', '', '// #endregion');
	assert.equal(linter.verifyAndFix(source, config).output, source.trimEnd() + ' Section\n');
});
