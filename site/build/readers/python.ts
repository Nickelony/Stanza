import type { RulePair, SourceCatalog } from '../../src/state/model.ts';

import { assembleGuideCatalog, checkDefaultHalf, joinRules, parseGuideReadme, parseGuideRule, type GuideFlavor } from './guides.ts';
import { markOpposites, parsePairs } from './references.ts';
import { ExtractionError, pythonSourcePaths, readFiles, readOne, type SourceFile } from './source.ts';
import { readConfigurationOptions } from './toml-config.ts';
import { parseMetadata, type Registered } from './toml-metadata.ts';

export interface PythonSources {
	rules: SourceFile[];
	readme: SourceFile;
	configuration: SourceFile;
	metadata: SourceFile;
	ruleMap: SourceFile;
}

const flavor: GuideFlavor = {
	rules: pythonSourcePaths.rules,
	comment: '#',
	heading: /^# (?<id>ZA3\d{3}) - (?<title>[a-z]+(?:-[a-z]+)*)$/,

	// The tool applies the Recommended level when a project sets none, and an opt-in rule is in no level.
	shipsOn: (level) => level !== 'stanza' && level !== 'opt-in',
};

/** Fails when the pair table of the rule map and the `opposite` that `metadata.json` names for each rule do not describe the same pairs. */
function checkPairs(file: string, pairs: RulePair[], registered: Registered[]): void {
	const byCode = new Map(registered.map((entry) => [entry.code, entry]));
	const inTable = new Set(pairs.flatMap((pair) => [pair.first, pair.second]));

	for (const pair of pairs) {
		const halves = [pair.first, pair.second].map((code) => byCode.get(code));

		for (const [at, half] of halves.entries()) {
			const code = at === 0 ? pair.first : pair.second;
			const other = at === 0 ? pair.second : pair.first;

			if (half === undefined) {
				throw new ExtractionError(file, `the pair table lists ${code}, which ${pythonSourcePaths.metadata} does not list`);
			}

			if (half.opposite !== other) {
				throw new ExtractionError(
					file,
					`the pair table pairs ${code} with ${other}, but ${pythonSourcePaths.metadata} names ${half.opposite ?? 'no opposite'}`,
				);
			}
		}

		const [first, second] = halves as [Registered, Registered];
		checkDefaultHalf(file, pair, (code) => byCode.get(code)!.level !== 'opt-in');

		const tight = [first, second].filter((half) => half.keeps).map((half) => half.code);

		if (tight.length !== 1 || tight[0] !== pair.ownerWhenBothEnabled) {
			throw new ExtractionError(
				file,
				`${pair.first} and ${pair.second} are owned by ${pair.ownerWhenBothEnabled} when both are enabled, but ${tight.join(' and ') || 'no half'} removes the blank line`,
			);
		}
	}

	for (const entry of registered) {
		if (entry.opposite !== null && !inTable.has(entry.code)) {
			throw new ExtractionError(
				file,
				`${entry.code} names the opposite ${entry.opposite} in ${pythonSourcePaths.metadata}, but the pair table has no row for it`,
			);
		}
	}
}

/** Reads the rule pages, the readme and the code of Python Stanza into the catalog the page shows. */
export function extractPython(sources: PythonSources): SourceCatalog {
	const metadata = parseMetadata(sources.metadata, 'python');
	const pages = sources.rules.map((source) => parseGuideRule(source.file, source.text, flavor));
	const rules = joinRules(sources.readme.file, parseGuideReadme(sources.readme.file, sources.readme.text, flavor.rules), pages, flavor);

	const { rules: registered } = metadata;
	const pageOf = new Map(pages.map((page) => [page.id, page]));

	for (const rule of rules) {
		const entry = registered.find((candidate) => candidate.code === rule.id);

		if (!entry) {
			throw new ExtractionError(sources.readme.file, `${rule.id} has a page but ${pythonSourcePaths.metadata} does not list it`);
		}

		if (entry.level !== rule.level) {
			throw new ExtractionError(
				sources.readme.file,
				`${rule.id} is ${entry.level} in ${pythonSourcePaths.metadata}, but its page says ${rule.level}`,
			);
		}

		if (entry.name !== rule.title) {
			throw new ExtractionError(
				pageOf.get(rule.id)!.file,
				`${rule.id} is named ${entry.name} in ${pythonSourcePaths.metadata}, but its page says ${rule.title}`,
			);
		}
	}

	for (const entry of registered) {
		if (!rules.some((rule) => rule.id === entry.code)) {
			throw new ExtractionError(sources.readme.file, `${entry.code} is listed in ${pythonSourcePaths.metadata} but has no row in the rule table`);
		}
	}

	const pairs = parsePairs(sources.ruleMap.file, sources.ruleMap.text);

	checkPairs(sources.ruleMap.file, pairs, registered);

	// The check above holds each rule's opposite equal to its half of the table.
	markOpposites(rules, pairs);

	const byCode = new Map(rules.map((rule) => [rule.id, rule]));

	for (const entry of registered) {
		if (entry.formatterUndoes) {
			const rule = byCode.get(entry.code)!;
			rule.formatterLevel = 'opt-in';

			if (entry.opposite !== null) {
				byCode.get(entry.opposite)!.formatterLevel = rule.level;
			}
		}
	}

	const options = readConfigurationOptions({ configuration: sources.configuration, metadata }, pages);

	for (const option of options) {
		if (option.key === 'report-only') {
			option.choices = rules.flatMap((rule) => [rule.id.toLowerCase(), rule.title]);
		}
	}

	return { ...assembleGuideCatalog(rules, options, pages), pairs };
}

/** Reads the files of Python Stanza under a repository root. */
export function readPython(root: string): PythonSources {
	return {
		rules: readFiles(root, pythonSourcePaths.rules, /^ZA3\d{3}-[a-z-]+\.md$/, 'rule'),
		readme: readOne(root, pythonSourcePaths.readme),
		configuration: readOne(root, pythonSourcePaths.configuration),
		metadata: readOne(root, pythonSourcePaths.metadata),
		ruleMap: readOne(root, pythonSourcePaths.ruleMap),
	};
}
