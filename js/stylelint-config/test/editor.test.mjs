import assert from 'node:assert/strict';
import { describe, it } from 'node:test';

import stylelint from 'stylelint';
import ts from 'typescript';

import config from '../index.mjs';
import syntax from '../syntax.mjs';

import { check } from './helpers.mjs';

const react = "import { css } from '@emotion/react';\n";
const body = '\ncolor: red;\n${baseStyles}\n&:hover {\n  color: blue;\n}\n';
const script = `${react}const x = css\`${body}\`;\n`;

/** Applies the edits from the end of the file so each range still points into the original source. */
async function applyEdits(code, count, codeFilename = 'src/example.tsx') {
	const { results } = await stylelint.lint({ code, codeFilename, config, computeEditInfo: true });
	const fixes = results[0].warnings.map((warning) => warning.fix).filter(Boolean);

	assert.equal(fixes.length, count);

	let edited = code;

	for (const {
		range: [start, end],
		text,
	} of fixes.toSorted((left, right) => right.range[0] - left.range[0])) {
		assert.match(code.slice(start, end), /^\s+$/);
		assert.match(text, /^\s*$/);

		edited = edited.slice(0, start) + text + edited.slice(end);
	}

	assert.equal(edited, (await check(code, true, codeFilename)).code);

	return edited;
}

describe('script diagnostics', () => {
	async function expectWarning(code, range, message) {
		for (const computeEditInfo of [false, true]) {
			const { results } = await stylelint.lint({ code, codeFilename: 'src/example.tsx', config, computeEditInfo });
			const { warnings } = results[0];

			assert.equal(warnings.length, 1);

			const [{ line, column, endLine, endColumn, text }] = warnings;
			assert.deepEqual([line, column, endLine, endColumn], range);

			if (message) {
				assert.equal(text, message + ' (CssSyntaxError)');
			}
		}
	}

	it('ends a block warning immediately after its brace and edits only the gap above it', async () => {
		for (const selector of ['&:hover', 'a', 'a[href $= ".pdf"]', '@media print']) {
			const code = react + 'css`color: red;\n' + selector + ' {\n color: blue;\n}`;';

			await expectWarning(code, [3, 1, 5, 2]);
			assert.equal(await applyEdits(code, 1), code.replace(';\n' + selector, ';\n\n' + selector));
		}
	});

	it('preserves end offsets and columns on the first line of a template', () => {
		const code = react + 'const x = css`a { color:red; }`;';
		const rule = syntax.parse(code).first.first;

		assert.deepEqual(rule.source.end, { line: 2, column: 30, offset: code.indexOf('}`') + 1 });
		assert.deepEqual(rule.first.source.end, { line: 2, column: 28, offset: code.indexOf('; }') + 1 });
	});

	it('keeps declaration warnings through the semicolon', async () => {
		const code = react + 'css`a {\n color: red;\n}\ncolor: blue;`;';

		await expectWarning(code, [5, 1, 5, 13]);
		assert.equal(await applyEdits(code, 1), code.replace('}\n', '}\n\n'));
	});

	it('reports script text for a substitution inside an at-rule name or a Stylelint directive', async () => {
		for (const expression of ['theme.media', 'getMedia(theme)', 'theme["primary"]']) {
			const value = '${' + expression + '}';

			for (const [body, reason] of [
				['@' + value + ' { color:red; }', 'Unknown word ' + expression],
				['/* stylelint-enable ' + value + ' */ a { color: red; }', '"' + value + '" has not been disabled'],
				['a { color: /* stylelint-enable ' + value + ' */ red; }', '"' + value + '" has not been disabled'],
			]) {
				const code = react + 'css`' + body + '`;';

				for (const computeEditInfo of [false, true]) {
					const { results } = await stylelint.lint({ code, codeFilename: 'src/example.tsx', config, computeEditInfo });

					assert.deepEqual(
						results[0].warnings.map(({ text }) => text),
						[reason + ' (CssSyntaxError)'],
					);
				}
			}
		}
	});

	it('reports original tokens and script positions for invalid CSS', async () => {
		await expectWarning(react + 'css`$bogus`;', [2, 5, 2, 11], 'Unknown word $bogus');
		await expectWarning(react + 'css`a { $red; }`;', [2, 9, 2, 13], 'Unknown word $red');
		await expectWarning(react + 'css`a {\n $red;\n}`;', [3, 2, 3, 6], 'Unknown word $red');
		await expectWarning(react + 'css`a { /* $red */`;', [2, 5, undefined, undefined], 'Unclosed block');
	});
});

