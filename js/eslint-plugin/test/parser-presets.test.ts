import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import { Linter } from 'eslint';
import tseslint from 'typescript-eslint';

import { configs } from '../src/index.ts';

import { fixOneByOne, formatWithPrettier, lines, readShape } from './helpers.ts';

for (const parser of [undefined, tseslint.parser]) {
	describe(parser === undefined ? 'Espree' : 'typescript-eslint', () => {
		const filename = parser === undefined ? 'file.js' : 'file.ts';
		const language: Linter.Config[] = parser === undefined ? [] : [{ files: ['**/*.ts'], languageOptions: { parser } }];

		for (const preset of [configs.minimal, configs.recommended, configs.stanza]) {
			for (const declaration of ['class A {}', 'export class A {}', 'export default class {}', 'export default class A {}']) {
				it(`${preset.name} keeps JSDoc with ${declaration}`, () => {
					const config = [...language, preset];
					const linter = new Linter();

					assert.deepEqual(linter.verify(declaration, config, { filename }), []);

					const result = linter.verifyAndFix(lines('/** A. */', '', declaration), config, { filename });

					assert.deepEqual(result.messages, []);
					assert.equal(result.output, lines('/** A. */', declaration));
				});
			}
		}

		const markers = lines('// #region February', '// #endregion');
		const sparse = lines('const months = [', "'January',", ',', markers, "'March',", '];');

		function checkRemoval(source: string): void {
			const config = [...language, configs.stanza];
			const withoutMarkers = (text: string): string => text.replace(/\/\/ #(?:end)?region.*$/gm, '');
			const shape = readShape(withoutMarkers(source));
			const check = (text: string): void => assert.equal(readShape(withoutMarkers(text)), shape);
			const linter = new Linter();

			const { output, messages } = linter.verifyAndFix(source, config, { filename });

			assert.deepEqual(messages, []);
			assert.doesNotMatch(output, /region/);

			check(output);
			assert.equal(linter.verifyAndFix(output, config, { filename }).output, output);

			for (const order of ['first', 'last'] as const) {
				assert.equal(fixOneByOne(source, config, order, check, filename), output);
			}
		}

		it('keeps the empty slot before and after Prettier', async () => {
			const formatted = await formatWithPrettier(sparse, filename);

			assert.equal(readShape(formatted), readShape(sparse));

			checkRemoval(sparse);
			checkRemoval(formatted);
		});

		it('keeps a comma before the markers', () => checkRemoval(lines('const a = [', '1', ',', markers, '2,', '];')));

		it('keeps a closing parenthesis after the markers', () => checkRemoval(lines('const a = [', '(1', markers, '),', '2,', '];')));

		it('keeps an opening parenthesis below the markers', () => checkRemoval(lines('const a = [', '1,', markers, '(', '2),', '];')));

		it('keeps a comma between empty regions', () => checkRemoval(lines('const a = [', '1,', markers, ',', markers, '2,', '];')));

		it('respects a directive that protects the region', () => {
			const source = lines('/* eslint-disable stanza/remove-empty-regions */', sparse.replace('#endregion', '#endregion February'));
			const result = new Linter().verifyAndFix(source, [...language, configs.stanza], { filename });

			assert.deepEqual(result.messages, []);
			assert.match(result.output, /#region February/);
			assert.equal(readShape(result.output), readShape(source));
		});
	});
}
