import { defaultFormatter, defaultLevel, enabledAt } from '../../src/state/levels.ts';
import type { SourceCatalog } from '../../src/state/model.ts';

import { assembleGuideCatalog, groupedRows, joinRules, parseGuideRule, type GuideFlavor, type GuideRule } from './guides.ts';
import { ExtractionError, readFiles, readOne, type SourceFile } from './source.ts';
import { readConfigurationOptions } from './toml-config.ts';
import { parseMetadata } from './toml-metadata.ts';

type Table = 'rust' | 'lua';

const configuration = 'docs/rust/Configuration.md';
const lua = 'docs/lua/Configuration.md';

const paths = (table: Table) => ({
	rules: `docs/${table}/rules`,
	ruleMap: 'rust/docs/Rule-map.md',
	metadata: `rust/crates/stanza-${table}/metadata.json`,
	configuration,
	...(table === 'lua' ? { lua } : {}),
});

interface StanzaSources {
	table: Table;
	rules: SourceFile[];
	ruleMap: SourceFile;
	configuration: SourceFile;
	lua?: SourceFile;
	metadata: SourceFile;
}

/** The Lua name of each rule that Lua does not name as Rust does. */
const luaNames: Record<string, string | undefined> = {
	'keep-doc-comment-with-item': 'keep-doc-comment-with-declaration',
	'separate-multi-line-elements': 'separate-multi-line-table-fields',
};

export function readStanza(root: string, table: Table): StanzaSources {
	const files = paths(table);

	return {
		table,
		rules: readFiles(root, files.rules, /^[a-z]+(?:-[a-z]+)*\.md$/, 'rule'),
		ruleMap: readOne(root, files.ruleMap),
		configuration: readOne(root, files.configuration),
		...(files.lua ? { lua: readOne(root, files.lua) } : {}),
		metadata: readOne(root, files.metadata),
	};
}

function readRuleMap({ file, text }: SourceFile, table: Table, byName: Map<string, GuideRule>) {
	const rows = [];

	for (const { group, row } of groupedRows(file, text, 'Mirrored', 'Rule | Level | C# | Python | JS | Rust | Lua')) {
		const cell = row[table === 'rust' ? 5 : 6]!;
		const owner = row[5]!.startsWith('[') ? row[5]! : row[6]!;
		const primary = row[0]!.slice(1, -1);
		const prefix = `[${row[0]}](`;

		if (!owner.startsWith(prefix)) {
			throw new ExtractionError(file, `${row[0]} has no matching rule in the Rust or Lua column`);
		}

		if (cell === 'None') {
			continue;
		}

		const link = /^(Part of )?\[`([a-z-]+)`\]\(([^)]+)\)$/.exec(cell);
		const name = link?.[2];
		const page = name && byName.get(name);

		if (!page || !link || link[3] !== `../../${page.file}`) {
			throw new ExtractionError(file, `invalid ${table} rule link "${cell}"`);
		}

		// A rule that covers several rows takes its place and level from its own row.
		if (link[1]) {
			continue;
		}

		const expected = (table === 'lua' && luaNames[primary]) || primary;

		if (name !== expected) {
			throw new ExtractionError(file, `expected the ${table} rule ${expected} but found "${cell}"`);
		}

		const levels = /^(\S+) in Rust, (\S+) in Lua$/.exec(row[1]!);
		const level = levels ? levels[table === 'rust' ? 1 : 2] : row[1];

		if (level !== page.level) {
			throw new ExtractionError(file, `the map gives ${name} the level ${level}, but its page says ${page.level}`);
		}

		rows.push({ id: page.id, page: page.id, group, level: page.level, summary: page.summary });
	}

	return rows;
}

export function extractStanza(sources: StanzaSources): SourceCatalog {
	const { table } = sources;

	const metadata = parseMetadata(sources.metadata, table);

	const flavor: GuideFlavor = {
		rules: paths(table).rules,
		comment: table === 'lua' ? '--' : '//',
		heading: /^# (?<id>[a-z]+(?:-[a-z]+)*)$/,
		shipsOn: (level) => enabledAt({ level }, defaultLevel, defaultFormatter),
	};

	const pages = sources.rules.map(({ file, text }) => parseGuideRule(file, text, flavor));
	const byName = new Map(pages.map((page) => [page.id, page]));
	const seen = new Set<string>();

	for (const { name, level, opposite } of metadata.rules) {
		const page = byName.get(name);

		if (!page) {
			throw new ExtractionError(metadata.file, `${name} has no page under ${flavor.rules}`);
		}

		if (seen.has(name) || opposite !== null) {
			throw new ExtractionError(metadata.file, `${name} ${opposite !== null ? 'declares an unsupported opposite' : 'appears twice'}`);
		}

		seen.add(name);

		if (level !== page.level) {
			throw new ExtractionError(page.file, `the page says ${page.level} but ${metadata.file} gives ${level}`);
		}
	}

	for (const page of pages) {
		if (!seen.has(page.id)) {
			throw new ExtractionError(page.file, `${page.id} has a page but no row in ${metadata.file}`);
		}
	}

	const rows = readRuleMap(sources.ruleMap, table, byName);
	const rules = joinRules(sources.ruleMap.file, rows, pages, flavor);
	const options = readConfigurationOptions({ ...sources, metadata }, pages);

	return assembleGuideCatalog(rules, options, pages);
}

export const stanzaReader = (table: Table) => ({
	read: (root: string) => extractStanza(readStanza(root, table)),
	paths: Object.values(paths(table)),
});
