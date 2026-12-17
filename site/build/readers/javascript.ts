import type { Option, Rule, RulePair, SourceCatalog, SourceSnippet } from '../../src/state/model.ts';
import { parseBlocks } from '../render/markdown.ts';

import {
	assembleGuideCatalog,
	buildGuideOption,
	checkDefaultHalf,
	joinRules,
	parseGuideReadme,
	parseGuideRule,
	tableOf,
	type GuideFlavor,
	type GuideRule,
	type NumberBounds,
} from './guides.ts';
import type { GuideLevel } from './levels.ts';
import { markOpposites, parseTightPairs } from './references.ts';
import { byKey, ExtractionError, jsSourcePaths, readFiles, readOne, withFile, type SourceFile } from './source.ts';
import { extractStylelint } from './stylelint.ts';

export interface JsSources {
	rules: SourceFile[];
	metadata: SourceFile;
	readme: SourceFile;
	ruleMap: SourceFile;

	/** The pages of the core rules of Stylelint that `stylelint-config-stanza` sets, and the config that sets them. */
	stylelintRules: SourceFile[];
	stylelintConfig: SourceFile;
}

const flavor: GuideFlavor = {
	rules: jsSourcePaths.rules,
	comment: '//',
	heading: /^# (?<id>[a-z]+(?:-[a-z]+)*)$/,
	shipsOn: () => false,
};

interface Presets {
	/** The first level whose preset holds the rule. */
	levelOf: Map<string, GuideLevel>;

	/** The rules that no level holds, which an entry of a project's own or the `prettier` config enables. */
	optIn: Set<string>;
}

interface RuleMetadata {
	schema: { type: string; properties: Record<string, { type: string; enum?: string[] }>; additionalProperties: boolean }[];
	defaults: Record<string, string | boolean>[];
	opposite?: string;
}

interface Setting {
	defaultValue: string | string[] | number;
	choices?: string[];
	min?: number;
	max?: number;
}

interface Metadata {
	presets: Record<GuideLevel | 'none', Record<string, unknown>>;
	optIn: string[];
	rules: Record<string, RuleMetadata>;
	settings: Record<string, Setting>;
}

/** The writer assumes each level keeps all entries of the previous one at error without options. */
function readPresets(file: string, { presets, optIn }: Metadata): Presets {
	const levelOf = new Map<string, GuideLevel>();

	if (!Array.isArray(optIn) || Object.keys(presets.none).length !== 0) {
		throw new ExtractionError(file, 'expected an opt-in list and an empty none preset');
	}

	for (const level of ['minimal', 'recommended', 'stanza'] as const) {
		const entries = presets[level];

		for (const rule of levelOf.keys()) {
			if (!Object.hasOwn(entries, `stanza/${rule}`)) {
				throw new ExtractionError(file, `${level} drops ${rule} from the previous preset`);
			}
		}

		for (const [key, value] of Object.entries(entries)) {
			if (!key.startsWith('stanza/') || value !== 'error') {
				throw new ExtractionError(file, `expected a stanza rule at 'error' in ${level}, found ${key} at ${JSON.stringify(value)}`);
			}

			const rule = key.slice('stanza/'.length);

			if (!levelOf.has(rule)) {
				levelOf.set(rule, level);
			}
		}
	}

	for (const rule of optIn) {
		if (levelOf.has(rule)) {
			throw new ExtractionError(file, `${rule} is an opt-in rule, but the ${levelOf.get(rule)} preset holds it`);
		}
	}

	return { levelOf, optIn: new Set(optIn) };
}

const proseOf = (section: string | undefined): string =>
	parseBlocks(section ?? '')
		.flatMap((block) => (block.kind === 'p' ? [block.text] : []))
		.join(' ');

