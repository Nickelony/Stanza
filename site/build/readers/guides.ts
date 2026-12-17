import { blobUrl, pageLinkAttributes } from '../../src/address/links.ts';
import {
	optionId,
	type Option,
	type OptionExample,
	type Rule,
	type RuleExample,
	type RulePair,
	type RulePart,
	type SourceCatalog,
	type SourceSnippet,
} from '../../src/state/model.ts';
import { parseBlocks, plainText, readTable, renderBlocks, renderInline, type RawBlock } from '../render/markdown.ts';

import { ruleLevels, type LeveledRule } from './levels.ts';
import { readLead, readRuleBody } from './rule-page.ts';
import { ExtractionError, normalize, pageName, repositoryFile, resolveLinks, skipBlank, splitPage, withFile } from './source.ts';

/** How each language labels rules and examples. */
export interface GuideFlavor {
	/** The directory of the rule pages under the repository root. */
	rules: string;

	/** What starts the label of a segment of an example: `//`, `--` or `#`. */
	comment: string;

	/** The first line of a rule page, with the `id` and, where the page has one, the `title` as named groups. */
	heading: RegExp;

	/** The `Rule.onByDefault` of a rule at a level: whether the tool applies it before the visitor configures anything. */
	shipsOn(level: LeveledRule): boolean;
}

/** A rule page as the shared reader sees it, before the language joins it to its code. */
export interface GuideRule {
	file: string;
	id: string;
	title: string;
	level: LeveledRule;
	summary: string;
	tierText: string;
	descriptionHtml: string;
	examples: RuleExample<SourceSnippet>[];
	parts: RulePart[];
	pageUrl: string;

	/** The Markdown of each `##` section, by its heading, so a language reads its option tables from the sections it owns. */
	sections: Map<string, string>;

	/** The fenced blocks of the `Settings` section, the only section after the examples that holds any. */
	settingFences: SourceSnippet[];

	/** The text inside code spans and fences, where a page names a key of an option. */
	code: string;
}

/** A row of the rule table of a readme. */
interface GuideReadmeRow {
	group: string;
	id: string;
	page: string;
	level: LeveledRule;
	summary: string;
}

/** Reads the first table of a section's Markdown as rows of raw cells. */
export function tableOf(file: string, section: string | undefined, name: string): string[][] {
	const table = withFile(file, () => parseBlocks(section ?? '')).find(
		(block): block is Extract<RawBlock, { kind: 'table' }> => block.kind === 'table',
	);

	if (!table) {
		throw new ExtractionError(file, `the "${name}" section has no table`);
	}

	return table.rows;
}

/** Splits Markdown without fences into the text before the first `##` heading and the sections after it. */
function splitSections(text: string): Array<{ heading: string | null; text: string }> {
	const pieces: Array<{ heading: string | null; lines: string[] }> = [{ heading: null, lines: [] }];

	for (const line of text.split('\n')) {
		const heading = /^## (.+)$/.exec(line)?.[1];

		if (heading === undefined) {
			pieces[pieces.length - 1]!.lines.push(line);
		} else {
			pieces.push({ heading, lines: [] });
		}
	}

	return pieces.map((piece) => ({ heading: piece.heading, text: piece.lines.join('\n') }));
}

/** Reads a rule page: the heading, the level line, the description, the examples, and every `##` section after them. */
export function parseGuideRule(file: string, text: string, flavor: GuideFlavor): GuideRule {
	return withFile(file, () => readGuideRule(file, resolveLinks(file, normalize(text)), flavor));
}

