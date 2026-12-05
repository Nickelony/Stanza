import type { Option, SourceSnippet } from '../../src/state/model.ts';

import { buildGuideOption, parseDefault, tableOf, type GuideRule } from './guides.ts';
import type { DeclaredWords, PythonMetadata } from './python-metadata.ts';
import { byKey, ExtractionError, normalize, repositoryFile, resolveLinks, type SourceFile } from './source.ts';

/** The page that says what each key of `[tool.stanza]` does, and what Python Stanza reports about the keys it accepts and defaults. */
export interface ConfigurationSources {
	configuration: SourceFile;
	metadata: PythonMetadata;
}

/** The keys that the pickers and the rule dropdowns set, so they are not options of the page. */
const pickerKeys = new Set(['level', 'enable', 'disable']);

/** The lowercase words between backticks after the last colon of an effect, which is where the Keys table lists what a key accepts. */
const wordsNamedBy = (effect: string): string[] => [...effect.slice(effect.lastIndexOf(':') + 1).matchAll(/`([a-z]+)`/g)].map((match) => match[1]!);

/** Fails when the Keys table says a whole number takes other bounds than the code checks. */
function checkBounds(file: string, option: Option<SourceSnippet>, effect: string): void {
	const stated = /\bfrom (\d+) to (\d+)\b/.exec(effect);

	if (stated !== null && (Number(stated[1]) !== option.min || Number(stated[2]) !== option.max)) {
		throw new ExtractionError(
			file,
			`the effect of ${option.key} says from ${stated[1]} to ${stated[2]}, but the code checks it from ${option.min} to ${option.max}`,
		);
	}
}

/** Fails when the Keys table gives a key another default or another set of words than the code declares. */
function checkWords(file: string, option: Option<SourceSnippet>, effect: string, declared: DeclaredWords): void {
	if (option.kind === 'enum' && option.defaultValue !== declared.defaultValue) {
		throw new ExtractionError(declared.file, `the default of ${option.key} differs from the one ${file} gives`);
	}

	const unknown = (option.kind === 'list' ? (option.defaultValue?.split(', ') ?? []) : []).find((item) => !declared.values.includes(item));

	if (unknown !== undefined) {
		throw new ExtractionError(file, `the default of ${option.key} names ${unknown}, which ${declared.file} does not accept`);
	}

	const named = wordsNamedBy(effect);

	if (named.toSorted().join() !== declared.values.toSorted().join()) {
		throw new ExtractionError(
			file,
			`the effect of ${option.key} names ${named.join(', ')}, but ${declared.file} accepts ${declared.values.join(', ')}`,
		);
	}
}

const backticked = (cell: string | undefined): string | undefined => /^`([^`]+)`$/.exec(cell ?? '')?.[1];

/** The rows of the Options table of each rule page, by key; the page that lists a key gives its default when the configuration page defers. */
function pageDefaults(pages: GuideRule[]): Map<string, string> {
	const defaults = new Map<string, string>();

	for (const page of pages) {
		if (!page.sections.has('Options')) {
			continue;
		}

		for (const [key, defaultCell] of tableOf(page.file, page.sections.get('Options'), 'Options')) {
			const name = backticked(key);

			if (name === undefined) {
				throw new ExtractionError(page.file, `the option "${key}" is not one key between backticks`);
			}

			defaults.set(name, defaultCell ?? '');
		}
	}

	return defaults;
}

/** The options of the page: the rows of the Keys table of the configuration page that the pickers do not set. */
export function readConfigurationOptions(sources: ConfigurationSources, pages: GuideRule[]): Option<SourceSnippet>[] {
	const { file, text } = sources.configuration;
	const keys = /^## Keys\n([\s\S]*?)(?=^## )/m.exec(resolveLinks(file, normalize(text)))?.[1];
	const fromPages = pageDefaults(pages);
	const { numbers, words, lists } = sources.metadata;
	const options: Option<SourceSnippet>[] = [];
	const listed = new Set<string>();

	for (const [keyCell, defaultCell, effect] of tableOf(file, keys, 'Keys')) {
		const key = backticked(keyCell);

		if (key === undefined) {
			throw new ExtractionError(file, `the key "${keyCell}" is not one name between backticks`);
		}

		listed.add(key);

		if (pickerKeys.has(key)) {
			continue;
		}

		// A default too long for the table is given on the page of the rule that reads the key.
		const cell = (defaultCell ?? '').startsWith('see ') ? fromPages.get(key) : defaultCell;

		if (cell === undefined) {
			throw new ExtractionError(file, `the default of ${key} defers to a rule page, but none lists the key`);
		}

		const declared = words.get(key);

		const option = buildGuideOption({
			key,
			file,
			defaultCell: cell,
			effect: effect ?? '',
			readBy: 'Set in `[tool.stanza]` of a `pyproject.toml`.',
			pageUrl: `${repositoryFile(file)}#keys`,
			global: true,
			...(numbers.has(key) ? { bounds: numbers.get(key)! } : {}),
			...(declared === undefined ? {} : { choices: declared.values }),
		});

		if (declared !== undefined) {
			checkWords(file, option, effect ?? '', declared);
		}

		if (option.kind === 'number') {
			checkBounds(file, option, effect ?? '');
		}

		const inCode = numbers.get(key)?.value.toString() ?? lists.get(key)?.join(', ');

		if (inCode !== undefined && (option.defaultValue ?? '') !== inCode) {
			throw new ExtractionError(sources.metadata.file, `the default of ${key} differs from the one the configuration page gives`);
		}

		options.push(option);
	}

	checkKeySets(file, sources.metadata.file, listed, sources.metadata.keys);
	checkPageDefaults(file, options, fromPages);

	return options.sort(byKey);
}

/** Fails when the Keys table and the keys that `metadata.json` lists name other keys. */
function checkKeySets(file: string, metadataFile: string, listed: Set<string>, known: Set<string>): void {
	for (const key of known) {
		if (!listed.has(key)) {
			throw new ExtractionError(file, `${metadataFile} accepts the key ${key}, which the Keys table does not list`);
		}
	}

	for (const key of listed) {
		if (!known.has(key)) {
			throw new ExtractionError(file, `the Keys table lists ${key}, which ${metadataFile} does not accept`);
		}
	}
}

/** Fails when a rule page documents a key the Keys table lacks, or gives a key another default than the table. */
function checkPageDefaults(file: string, options: Option<SourceSnippet>[], fromPages: Map<string, string>): void {
	for (const [key, cell] of fromPages) {
		const documented = options.find((option) => option.key === key);

		if (!documented) {
			throw new ExtractionError(file, `a rule page documents the key ${key}, which the Keys table does not list`);
		}

		if (documented.defaultValue !== (parseDefault(file, cell).defaultValue ?? null)) {
			throw new ExtractionError(file, `a rule page gives ${key} another default than the Keys table`);
		}
	}
}