describe('Stylelint editor fixes', () => {
	it('edits only the gap after a standalone interpolation', async () => {
		for (const newline of ['\n', '\r\n']) {
			const code = script.replaceAll('\n', newline);
			assert.equal(await applyEdits(code, 1), code.replace('&:hover', `${newline}&:hover`));
		}
	});

	it('keeps a byte order mark at the start of the script or the template', async () => {
		for (const code of [`\uFEFF${script}`, script.replace(body, `\uFEFF${body}`)]) {
			assert.equal(await applyEdits(code, 1), code.replace('&:hover', '\n&:hover'));
		}
	});

	it('keeps separate ranges in sibling templates and nested blocks', async () => {
		const code = `${script}const y = css\`@media print {\n.card {${body}}\n}\`;\n`;
		assert.equal(await applyEdits(code, 2), code.replaceAll('&:hover', '\n&:hover'));
	});

	it('keeps the edit of a nested template separate from the one beside it', async () => {
		const code = script.replace('${baseStyles}', '${css`' + body + '`}');
		assert.equal(await applyEdits(code, 2), code.replaceAll('&:hover', '\n&:hover'));
	});

	it('restores a nested keyframes tag inside the range of the outer template', async () => {
		const code = script.replace('{ css }', '{ css, keyframes }').replace('${baseStyles}', '${keyframes`from { opacity: 0; }`}');
		assert.equal(await applyEdits(code, 1), code.replace('&:hover', '\n&:hover'));
	});

	it('separates a trailing interpolation from the block above it', async () => {
		const code = script.replace(body, '\n&:hover {\n  color: blue;\n}\n${tail}\n');
		assert.equal(await applyEdits(code, 1), code.replace('${tail}', '\n${tail}'));
	});

	it('keeps stylesheet edits local in CSS and SCSS', async () => {
		for (const extension of ['css', 'scss']) {
			const code = '.card {\ncolor: red;\n&:hover {\n  color: blue;\n}\n}\n';
			assert.equal(await applyEdits(code, 1, `src/example.${extension}`), code.replace('&:hover', '\n&:hover'));
		}
	});
});