/** The options of one rule page: the rows of its Options table, checked against the defaults its source declares. */
function readRuleOptions(page: GuideRule, { schema, defaults }: RuleMetadata, file: string): Option<SourceSnippet>[] {
	const shape = schema?.[0];

	if (
		!Array.isArray(schema) ||
		!Array.isArray(defaults) ||
		schema.length !== defaults.length ||
		schema.length > 1 ||
		(shape !== undefined && (shape.type !== 'object' || shape.additionalProperties !== false || !shape.properties))
	) {
		throw new ExtractionError(file, `expected at most one options object with defaults for ${page.id}`);
	}

	const properties = shape?.properties ?? {};
	const values = defaults[0] ?? {};

	for (const [name, property] of Object.entries(properties)) {
		const value = values[name];

		if (
			property.type === 'boolean'
				? typeof value !== 'boolean'
				: property.type !== 'string' ||
					typeof value !== 'string' ||
					!Array.isArray(property.enum) ||
					!property.enum.every((word) => typeof word === 'string') ||
					!property.enum.includes(value)
		) {
			throw new ExtractionError(file, `unsupported schema or default for ${page.id}.${name}`);
		}
	}

	for (const name of Object.keys(values)) {
		if (!Object.hasOwn(properties, name)) {
			throw new ExtractionError(file, `no schema for ${page.id}.${name}`);
		}
	}

	const options: Option<SourceSnippet>[] = [];
	const seen = new Set<string>();

	for (const [key, defaultCell, effect] of page.sections.has('Options') ? tableOf(page.file, page.sections.get('Options'), 'Options') : []) {
		const name = /^`([A-Za-z]+)`$/.exec(key ?? '')?.[1];

		if (name === undefined) {
			throw new ExtractionError(page.file, `the option "${key}" is not one name between backticks`);
		}

		if (seen.has(name)) {
			throw new ExtractionError(page.file, `duplicate option ${name}`);
		}

		const choices = properties[name]?.enum;

		if (choices !== undefined) {
			const listed = new Set([...(effect ?? '').matchAll(/`"([^"]+)"`/g)].map((match) => match[1]!));

			if (listed.size !== choices.length || !choices.every((word) => listed.has(word))) {
				throw new ExtractionError(page.file, `the choices of ${name} disagree with its schema in ${file}`);
			}
		}

		const option = buildGuideOption({
			key: name,
			file: page.file,
			defaultCell: defaultCell ?? '',
			effect: effect ?? '',
			readBy: `Option of [\`${page.id}\`](${page.pageUrl}).`,
			pageUrl: `${page.pageUrl}#options`,
			global: false,
			choices,
		});

		const declared = values[name];

		if (declared === undefined) {
			throw new ExtractionError(file, `the page of ${page.id} documents ${name}, but its source declares no such option`);
		}

		if (option.defaultValue !== String(declared) || option.kind !== 'enum') {
			throw new ExtractionError(page.file, `the page gives ${name} the default ${option.defaultText}, but the source declares ${declared}`);
		}

		option.rules = [page.id];
		option.scope = page.id;

		seen.add(name);
		options.push(option);
	}

	for (const key of Object.keys(values)) {
		if (!seen.has(key)) {
			throw new ExtractionError(page.file, `the source of ${page.id} declares the option ${key}, which the page does not document`);
		}
	}

	return options;
}

/** Orders options by key, and the options of one key, which different rules may take, by the rule. */
const byKeyThenScope = (a: Option<SourceSnippet>, b: Option<SourceSnippet>): number =>
	byKey(a, b) || byKey({ key: a.scope ?? '' }, { key: b.scope ?? '' });