function readGuideRule(file: string, text: string, flavor: GuideFlavor): GuideRule {
	const { head, rest } = splitPage(file, text);
	const heading = flavor.heading.exec(head[0] ?? '')?.groups;

	if (!heading?.['id']) {
		throw new ExtractionError(file, `the first line does not match ${flavor.heading}`);
	}

	const id = heading['id'];
	const title = heading['title'] ?? '';

	if (pageName(file) !== (title === '' ? id : `${id}-${title}`)) {
		throw new ExtractionError(file, `the heading names ${id}${title === '' ? '' : ` - ${title}`}, which the file name does not`);
	}

	const lead = readLead(file, head, {
		name: 'level',
		pattern: new RegExp(`^\\*\\*Level: (${ruleLevels.join('|')})\\.\\*\\*$`),
		example: '**Level: recommended.**',
	});

	const level = lead.bold[1] as LeveledRule;
	const sections = new Map<string, string>();
	const settingFences: SourceSnippet[] = [];

	// A page can name an option in its introduction alone.
	const codeParts: string[] = lead.description.match(/`[^`]+`/g) ?? [];

	let section: string | null = null;

	const readText = (body: string): RulePart[] => {
		const parts: RulePart[] = [];

		for (const piece of splitSections(body)) {
			if (piece.heading !== null) {
				section = piece.heading;
				sections.set(section, '');
				parts.push({ kind: 'p', html: `<strong>${renderInline(piece.heading)}</strong>` });
			}

			if (section !== null) {
				sections.set(section, `${sections.get(section)}${piece.text}\n`);
			}

			codeParts.push(...(piece.text.match(/`[^`]+`/g) ?? []));
			parts.push(...renderBlocks(parseBlocks(piece.text), pageLinkAttributes));
		}

		return parts;
	};

	const { parts, examples } = readRuleBody(file, head.slice(lead.cursor).join('\n'), rest, flavor.comment, {
		text: readText,

		fence: (chunk) => {
			codeParts.push(chunk.code);

			if (section === null) {
				return false;
			}

			// Only the Settings fences are read, so a fence under another heading would vanish without a word.
			if (section !== 'Settings') {
				throw new ExtractionError(file, `the code fence under "## ${section}" is read by nothing; only a "## Settings" section takes one`);
			}

			settingFences.push({ lang: chunk.lang, code: chunk.code });

			return true;
		},
	});

	return {
		file,
		id,
		title,
		level,
		summary: plainText(lead.description),
		tierText: `Level: ${level}`,
		descriptionHtml: renderInline(lead.description, pageLinkAttributes),
		examples,
		parts,
		pageUrl: repositoryFile(file),
		sections,
		settingFences,
		code: codeParts.join('\n'),
	};
}