describe('declaration fixes', () => {
	const rules = { 'color-hex-length': 'short', 'length-zero-no-unit': true, 'font-weight-notation': 'numeric' };

	async function verify(code, expected, extension = 'tsx', extra = {}) {
		const options = { code, codeFilename: 'src/example.' + extension, config: { ...config, rules: { ...config.rules, ...rules, ...extra } } };
		const { results } = await stylelint.lint({ ...options, computeEditInfo: true });

		assert.equal(results[0].warnings.length, 1);

		const {
			range: [start, end],
			text,
		} = results[0].warnings[0].fix;

		assert.equal(code.slice(0, start) + text + code.slice(end), expected);
		assert.equal((await stylelint.lint({ ...options, fix: true })).code, expected);
		assert.deepEqual((await stylelint.lint({ ...options, code: expected })).results[0].warnings, []);
		assert.equal((await stylelint.lint({ ...options, code: expected, fix: true })).code, expected);
	}

	it('compares literal declaration values by their source spelling', async () => {
		for (const value of ['${theme.primary}', '${theme?.palette.$primary}', '${getColor(theme)}', '"${w === "0px" ? "#ff0000" : "#ffffff"}"']) {
			const code = react + 'css`a { color:' + value + '; }`;';
			const allowed = { 'declaration-property-value-allowed-list': { color: [value] } };
			const options = { code, codeFilename: 'src/example.tsx', config: { ...config, rules: { ...config.rules, ...rules, ...allowed } } };

			assert.deepEqual((await stylelint.lint({ ...options, computeEditInfo: true })).results[0].warnings, []);
			assert.equal((await stylelint.lint({ ...options, fix: true })).code, code);
		}
	});

	for (const [position, body] of [
		['leading', '${foo()}\ncolor: red;'],
		['trailing', 'color: red;\n${foo()}'],
	]) {
		it('compares a ' + position + ' standalone interpolation by its source spelling', async () => {
			const code = react + 'css`' + body + '`;';
			const allowed = { 'declaration-property-value-allowed-list': { '/.*/': ['red', '${foo()}'] } };
			const options = { code, codeFilename: 'src/example.tsx', config: { ...config, rules: { ...config.rules, ...rules, ...allowed } } };

			assert.deepEqual((await stylelint.lint({ ...options, computeEditInfo: true })).results[0].warnings, []);
			assert.equal((await stylelint.lint({ ...options, fix: true })).code, code);

			const rejected = await stylelint.lint({ ...options, code: code.replace('foo()', 'bar()') });

			assert.equal(rejected.results[0].warnings.length, 1);
			assert.ok(rejected.results[0].warnings[0].text.includes('${bar()}'));
		});
	}

	const shorthand = { 'declaration-block-no-redundant-longhand-properties': true };

	async function checkMerge(code, expected, extra = {}, editor = expected) {
		const options = { code, codeFilename: 'src/example.tsx', config: { ...config, rules: { ...config.rules, ...shorthand, ...extra } } };
		const { results } = await stylelint.lint({ ...options, computeEditInfo: true });
		const fixes = results[0].warnings.map((warning) => warning.fix).filter(Boolean);

		let edited = code;

		for (const {
			range: [start, end],
			text,
		} of fixes.toSorted((left, right) => right.range[0] - left.range[0])) {
			edited = edited.slice(0, start) + text + edited.slice(end);
		}

		assert.equal(edited, editor);
		assert.equal((await stylelint.lint({ ...options, fix: true })).code, expected);
	}

	for (const [longhands, shorthandValue] of [
		['column-gap:${size}; row-gap:${other};', 'gap:${other} ${size};'],
		['column-gap:${x}; background-color:blue; row-gap:${y};', 'gap:${y} ${x}; background-color:blue;'],
		['margin-left:${x}; color:red; margin-top:${y}; margin-right:0; margin-bottom:0;', 'margin:${y} 0 0 ${x}; color:red;'],
		['column-gap:${x} !important; color:red; row-gap:${y} !important;', 'gap:${y} ${x} !important; color:red;'],
		['left:${x}; top:${y}; right:0; bottom:0;', 'inset:${y} 0 0 ${x};'],
		['padding-top:${a}; padding-bottom:${a}; padding-left:${b}; padding-right:${b};', 'padding:${a} ${b} ${a} ${b};'],
	]) {
		it('keeps each read when Stylelint changes the order in ' + longhands, async () => {
			const code = react + 'css`a { color:${color()}; ' + longhands + ' }`;';
			await verify(code, code.replace(longhands, shorthandValue), 'tsx', shorthand);
		});
	}

	it('fixes the margin and the blank line in one file fix or two editor edits', async () => {
		const longhands = 'margin-left: ${theme.space.sm}; margin-right: ${theme.space.md}; margin-top: 0; margin-bottom: 0;';
		const code = react + 'css`' + longhands + '\n&:hover {\n color: red;\n}`;';
		const merged = code.replace(longhands, 'margin: 0 ${theme.space.md} 0 ${theme.space.sm};');
		const expected = merged.replace('\n&', '\n\n&');

		await checkMerge(code, expected, {}, merged);
		await verify(merged, expected, 'tsx', shorthand);
	});

	it('merges styled-components theme arrows and adds the blank line before hover', async () => {
		const left = '${({ theme }) => theme.space.sm}';
		const right = '${({ theme }) => theme.space.md}';
		const longhands = `margin-left: ${left};\n  margin-right: ${right};\n  margin-top: 0;\n  margin-bottom: 0;`;
		const code = "import styled from 'styled-components';\nconst Card = styled.div`\n  " + longhands + '\n  &:hover {\n    color: red;\n  }\n`;';
		const merged = code.replace(longhands, `margin: 0 ${right} 0 ${left};`);
		const expected = merged.replace('\n  &', '\n\n  &');

		await checkMerge(code, expected, {}, merged);
		await verify(merged, expected, 'tsx', shorthand);
	});

	it('keeps a safe editor fix in another block when the template also holds conflicting margins', async () => {
		const gap = 'column-gap:${x}; row-gap:${y};';
		const margin = 'margin-left:${left}; margin-block:0; margin-top:${top}; margin-right:0; margin-bottom:0;';
		const code = react + 'css`a { ' + gap + ' } b { ' + margin + ' }`;';
		const edited = code.replace(gap, 'gap:${y} ${x};');

		await checkMerge(code, code, {}, edited);
		await checkMerge(edited, edited);
	});

	it('discards other file fixes in the same template when a transition would repeat a read', async () => {
		const duration = 'transition-duration:${duration}; transition-property:color, opacity; transition-timing-function:ease; transition-delay:0s;';
		const code = react + 'css`a { ' + duration + ' color:#ffffff; }`;';
		const color = { 'color-hex-length': 'short' };

		await checkMerge(code, code, color, code.replace('#ffffff', '#fff'));
	});

	for (const declarations of [
		'transition-duration:${speed()}; transition-property:color, opacity; transition-timing-function:ease; transition-delay:0s;',
		'transition-duration:${duration()}ms, ${other()}ms; transition-property:opacity; transition-timing-function:ease; transition-delay:0s;',
		'transition-duration:${speed()}, ${speed()}; transition-property:color; transition-timing-function:ease; transition-delay:0s;',
		'column-gap:${size()}; row-gap:${other()};',
		'column-gap:${size}; row-gap:${other()};',
		'column-gap:${theme[size]}; row-gap:${other};',
		'column-gap:${size}; color:${getColor()}; row-gap:${other};',
		'column-gap:${x}; gap:1px; row-gap:${y};',
		'column-gap:${x} !important; grid-gap:1px !important; row-gap:${y} !important;',
		'column-gap:${x} !important; row-gap:${y};',
		'column-gap:${x}; GAP:1px; row-gap:${y};',
		'column-gap:${x}; grid-gap:1px; row-gap:${y};',
		'column-gap:${x}; grid-row-gap:1px; row-gap:${y};',
		'column-gap:${x}; g\\61p:1px; row-gap:${y};',
		'column-gap:${x}; all:initial; row-gap:${y};',
		'margin-left:${x}; margin-inline-end:14px; margin-right:${y}; margin-top:0; margin-bottom:0;',
		'margin-left:${x}; margin-block:0; margin-top:${y}; margin-right:0; margin-bottom:0;',
		'padding-left:${x}; padding-inline:0; padding-right:${y}; padding-top:0; padding-bottom:0;',
		'left:${x}; inset-block:0; top:${y}; right:0; bottom:0;',
		'border-left-color:${x}; border:0; border-top-color:${y}; border-right-color:red; border-bottom-color:red;',
		'margin-top:0; margin-right:0; margin-bottom:-${bottom}; margin:var(--x) ${side}px; margin-left:${left};',
		'column-gap:${size}; ${mixin} row-gap:${other};',
		'row-gap:${size()} /* ${note()} */; column-gap:2px;',
		'row-gap:${size()}; column-gap: /* ${note} */ 2px;',
		'row-gap:2px; column-gap: /* ${note} */ ${size()};',
	]) {
		it('keeps the template when a shorthand could change the result in ' + declarations, async () => {
			const code = react + 'css`a { ' + declarations + ' }`;\ncss`row-gap:1px; column-gap:2px;`;';
			const expected = code.replace('row-gap:1px; column-gap:2px;', 'gap:1px 2px;');

			await checkMerge(code, expected);
			await checkMerge(expected, expected);
		});
	}

	for (const [nested, fixed] of [
		['row-gap:3px; column-gap:4px;', 'gap:3px 4px;'],
		['color:#ff0000;', 'color:#f00;'],
	]) {
		it('keeps a shorthand beside a nested edit of ' + nested, async () => {
			const code = react + 'css`row-gap:1px; column-gap:2px; ${css`' + nested + '`}`;';
			const expected = react + 'css`gap:1px 2px; ${css`' + fixed + '`}`;';
			const color = { 'color-hex-length': 'short' };
			const editor = nested.startsWith('color') ? code.replace(nested, fixed) : expected;

			await checkMerge(code, expected, color, editor);
			await checkMerge(editor, expected, color);
			await checkMerge(expected, expected, color);
		});
	}

	it('keeps a shorthand beside a CSS escape in a tagged template', async () => {
		for (const escape of ['\\2192', '\\\\2192']) {
			const code = "import styled from '@emotion/styled';\n" + 'styled.div`a { row-gap:1px; column-gap:2px; content:"' + escape + '"; }`;';
			const expected = code.replace('row-gap:1px; column-gap:2px;', 'gap:1px 2px;');

			await verify(code, expected, 'tsx', shorthand);
		}
	});

	it('reads a TypeScript assertion in a longhand and beside it', async () => {
		for (const value of ['${<string>width}', '1px']) {
			const code = react + 'css`a { row-gap:2px; column-gap: ' + value + '; width:${<string>width}; }`;';
			const expected = code.replace('row-gap:2px; column-gap: ', 'gap:2px ');

			await verify(code, expected, 'ts', shorthand);
		}
	});

	it('applies the zero unit fix to the new shorthand on the next pass', async () => {
		const code = react + 'css`a { row-gap:${size()}; column-gap:0px; }`;';
		const merged = react + 'css`a { gap:${size()} 0px; }`;';
		const expected = merged.replace('0px', '0');
		const zero = { 'length-zero-no-unit': true };

		await checkMerge(code, merged, zero);
		await checkMerge(merged, expected, zero);
		await checkMerge(expected, expected, zero);
	});

	it('keeps both values when a shorthand replaces the first declaration', async () => {
		for (const row of ['${size()}', '${p => p.gap}', '${sizes[0]}', '${size}', '${theme.gap}', '1px']) {
			for (const column of ['2px', '${other()}']) {
				const code = react + 'css`a { row-gap:' + row + '; column-gap:' + column + '; }`;';
				const expected = react + 'css`a { gap:' + row + ' ' + column + '; }`;';

				await verify(code, expected, 'tsx', shorthand);
			}
		}
	});

	it('rejects a shorthand that omits one of two identical calls', () => {
		const code = react + 'css`a { row-gap:calc(${size()} + ${size()}); }`;';
		const document = syntax.parse(code);
		const declaration = document.first.first.first;

		declaration.prop = 'gap';
		declaration.value = '${size()} 2px';

		assert.equal(document.toString(syntax), code);
	});

	it('keeps JavaScript when a rule replaces the parsed value directly', () => {
		const code = react + 'css`a { content: "${w === "0px" ? "tiny" : "wide"}"; }`;';
		const document = syntax.parse(code);
		const declaration = document.first.first.first;

		declaration.value = declaration.value.replace('0px', '0');

		assert.equal(document.toString(syntax), code);
		assert.equal(declaration.toString(syntax), 'content: "${w === "0px" ? "tiny" : "wide"}"');
	});

	it('fixes CSS beside matching JavaScript lengths and colors without editing the expression', async () => {
		const expression = '${w === "0px" ? "#ff0000" : "#ffffff"}';
		const mixed = react + 'css`a { margin:0px ' + expression + '; }`;';

		await verify(mixed, mixed.replace('margin:0px', 'margin:0'));

		for (const value of ['"' + expression + '"', expression]) {
			const code = react + 'css`a { content: ' + value + '; margin: 0px; }`;';
			await verify(code, code.replace('margin: 0px', 'margin: 0'));
		}
	});

	it('replaces the entire value and preserves the final semicolon when present', async () => {
		for (const [value, fixed] of [
			['color:#ff0000', 'color:#f00'],
			['margin:0px', 'margin:0'],
			['font-weight:bold', 'font-weight:700'],
		]) {
			for (const semicolon of ['', ';']) {
				const css = 'a { ' + value + semicolon + ' }';

				for (const extension of ['css', 'scss']) {
					await verify(css, css.replace(value, fixed), extension);
				}

				for (const prefix of ['a { ', 'a {\n display:block;\n ${base}\n ']) {
					const code = react + 'css`' + prefix + value + semicolon + ' }`;';
					await verify(code, code.replace(value, fixed));
				}
			}
		}
	});
});

