import type { TSESTree } from '@typescript-eslint/utils';

/**
 * Matches the comments that annotate the line below them for a tool, which do not introduce a group.
 * TypeScript also reads `@ts-ignore` and `@ts-expect-error` behind the second star, and bundlers the `__PURE__` marks;
 * this reads them on the first line of a block only, which is where a one-line block puts them.
 */
const toolDirective =
	/^(?:\s*(?:@ts-(?:expect-error|ignore|nocheck|check)|eslint[- ]|istanbul |c8 |v8 |prettier-ignore|biome-ignore|oxlint-|@__PURE__|#__PURE__|@vite-ignore|webpackChunkName)|\*[^\S\n]*(?:@ts-(?:expect-error|ignore)|[@#]__PURE__))/;

/** Tells whether the text of a comment is a tool directive, such as `@ts-expect-error` or `eslint-disable-next-line`. */
export function isToolDirective(text: string): boolean {
	return toolDirective.test(text);
}

/**
 * Tells whether a comment is a JSDoc block, which editors and the compiler read as documentation: it opens with two stars, and a third star makes a banner.
 * A tool directive behind the two stars, such as `@ts-ignore`, is no documentation.
 */
export function isJsDocBlock(comment: TSESTree.Comment): boolean {
	const opensWithTwoStars = comment.type === 'Block' && /^\*(?!\*)./s.test(comment.value);
	return opensWithTwoStars && !isToolDirective(comment.value);
}

/** Matches a block tag that names the file and no declaration. A tag opens a line of the comment text, after any line end JavaScript reads and then optional whitespace and a `*`, as JSDoc reads a block tag. */
const fileTag = /(?:^|[\n\r\u2028\u2029])[ \t]*\*?[ \t]*@(?:license|preserve|copyright|file|fileoverview|overview|module|packageDocumentation)\b/;

/** Matches the TypeScript directives that judge a whole file, which TypeScript reads from a `//` or a `///` line comment only. */
const typeScriptFileDirective = /^\/?\s*@ts-(?:check|nocheck)\b/;

/** Matches the ESLint directives that judge a whole file, which ESLint reads from a block comment only. */
const eslintFileDirective = /^\s*(?:eslint-disable(?!-)|eslint-enable|eslint-env|eslint\s)/;

/**
 * Tells whether a comment is a tool directive for the whole file, such as a `// @ts-nocheck` or an `eslint-disable` block comment, rather than one for the line below it.
 * A line comment that starts with `eslint-disable` is no directive, because ESLint does not read one there,
 * and neither is a block comment that starts with `@ts-nocheck`, because TypeScript does not read one there.
 */
export function isFileDirective(comment: TSESTree.Comment): boolean {
	return comment.type === 'Line' ? typeScriptFileDirective.test(comment.value) : eslintFileDirective.test(comment.value);
}

/**
 * Tells whether a comment names the file and no statement: a `/*!` banner, a tool directive for the whole file such as `@ts-nocheck` or `eslint-disable`,
 * or a file-level tag such as `@license` or `@file`.
 * `separate-file-header` and `keep-jsdoc-block-with-declaration` both read it, so a comment is a file header to both rules or to neither.
 */
export function isFileLevelComment(comment: TSESTree.Comment): boolean {
	return comment.value.startsWith('!') || isFileDirective(comment) || fileTag.test(comment.value);
}

/** Reads the comma-separated rule IDs of an ESLint directive, dropping matching quotes around each ID. */
export function readDirectiveRuleIds(value: string): string[] {
	return value
		.split(',')
		.map((ruleId) => ruleId.trim().replace(/^(['"])(.*)\1$/su, '$2'))
		.filter((ruleId) => ruleId !== '');
}

/** Matches an `eslint-disable` or `eslint-enable` comment, with the rules it names and an optional `--` description. */
const suppressionPattern = /^\s*eslint-(disable|enable)(?:\s+((?:(?!--)[^])*?))?\s*(?:--[^]*)?$/;

/** A comment that opens or closes a suppression block, with the rules it names, sorted; no rule names every rule. */
export interface Suppression {
	readonly kind: 'start' | 'end';
	readonly rules: readonly string[];
}

/**
 * Reads a block comment as the opening or the closing comment of a suppression block, an `eslint-disable` or an `eslint-enable`,
 * or undefined for any other comment. ESLint reads neither from a line comment.
 */
export function readSuppression(comment: TSESTree.Comment): Suppression | undefined {
	const match = comment.type === 'Block' ? suppressionPattern.exec(comment.value) : null;

	if (match === null) {
		return undefined;
	}

	const rules = readDirectiveRuleIds(match[2] ?? '');
	return { kind: match[1] === 'disable' ? 'start' : 'end', rules: rules.toSorted() };
}

/** Tells whether the comments that lead a unit hold a JSDoc block, so the run of comments documents the unit as one. */
export function hasJsDocBlock(comments: readonly TSESTree.Comment[]): boolean {
	return comments.some(isJsDocBlock);
}