/** Reads one table per family, in the order of the category and family headings. */
export function groupedRows(file: string, text: string, section: string, columns: string): Array<{ group: string; row: string[] }> {
	const sections = splitSections(normalize(text)).filter((piece) => piece.heading === section);

	if (sections.length !== 1) {
		throw new ExtractionError(file, `expected one "${section}" section`);
	}

	const lines = sections[0]!.text.split('\n');
	const rows: Array<{ group: string; row: string[] }> = [];
	const groups = new Set<string>();
	const categories = new Set<string>();

	let category = '';

	for (let index = 0; index < lines.length; index++) {
		const line = lines[index]!;
		const heading = /^### (.+)$/.exec(line)?.[1]?.trim();
		const family = /^#### (.+)$/.exec(line)?.[1]?.trim();

		if (heading) {
			if (categories.has(heading) || !lines[skipBlank(lines, index + 1)]?.startsWith('#### ')) {
				throw new ExtractionError(file, `repeated or empty category "${heading}"`);
			}

			category = heading;
			categories.add(category);

			continue;
		}

		if (!family || !category) {
			if (/^\s*[#|]/.test(line)) {
				throw new ExtractionError(file, `expected a category and family before the rule table at "${line}"`);
			}

			continue;
		}

		const group = `${category} - ${family}`;
		const start = skipBlank(lines, index + 1);
		const table = start < lines.length ? withFile(file, () => readTable(lines, start)) : null;

		if (groups.has(group) || !table?.rows.length || table.head.join(' | ') !== columns) {
			throw new ExtractionError(file, `expected one "${columns}" table under "${group}"`);
		}

		groups.add(group);

		for (const row of table.rows) {
			rows.push({ group, row });
		}

		index = start + table.rows.length + 1;
	}

	if (rows.length === 0) {
		throw new ExtractionError(file, `no rule was found under "${section}"`);
	}

	return rows;
}

/** Reads each linked rule, its level and what it does from the tables of a package readme. */
export function parseGuideReadme(file: string, text: string, rules: string): GuideReadmeRow[] {
	const rows: GuideReadmeRow[] = [];
	const rulePages = `${blobUrl}/${rules}/`;

	for (const { group, row } of groupedRows(file, text, 'Rules', 'Rule | Level | What it does | C# rule')) {
		// A package readme links absolutely, because npm and PyPI show it away from the repository.
		const cell = /^\[`([^`]+)`\]\(([^)]+)\.md\)/.exec(row[0] ?? '');
		const level = (row[1] ?? '').trim();

		if (!cell?.[2]?.startsWith(rulePages)) {
			throw new ExtractionError(file, `the rule row "${row[0]}" does not start with a link to ${rulePages}<page>.md`);
		}

		const id = cell[1]!;

		if (!ruleLevels.includes(level as LeveledRule)) {
			throw new ExtractionError(file, `the level "${level}" of ${id} is none of ${ruleLevels.join(', ')}`);
		}

		rows.push({ group, id, page: cell[2].slice(rulePages.length), level: level as LeveledRule, summary: plainText(row[2] ?? '') });
	}

	return rows;
}

/** Joins the rule pages to the readme rows, and fails on a page with no row, a row with no page, and a level the two give differently. */
export function joinRules(readmeFile: string, rows: GuideReadmeRow[], pages: GuideRule[], flavor: GuideFlavor): Rule<SourceSnippet>[] {
	const byId = new Map(pages.map((page) => [page.id, page]));
	const seen = new Set<string>();

	for (const page of pages) {
		if (!rows.some((row) => row.id === page.id)) {
			throw new ExtractionError(page.file, `${page.id} has a page but no row in the rule table of ${readmeFile}`);
		}
	}

	return rows.map((row) => {
		const page = byId.get(row.id);

		if (!page) {
			throw new ExtractionError(readmeFile, `${row.id} has a row in the rule table but no page under ${flavor.rules}`);
		}

		if (seen.has(row.id)) {
			throw new ExtractionError(readmeFile, `${row.id} appears twice in the rule tables`);
		}

		seen.add(row.id);

		if (row.page !== pageName(page.file)) {
			throw new ExtractionError(readmeFile, `the link for ${row.id} points to ${row.page} instead of ${pageName(page.file)}`);
		}

		if (page.level !== row.level) {
			throw new ExtractionError(readmeFile, `the table gives ${row.id} the level ${row.level}, but its page says ${page.level}`);
		}

		return {
			id: page.id,
			title: page.title,
			group: row.group,
			summary: row.summary,
			tier: 'error',
			onByDefault: flavor.shipsOn(row.level),
			level: row.level,
			tierText: page.tierText,
			descriptionHtml: page.descriptionHtml,
			examples: page.examples,
			parts: page.parts,
			options: [],
			pageUrl: page.pageUrl,
		};
	});
}

/**
 * The kind, choices and value of a default written as a code span: `true`, `false`, a whole number, a JSON list of strings,
 * or a string between double quotes, whose other choices only the code of the language knows, so `choices` is empty.
 */
export function parseDefault(file: string, cell: string): Pick<Option<SourceSnippet>, 'kind' | 'choices' | 'defaultValue' | 'defaultText'> {
	const literal = /^`(.+)`$/.exec(cell.trim())?.[1];
	const word = literal === undefined ? undefined : /^"([a-z]+)"$/.exec(literal)?.[1];

	if (word !== undefined) {
		return { kind: 'enum', choices: [], defaultValue: word, defaultText: `\`${literal}\`` };
	}

	if (literal !== undefined && /^\d+$/.test(literal)) {
		return { kind: 'number', choices: [], defaultValue: String(Number(literal)), defaultText: `\`${literal}\`` };
	}

	if (literal === 'true' || literal === 'false') {
		return { kind: 'enum', choices: ['true', 'false'], defaultValue: literal, defaultText: `\`${literal}\`` };
	}

	if (literal?.startsWith('[')) {
		const items = listOfStrings(file, literal);
		return { kind: 'list', choices: [], defaultValue: items.length === 0 ? null : items.join(', '), defaultText: `\`${literal}\`` };
	}

	throw new ExtractionError(file, `the default ${cell} is none of true, false, a whole number, a list of strings and a quoted word`);
}