describe('JavaScript in CSS strings', () => {
	it('keeps a comment terminator in JavaScript and reports the real gap after a multiline expression', async () => {
		const code = react + 'css`/* ${label ?? "*/ @support"} */\ncontent: "${flag ?\n"Email; @support" : "hi"}";\n@media print { color: red; }`;';
		const { results } = await check(code);

		assert.deepEqual(
			results[0].warnings.map(({ rule, line, column }) => [rule, line, column]),
			[['at-rule-empty-line-before', 5, 1]],
		);

		assert.equal(await applyEdits(code, 1), code.replace('@media', '\n@media'));
	});

	it('leaves punctuation inside the expression and edits the next at-rule', async () => {
		for (const expression of [
			'label ?? "Email; @support"',
			"label ?? 'Email; @support'",
			'open ? "a; b" : "c"',
			'label ?? "https://example.com"',
			'label.replace(/"; @y/, "")',
			'label /* " hello; @support */',
			'flag ? `say "Email; @support` : "other"',
			'select({ fallback:\n "x; @support" })',
		]) {
			const quote = expression.includes("'") ? "'" : '"';
			const value = quote + '${' + expression + '}' + quote;

			for (const newline of ['\n', '\r\n']) {
				const code = (react + 'css`&::after { content: ' + value + ';\n@media print { color:red; } }`;').replaceAll('\n', newline);
				const expected = code.replace('@media', newline + '@media');

				assert.equal(await applyEdits(code, 1), expected);
				assert.equal(ts.createSourceFile('example.tsx', expected, ts.ScriptTarget.Latest).parseDiagnostics.length, 0);
				assert.deepEqual((await check(expected)).results[0].warnings, []);
				assert.equal((await check(expected, true)).code, expected);
			}
		}
	});
});