function readSettingOptions(pages: GuideRule[], settings: Metadata['settings'], file: string): Option<SourceSnippet>[] {
	const options: Option<SourceSnippet>[] = [];

	for (const page of pages) {
		const fences = page.settingFences;

		const shown = new Map(
			fences.flatMap((fence) => [...fence.code.matchAll(/\b(\w+): (\[|\d+\b|'[^']+'|"[^"]+")/g)].map((match) => [match[1]!, match[2]!] as const)),
		);

		for (const [key, example] of shown) {
			const setting = settings[key];
			const value = setting?.defaultValue;
			const expected = example === '[' ? Array.isArray(value) : /^\d+$/.test(example) ? typeof value === 'number' : typeof value === 'string';

			if (!setting || !expected || value === undefined) {
				throw new ExtractionError(page.file, `the setting ${key} has no matching default in ${file}`);
			}

			if (typeof value === 'string') {
				if (!Array.isArray(setting.choices) || !setting.choices.every((word) => typeof word === 'string') || !setting.choices.includes(value)) {
					throw new ExtractionError(file, `the default of ${key} is outside its choices`);
				}

				if (!setting.choices.includes(example.slice(1, -1))) {
					throw new ExtractionError(page.file, `the example of ${key} names a value outside its choices`);
				}
			}

			const effect = proseOf(page.sections.get('Settings'));

			if (effect === '') {
				throw new ExtractionError(page.file, 'the Settings section has no sentence under its example');
			}

			let bounds: NumberBounds | undefined;

			if (typeof value === 'number') {
				const { min, max } = setting;

				if (min === undefined || max === undefined || ![min, value, max].every(Number.isInteger) || min > value || max < value) {
					throw new ExtractionError(file, `invalid default or bounds for ${key}`);
				}

				if (Number(example) !== value) {
					throw new ExtractionError(page.file, `the example of ${key} shows ${example}, but ${file} gives it the default ${value}`);
				}

				if (!effect.includes(`from ${min} to ${max}`)) {
					throw new ExtractionError(page.file, `the Settings section does not say that ${key} is a whole number from ${min} to ${max}`);
				}

				bounds = { min, max };
			}

			options.push(
				buildGuideOption({
					key,
					file: page.file,
					defaultCell: `\`${JSON.stringify(value)}\``,
					effect,
					readBy: 'Set in `settings.stanza`, which the rules share.',
					pageUrl: `${page.pageUrl}#settings`,
					global: true,
					examples: fences,
					bounds,
					choices: setting.choices,
				}),
			);
		}
	}

	for (const key of Object.keys(settings)) {
		if (!options.some((option) => option.key === key)) {
			throw new ExtractionError(file, `the setting ${key} has no example under ${jsSourcePaths.rules}`);
		}
	}

	return options;
}

/** Fails when the pair table of the rule map and the rule sources do not describe the same pairs, or a pair does not split the levels as the table says. */
function checkPairs(file: string, pairs: RulePair[], rules: Rule<SourceSnippet>[], code: Metadata['rules']): void {
	const levelOf = new Map(rules.map((rule) => [rule.id, rule.level]));

	for (const pair of pairs) {
		for (const id of [pair.first, pair.second]) {
			if (!levelOf.has(id)) {
				throw new ExtractionError(file, `the pair table lists ${id}, which has no page under ${jsSourcePaths.rules}`);
			}
		}

		checkDefaultHalf(file, pair, (id) => levelOf.get(id) !== 'opt-in');

		const opposite = code[pair.first]!.opposite;

		if (opposite !== pair.second) {
			throw new ExtractionError(file, `the pair table pairs ${pair.first} with ${pair.second}, but its source declares ${opposite ?? 'no opposite'}`);
		}
	}

	for (const [id, { opposite }] of Object.entries(code)) {
		if (opposite !== undefined && !pairs.some((pair) => pair.first === id)) {
			throw new ExtractionError(file, `${id} declares ${opposite} as its opposite, but the pair table has no row that separates with it`);
		}
	}
}

/** Reads the rule pages, the readme and the code of JS Stanza into the catalog the page shows. */
export function extractJavascript(sources: JsSources): SourceCatalog {
	const pages = sources.rules.map((source) => parseGuideRule(source.file, source.text, flavor));
	const rules = joinRules(sources.readme.file, parseGuideReadme(sources.readme.file, sources.readme.text, flavor.rules), pages, flavor);

	const { file, text } = sources.metadata;
	const metadata = withFile(file, () => JSON.parse(text) as Metadata);

	if (!metadata?.rules || !metadata.settings || !metadata.presets) {
		throw new ExtractionError(file, 'expected rules, settings and presets');
	}

	const presets = withFile(file, () => readPresets(file, metadata));
	const options: Option<SourceSnippet>[] = [];

	for (const rule of rules) {
		const level = presets.levelOf.get(rule.id) ?? (presets.optIn.has(rule.id) ? 'opt-in' : undefined);

		if (level !== rule.level) {
			throw new ExtractionError(file, `${rule.id} is ${level ?? 'in no preset'} there, but its page says ${rule.level}`);
		}

		const source = metadata.rules[rule.id];

		if (!source) {
			throw new ExtractionError(file, `${rule.id} has a page but no registered rule`);
		}

		const page = pages.find((candidate) => candidate.id === rule.id)!;

		options.push(...withFile(file, () => readRuleOptions(page, source, file)));
	}

	for (const id of Object.keys(metadata.rules)) {
		if (!presets.levelOf.has(id) && !presets.optIn.has(id)) {
			throw new ExtractionError(file, `${id} is registered but belongs to no preset or opt-in list`);
		}
	}

	for (const rule of [...presets.levelOf.keys(), ...presets.optIn]) {
		if (!rules.some((candidate) => candidate.id === rule)) {
			const holder = presets.optIn.has(rule) ? 'the opt-in list' : `the ${presets.levelOf.get(rule)} preset`;
			throw new ExtractionError(file, `${rule} is in ${holder} but has no page under ${jsSourcePaths.rules}`);
		}
	}

	options.push(...readSettingOptions(pages, metadata.settings, file));

	const pairs = parseTightPairs(sources.ruleMap.file, sources.ruleMap.text);

	checkPairs(sources.ruleMap.file, pairs, rules, metadata.rules);
	markOpposites(rules, pairs);

	// The rules of the Stylelint config follow the rule families of JS Stanza, and a name of both would select two rules.
	const css = extractStylelint(sources.stylelintRules, sources.stylelintConfig);
	const shared = css.find((rule) => rules.some((candidate) => candidate.id === rule.id));

	if (shared !== undefined) {
		throw new ExtractionError(sources.stylelintConfig.file, `${shared.id} is the name of a rule of JS Stanza too`);
	}

	return { ...assembleGuideCatalog([...rules, ...css], options.sort(byKeyThenScope), pages), pairs };
}

/** Reads the files of JS Stanza under a repository root. */
export function readJavascript(root: string): JsSources {
	return {
		rules: readFiles(root, jsSourcePaths.rules, /^[a-z-]+\.md$/, 'rule'),
		metadata: readOne(root, jsSourcePaths.metadata),
		readme: readOne(root, jsSourcePaths.readme),
		ruleMap: readOne(root, jsSourcePaths.ruleMap),
		stylelintRules: readFiles(root, jsSourcePaths.stylelintRules, /^[a-z-]+\.md$/, 'Stylelint rule'),
		stylelintConfig: readOne(root, jsSourcePaths.stylelintConfig),
	};
}