/** Reads a list of strings written in either language: `["a", "b"]` or `['a', 'b']`. */
export function listOfStrings(file: string, literal: string): string[] {
	const items = [...literal.matchAll(/(["'])((?:(?!\1).)*)\1/g)].map((match) => match[2]!);
	const stripped = literal.replace(/(["'])(?:(?!\1).)*\1/g, '').replace(/[\s,[\]]/g, '');

	if (stripped !== '') {
		throw new ExtractionError(file, `${literal} is not a list of strings`);
	}

	return items;
}

/** The least and the greatest value of a whole number option. */
export interface NumberBounds {
	min: number;
	max: number;
}

/** A whole number a language declares in its code: its default and its bounds. */
export interface DeclaredNumber extends NumberBounds {
	value: number;
}

/** An option of a guide page, with the parts the language reads from its own sources. */
interface GuideOptionInput {
	key: string;
	file: string;
	defaultCell: string;
	effect: string;
	readBy: string;
	pageUrl: string;
	global: boolean;
	examples?: SourceSnippet[];

	/** The bounds of a whole number, which the code of the language owns; a number has none without them. */
	bounds?: NumberBounds;

	/** The values a quoted word takes, or the words each item of a list takes, which the code of the language owns; a quoted default has none without them. */
	choices?: readonly string[];
}

/** Builds the option the page shows from the pieces a language read. */
export function buildGuideOption(input: GuideOptionInput): Option<SourceSnippet> {
	const parsed = parseDefault(input.file, input.defaultCell);

	if (parsed.kind === 'number' && input.bounds === undefined) {
		throw new ExtractionError(input.file, `the number ${input.key} has no bounds in the code of the language`);
	}

	if (parsed.kind === 'enum' && parsed.choices.length === 0) {
		if (input.choices === undefined || !input.choices.includes(parsed.defaultValue ?? '')) {
			throw new ExtractionError(input.file, `the default of ${input.key} is not one of the values the code of the language gives it`);
		}

		parsed.choices = [...input.choices];
	}

	if (parsed.kind === 'list' && input.choices !== undefined) {
		parsed.choices = [...input.choices];
	}

	const render = (markdown: string): string => withFile(input.file, () => renderInline(markdown, pageLinkAttributes));

	const examples: OptionExample<SourceSnippet>[] = (input.examples ?? []).map((snippet) => ({
		segments: [{ label: '', value: '', isDefault: false, snippet }],
	}));

	return {
		key: input.key,
		descriptionHtml: render(input.effect),
		...parsed,
		readByHtml: render(input.readBy),
		min: input.bounds?.min ?? null,
		max: input.bounds?.max ?? null,
		examples,
		parts: examples.map((_example, index) => ({ kind: 'example', index })),
		rules: [],
		pageUrl: input.pageUrl,
		global: input.global,
	};
}

/** Fails when the default half of a pair is not the one half a level holds, because the default half is the one a level enables. */
export function checkDefaultHalf(file: string, pair: RulePair, isInLevel: (id: string) => boolean): void {
	const inLevel = [pair.first, pair.second].filter(isInLevel);

	if (inLevel.length !== 1 || inLevel[0] !== pair.defaultHalf) {
		throw new ExtractionError(
			file,
			`the default half of ${pair.first} and ${pair.second} is ${pair.defaultHalf}, but ${inLevel.join(' and ') || 'no half'} is in a level`,
		);
	}
}

/** Whether the text of a page names the key between code marks, which is how a page names an option. */
function namesKey(code: string, key: string): boolean {
	const escaped = key.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
	return new RegExp(`(?<![A-Za-z0-9_-])${escaped}(?![A-Za-z0-9_-])`).test(code);
}

/** Writes the rules each option names and the options each rule names, then assembles the catalog. */
export function assembleGuideCatalog(rules: Rule<SourceSnippet>[], options: Option<SourceSnippet>[], pages: GuideRule[]): SourceCatalog {
	const codeOf = new Map(pages.map((page) => [page.id, page.code]));

	for (const rule of rules) {
		rule.options = options
			.filter((option) => (option.global ? namesKey(codeOf.get(rule.id) ?? '', option.key) : option.rules.includes(rule.id)))
			.map(optionId);
	}

	for (const option of options) {
		if (option.global) {
			option.rules = rules.filter((rule) => rule.options.includes(optionId(option))).map((rule) => rule.id);
		}
	}

	return {
		rules,
		options,
		pairs: [],
		groups: [...new Set(rules.map((rule) => rule.group))],
		markupExtensions: [],
		markupProfiles: [],
	};
}