describe('CSS in declaration values', () => {
	const nested = 'css`a {\n color: red;\n}\nb {\n color: blue;\n}`';
	const fixed = nested.replace('}\nb', '}\n\nb');

	it('fixes nested styles beside a quoted fallback in a value and a standalone expression', async () => {
		const expression = '${flag ? ' + nested + ' : "Email; @support"}';
		const code = react + 'css`content: "' + expression + '";\n' + expression + '`;';
		const expected = code.replaceAll(nested, fixed);

		assert.equal(await applyEdits(code, 2), expected);
		assert.deepEqual((await check(expected)).results[0].warnings, []);
		assert.equal((await check(expected, true)).code, expected);
	});

	it('fixes the nested rule at its script offset in the editor and the whole file', async () => {
		for (const newline of ['\n', '\r\n']) {
			const code = (react + 'const label = "🪑";\nconst x = css`background: ${' + nested + '};`;\n').replaceAll('\n', newline);
			const expected = code.replace('b {', newline + 'b {');

			assert.equal(await applyEdits(code, 1), expected);
			assert.deepEqual((await check(expected)).results[0].warnings, []);
			assert.equal((await check(expected, true)).code, expected);
		}
	});

	it('fixes nested templates inside prefixed properties with or without a leading interpolation', async () => {
		for (const prefix of ['_', '*']) {
			for (const before of ['', '${base}\n']) {
				const code = react + 'css`' + before + prefix + 'color: ${' + nested + '};`;';
				const expected = code.replace(nested, fixed);

				assert.equal(await applyEdits(code, 1), expected);
				assert.deepEqual((await check(expected)).results[0].warnings, []);
				assert.equal((await check(expected, true)).code, expected);
			}
		}
	});

	it('changes only the imported occurrences beside identical shadowed and quoted text', async () => {
		const prefix = react + 'const x = css`background: ${pick((css) => ' + nested + ', "css", ';
		const suffix = ', (css) => ' + nested + ')};`;\n';
		const code = prefix + nested + ', ' + nested + suffix;
		const expected = prefix + fixed + ', ' + fixed + suffix;

		assert.equal(await applyEdits(code, 2), expected);
		assert.deepEqual((await check(expected)).results[0].warnings, []);
		assert.equal((await check(expected, true)).code, expected);
	});

	it('restores only each direct child when a value holds another nested declaration', async () => {
		const code = react + 'const x = css`background: ${css`color: ${' + nested + '};`};`;\n';
		const expected = code.replace(nested, fixed);

		assert.equal(await applyEdits(code, 1), expected);
		assert.deepEqual((await check(expected)).results[0].warnings, []);
		assert.equal((await check(expected, true)).code, expected);
	});

	it('keeps an independent editor edit for a nested selector after the whole-file fix', async () => {
		const code = react + 'const x = css`${' + nested + '}:hover & { color: red; }`;\n';

		assert.equal((await check(code, true)).code, code);

		const { results } = await stylelint.lint({ code, codeFilename: 'src/example.tsx', config, computeEditInfo: true });

		const {
			range: [start, end],
			text,
		} = results[0].warnings[0].fix;

		const edited = code.slice(0, start) + text + code.slice(end);

		assert.equal(edited, code.replace(nested, fixed));
		assert.deepEqual((await check(edited)).results[0].warnings, []);
	});
});

