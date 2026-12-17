import { pageLinkAttributes } from '../../src/address/links.ts';
import type { Rule, SourceSnippet } from '../../src/state/model.ts';
import { parseBlocks, plainText, renderBlocks, renderInline } from '../render/markdown.ts';

import { tableOf } from './guides.ts';
import { readRuleBody } from './rule-page.ts';
import {
	ExtractionError,
	normalize,
	pageName,
	readParagraph,
	repositoryFile,
	resolveLinks,
	skipBlank,
	splitPage,
	withFile,
	type SourceFile,
} from './source.ts';

/** The group the JS page lists the core rules of Stylelint under, after the rule families of JS Stanza. */
const stylelintGroup = 'CSS (Stylelint config)';

/** The value of a rule in the config: the primary option, and the secondary options as lists of strings. */
interface StylelintSetting {
	primary: string;
	secondary: Record<string, string[]>;
}

const quoted = (text: string): string => `'${text}'`;

/** Writes the entry of a rule as its page writes it, which the tests of the config check against the same object. */
function formatEntry(name: string, { primary, secondary }: StylelintSetting): string {
	const entries = Object.entries(secondary).map(([key, items]) => `${key}: [${items.map(quoted).join(', ')}]`);
	return `${quoted(name)}: [${[quoted(primary), ...(entries.length === 0 ? [] : [`{ ${entries.join(', ')} }`])].join(', ')}]`;
}

/** The rows of the options table that the setting gives: the primary option, then one row for each item of a secondary option. */
const optionRows = ({ primary, secondary }: StylelintSetting): string[] => [
	`\`${primary}\``,
	...Object.entries(secondary).flatMap(([key, items]) => items.map((item) => `\`${key}: [${quoted(item)}]\``)),
];

/**
 * Reads the `rules` object of the config, in the order the code writes it.
 * The object is JavaScript, which the build reads as JSON once its quotes, its bare keys and its trailing commas are made JSON's,
 * and a value of any other shape than a word with lists of words fails the build.
 */
export function parseStylelintConfig(file: string, text: string): Map<string, StylelintSetting> {
	const body = /^\trules: \{\n([\s\S]*?)^\t\},$/m.exec(normalize(text))?.[1];

	if (body === undefined) {
		throw new ExtractionError(file, 'there is no "rules: {" object, one tab in, that a "}," one tab in closes');
	}

	const json = `{${body}}`
		.replace(/'([^'\\]*)'/g, '"$1"')
		.replace(/([{,]\s*)([A-Za-z]+):/g, '$1"$2":')
		.replace(/,(\s*[\]}])/g, '$1');

	let parsed: unknown;

	try {
		parsed = JSON.parse(json);
	} catch {
		throw new ExtractionError(file, 'the rules object holds a value this build does not read; it reads a word with lists of words');
	}

	const settings = new Map<string, StylelintSetting>();

	for (const [name, value] of Object.entries(parsed as Record<string, unknown>)) {
		const [primary, secondary = {}, ...more] = Array.isArray(value) ? (value as unknown[]) : [];

		const lists = Object.entries(secondary as Record<string, unknown>);
		const words = (items: unknown): items is string[] => Array.isArray(items) && items.every((item) => typeof item === 'string');

		if (typeof primary !== 'string' || typeof secondary !== 'object' || more.length > 0 || !lists.every(([, items]) => words(items))) {
			throw new ExtractionError(file, `${name} is set to a value this build does not read; it reads ['<word>', { <key>: ['<word>', ...] }]`);
		}

		settings.set(name, { primary, secondary: Object.fromEntries(lists) as Record<string, string[]> });
	}

	if (settings.size === 0) {
		throw new ExtractionError(file, 'no rule was found in the rules object');
	}

	return settings;
}

/** A CSS example labels its segments `/* Before *\/` and `/* After *\/`, which the reader of the rule body reads as the `//` labels of a JS page. */
const asLineLabels = (code: string): string => code.replace(/^\/\* ((?:Before|After|Unchanged)(?: - .+)?) \*\/$/gm, '// $1');

/** Reads one rule page: the heading, the sentence under it, the entry of the config, the examples, the options table and the notes. */
function readStylelintRule(file: string, text: string, setting: StylelintSetting): Rule<SourceSnippet> {
	const { head, rest } = splitPage(file, resolveLinks(file, normalize(text)));
	const name = /^# ([a-z]+(?:-[a-z]+)*)$/.exec(head[0] ?? '')?.[1];

	if (name === undefined || name !== pageName(file)) {
		throw new ExtractionError(file, 'the first line is not "# <rule>", with the name of the file');
	}

	const description = readParagraph(head, skipBlank(head, 1));

	if (description.lines.length === 0) {
		throw new ExtractionError(file, 'the heading is not followed by a sentence on what the rule does');
	}

	const entry = formatEntry(name, setting);
	const [first, ...examples] = rest;

	if (first?.kind !== 'code' || first.lang !== 'js') {
		throw new ExtractionError(file, 'the first code fence is not the js fence that shows the entry of the config');
	}

	if (first.code.trim() !== entry) {
		throw new ExtractionError(file, `the page sets ${name} to ${first.code.trim()}, but index.mjs sets ${entry}`);
	}

	const chunks = examples.map((chunk) => (chunk.kind === 'code' ? { ...chunk, code: asLineLabels(chunk.code) } : chunk));

	const body = readRuleBody(file, head.slice(description.end).join('\n'), chunks, '//', {
		text: (markdown) => renderBlocks(parseBlocks(markdown), pageLinkAttributes),
	});

	const table = tableOf(file, chunks.flatMap((chunk) => (chunk.kind === 'text' ? [chunk.text] : [])).join('\n'), 'options');
	const listed = table.map((row) => (row[0] ?? '').trim());
	const expected = optionRows(setting);

	if (listed.join('\n') !== expected.join('\n')) {
		throw new ExtractionError(file, `the options table lists ${listed.join(', ')}, but index.mjs sets ${expected.join(', ')}, in that order`);
	}

	const sentence = description.lines.join(' ');

	return {
		id: name,
		title: '',
		group: stylelintGroup,
		summary: plainText(sentence),
		tier: 'error',
		onByDefault: true,
		level: 'always',
		stylelint: { entry },
		tierText: 'Core rule of Stylelint, on in stylelint-config-stanza',
		descriptionHtml: renderInline(sentence, pageLinkAttributes),
		examples: body.examples,
		parts: [{ kind: 'p', html: renderInline(`The config sets \`${entry}\`.`) }, ...body.parts],
		options: [],
		pageUrl: repositoryFile(file),
	};
}

/**
 * Reads the core rules of Stylelint that `stylelint-config-stanza` sets, one for each entry of its config, in the order of the config.
 * The build fails when a page and the config disagree on a rule, its entry or the rows of its options table.
 */
export function extractStylelint(pages: readonly SourceFile[], config: SourceFile): Rule<SourceSnippet>[] {
	const settings = parseStylelintConfig(config.file, config.text);

	for (const page of pages) {
		if (!settings.has(pageName(page.file))) {
			throw new ExtractionError(page.file, `${pageName(page.file)} has a page, but ${config.file} does not set it`);
		}
	}

	return [...settings].map(([name, setting]) => {
		const page = pages.find((candidate) => pageName(candidate.file) === name);

		if (page === undefined) {
			throw new ExtractionError(config.file, `${name} is set there but has no page`);
		}

		return withFile(page.file, () => readStylelintRule(page.file, page.text, setting));
	});
}