describe('templates in styled attributes', () => {
	const prefix = "import styled, { css } from 'styled-components';\nconst x = ";
	const rules = '`a {\n color: red;\n}\nb {\n color: blue;\n}`';
	const styled = 'styled.div.attrs({ $styles: css' + rules + ' })' + rules;

	for (const [position, expression] of [
		['at the top level', styled],
		['inside an interpolation', 'css`${' + styled + '}`'],
	]) {
		it('fixes the attribute and body in source order ' + position, async () => {
			const source = prefix + expression + ';\nconst end = "🪑";\n';
			const expected = source.replaceAll('}\nb', '}\n\nb');

			assert.equal(await applyEdits(source, 2), expected);
			assert.deepEqual((await check(expected)).results[0].warnings, []);
			assert.equal((await check(expected, true)).code, expected);
		});
	}
});

describe('script boundaries', () => {
	const imports = react + "import styled from '@emotion/styled';\n";
	const neighbor = 'const y = css`color: red;\n&:focus {\n color: blue;\n}`;\n';

	async function verify(body, count = 1, suffix = neighbor) {
		const code = imports + body + suffix;
		const expected = code.replaceAll('\n&:focus', '\n\n&:focus').replaceAll(';\na[href', ';\n\na[href').replaceAll('}\n${base}', '}\n\n${base}');

		assert.equal(await applyEdits(code, count), expected);
		assert.equal(ts.createSourceFile('example.tsx', expected, ts.ScriptTarget.Latest).parseDiagnostics.length, 0);
		assert.deepEqual((await check(expected)).results[0].warnings, []);
		assert.equal((await check(expected, true)).code, expected);
	}

	it('keeps suffix selectors in clean scripts and edits only whitespace above them', async () => {
		for (const operator of [' $=', '$=', ' ^=']) {
			const selector = 'a[href' + operator + ' ".pdf"] {\n color: red;\n}';

			await verify('css`' + selector + '`;\n', 0, '');
			await verify('css`color: ${ink};\n' + selector + '`;\n', 2);
		}
	});

	it('keeps a property prefix separate from the interpolation above it', async () => {
		for (const prefix of ['_', '*', '']) {
			const code = 'css`${base}\n' + prefix + 'color: red;`;\n';

			await verify(code, 0, '');
			await verify(code);
			await verify(code.replace('${base}', '.title { color: blue; }\n${base}'), 2);
		}
	});

	it('leaves a template alone when the parser would reverse the byte order mark', async () => {
		await verify('css`\uFFFEcolor: red;\n&:hover {\n color: blue;\n}`;\n');
	});

	it('shows the original suffix test to selector rules and keeps a substitution beside an edit', async () => {
		const selector = 'a[href $= "${extension}"]';
		const code = imports + 'css`color: red;\n' + selector + ' {\n color: blue;\n}\n&:focus {\n color: green;\n}`;\n';

		for (const extension of ['js', 'tsx']) {
			const from = 'src/example.' + extension;

			assert.equal(syntax.parse(code, { from }).first.nodes[1].selector, selector);
			assert.equal(await applyEdits(code, 1, from), code.replace('&:focus', '\n&:focus'));
		}
	});

	it('keeps the same suffix test in CSS and SCSS', async () => {
		const code = '.card {\ncolor: red;\na[href $= ".pdf"] {\n color: blue;\n}\n}\n';

		for (const extension of ['css', 'scss']) {
			assert.equal(await applyEdits(code, 1, 'src/example.' + extension), code.replace('a[href', '\na[href'));
		}
	});

	it('checks a sibling after a selector with an interpolated first token', async () => {
		for (const selector of ['${Button}', '${Button}:hover']) {
			await verify('css`' + selector + '\n{ color: red; }`;\n');
			await verify('css`' + selector + ' {\ncolor: red;\n&:focus {\n color: blue;\n}\n}`;\n', 2);
		}
	});

	it('checks a sibling after an unrelated call to a styled factory', async () => {
		for (const call of ['styled.reset()', 'styled(Card)()', 'styled.reset(1)']) {
			await verify('function render(styled) { ' + call + '; return styled.div`not { CSS`; }\n');
		}
	});

	it('locates leading interpolations and nested templates after an arrow', async () => {
		for (const factory of ['styled.div', 'styled(Card)']) {
			for (const space of ['', ' ', ' /* styles */ ']) {
				const prefix = factory + '((p) =>' + space + '`';

				await verify(prefix + '${p.styles}`);\n');
				await verify(prefix + '${css`color: red;\n&:focus {\n color: blue;\n}`}`);\n', 2);
			}
		}
	});
});
