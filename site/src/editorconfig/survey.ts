import { checkOption, csharpListValue, effectiveState, emptyConfig, isReporting, withRule, type Config } from '../state/config.ts';
import { levelLabels } from '../state/labels.ts';
import { enabledAt, levels, type Level } from '../state/levels.ts';
import { optionId, type Catalog, type Option, type Rule } from '../state/model.ts';
import { defaultThreshold } from '../state/store.ts';
import { counted } from '../util/counted.ts';

/**
 * The formats of `stanza-survey.json` this page reads.
 * Format 2 adds the counts of each setting that picks a variant; a file of format 1 holds none, so it proposes no value of one.
 */
export const surveyFormats: readonly number[] = [1, 2];

const readsFormats = `formats ${surveyFormats.slice(0, -1).join(', ')} and ${surveyFormats.at(-1)}`;

/** The products a survey file can be for; the page of a language reads the one it names. */
export type SurveyProduct = 'csharp' | 'js' | 'python';

const productNames: Record<SurveyProduct, string> = { csharp: 'C#', js: 'JS/TS', python: 'Python' };

/** The longest file the page reads, in characters; a survey is a few counts and at most five names. */
export const maxSurveyLength = 1 << 20;

/** The chart draws a bar and an axis entry for each bucket, even an empty one. */
export const maxSurveyBuckets = 256;

/** The lowest and the highest share of its places a half must follow to be taken. Below 80 a pair is close to a coin toss. */
export const minThreshold = 80;
export const maxThreshold = 100;

/** What the survey counted for one rule: its findings, and the places that already follow it when the survey counted those. */
export interface RuleCounts {
	findings: number;
	followed?: number;
}

export interface LineLengths {
	bucket: number;
	counts: number[];
	over: number;
}

export interface Receiver {
	name: string;
	calls: number;
}

/** What the survey counted for one value of a setting that picks a variant. */
export interface VariantValue {
	/** The places that do not follow the value. */
	findings: number;

	/** The counts of each rule the setting changes, as the build of this value found them, which a file of an older survey may leave out. */
	rules: Record<string, RuleCounts>;
}

/** What the survey counted for one setting that picks a variant. */
export interface VariantCounts {
	/** The places where the values of the setting disagree. */
	places: number;

	/** The counts of each value, in the order of the file, which puts the default first. */
	values: Record<string, VariantValue>;
}

export interface Survey {
	/** The format of the file, which is one of `surveyFormats`. */
	format: number;
	files: number;
	lines: number;
	rules: Record<string, RuleCounts>;

	/** The settings that pick a variant, by key: none in a file of format 1. */
	variants: Record<string, VariantCounts>;
	lineLengths: LineLengths;
	receivers: Receiver[];
}

export type SurveyRead = { survey: Survey; refused: null } | { survey: null; refused: string };

const refuse = (refused: string): SurveyRead => ({ survey: null, refused });
const isRecord = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null && !Array.isArray(value);

/** A count is a whole number that is not negative. */
const isCount = (value: unknown): value is number => typeof value === 'number' && Number.isSafeInteger(value) && value >= 0;

/** The message for a file that is not a survey of the page, or `null` when its format and product are the page's. */
export function sizeRefusalOf(size: number): string | null {
	return size > maxSurveyLength ? `The file is larger than ${maxSurveyLength / 1024} KB, which is more than a survey holds.` : null;
}

/**
 * Reads the text of a `stanza-survey.json` of a format in `surveyFormats`.
 * A file of another format, or of another product than the page's, is refused with one line that says why;
 * so is a file whose counts are not whole numbers.
 */
export function readSurvey(text: string, product: SurveyProduct): SurveyRead {
	let json: unknown;

	try {
		json = JSON.parse(text);
	} catch {
		return refuse('This file is not JSON, so it is not a stanza-survey.json.');
	}

	if (!isRecord(json)) {
		return refuse('This file holds no JSON object, so it is not a stanza-survey.json.');
	}

	const format = json.format;

	if (typeof format !== 'number' || !surveyFormats.includes(format)) {
		return refuse(
			typeof format === 'number' && Number.isInteger(format)
				? `This file is survey format ${format}. This page reads ${readsFormats}.`
				: `This file names no survey format. This page reads ${readsFormats}.`,
		);
	}

	if (json.product !== product) {
		const named = typeof json.product === 'string' ? (productNames[json.product as SurveyProduct] ?? json.product) : null;
		const reads = productNames[product];

		return refuse(
			named === null
				? `This file names no product. This page reads surveys of ${reads} code.`
				: `This file is a survey of ${named} code. This page reads surveys of ${reads} code.`,
		);
	}

	return readCounts(json, format);
}

/** Reads the counts of one rule, or `null` when they are not whole numbers. */
function readRuleCounts(entry: unknown): RuleCounts | null {
	if (!isRecord(entry) || !isCount(entry.findings) || (entry.followed !== undefined && !isCount(entry.followed))) {
		return null;
	}

	return entry.followed === undefined ? { findings: entry.findings } : { findings: entry.findings, followed: entry.followed as number };
}

/** Reads the counts of one value of a setting, or `null` when they are not whole numbers, or its findings are above the places of the setting. */
function readVariantValue(entry: unknown, places: number): VariantValue | null {
	if (!isRecord(entry) || !isCount(entry.findings) || entry.findings > places || (entry.rules !== undefined && !isRecord(entry.rules))) {
		return null;
	}

	const rules: Record<string, RuleCounts> = {};

	for (const [id, counts] of Object.entries((entry.rules ?? {}) as Record<string, unknown>)) {
		const read = readRuleCounts(counts);

		if (read === null) {
			return null;
		}

		rules[id] = read;
	}

	return { findings: entry.findings, rules };
}

/** Reads the counts of the settings that pick a variant, or the message for the first that is not whole numbers, none of them above its places. */
function readVariants(variants: unknown): Record<string, VariantCounts> | string {
	if (variants === undefined) {
		return {};
	}

	if (!isRecord(variants)) {
		return 'The settings counted in this file are not a list of keys.';
	}

	const known: Record<string, VariantCounts> = {};

	for (const [key, entry] of Object.entries(variants)) {
		const places = isRecord(entry) && isCount(entry.places) ? entry.places : null;
		const entries = places !== null && isRecord(entry) && isRecord(entry.values) ? Object.entries(entry.values) : [];
		const read = entries.map(([value, counted]) => [value, places === null ? null : readVariantValue(counted, places)] as const);

		if (places === null || read.length === 0 || read.some(([, counted]) => counted === null)) {
			return `The counts of ${key} in this file are not whole numbers, or one is more than its places.`;
		}

		known[key] = { places, values: Object.fromEntries(read as Array<readonly [string, VariantValue]>) };
	}

	return known;
}

/** Reads what the file counted, after its format and product are known to be the page's. */
function readCounts(json: Record<string, unknown>, format: number): SurveyRead {
	const { files, lines, rules, lineLengths, receivers } = json;

	if (!isCount(files) || !isCount(lines)) {
		return refuse('The counts of files and lines in this file are not whole numbers.');
	}

	if (!isRecord(rules)) {
		return refuse('This file has no rules to read.');
	}

	const known: Record<string, RuleCounts> = {};

	for (const [id, entry] of Object.entries(rules)) {
		const read = readRuleCounts(entry);

		if (read === null) {
			return refuse(`The counts of ${id} in this file are not whole numbers.`);
		}

		known[id] = read;
	}

	if (
		!isRecord(lineLengths) ||
		!isCount(lineLengths.bucket) ||
		lineLengths.bucket === 0 ||
		!isCount(lineLengths.over) ||
		!Array.isArray(lineLengths.counts) ||
		!lineLengths.counts.every(isCount)
	) {
		return refuse('The line lengths in this file are not whole numbers in buckets.');
	}

	if (lineLengths.counts.length > maxSurveyBuckets) {
		return refuse(`The chart can show at most ${maxSurveyBuckets} line length buckets.`);
	}

	// Format 1 holds no variants, so a key of that name in such a file is not read.
	const variants = format === 1 ? {} : readVariants(json.variants);

	if (typeof variants === 'string') {
		return refuse(variants);
	}

	const named = Array.isArray(receivers) ? receivers : [];

	const kept = named
		.filter((entry): entry is Record<string, unknown> => isRecord(entry) && typeof entry.name === 'string' && isCount(entry.calls))
		.slice(0, 5)
		.map((entry) => ({ name: entry.name as string, calls: entry.calls as number }));

	return {
		refused: null,

		survey: {
			format,
			files,
			lines,
			rules: known,
			variants,
			lineLengths: { bucket: lineLengths.bucket, counts: lineLengths.counts as number[], over: lineLengths.over },
			receivers: kept,
		},
	};
}

/** What the survey found of a pair: how many places follow each half, and what the threshold makes of it. */
export interface PairRow {
	first: HalfRow;
	second: HalfRow;

	/** The places the pair judges: the findings of both halves added. */
	places: number;

	/** The half the threshold takes, or `mixed` when neither reaches it, or `none` when the pair has no places and the level decides. */
	result: 'first' | 'second' | 'mixed' | 'none';

	/** Whether the proposal sets a half of the pair, because the proposed level differs from what the pair wants. */
	override: boolean;
}

export interface HalfRow {
	id: string;
	title: string;

	/** The share of the pair's places that follow this half, from 0 to 100: the findings of the other half over the places. */
	share: number;
}

export interface SingleRow {
	id: string;
	title: string;

	/** The share of its places that already follow the rule, from 0 to 100. */
	share: number;
	places: number;

	/** On or off at the threshold, or `none` when the rule has no places and the level decides. */
	result: 'on' | 'off' | 'none';
	override: boolean;
}

/** A rule the proposal sets against the proposed level. */
export interface Override {
	id: string;
	on: boolean;
}

export interface LevelCount {
	level: Level;
	overrides: number;
}

export interface LineLimit {
	/** The longest length that 99% of the lines stay within, as far as the buckets tell. */
	p99: number;

	/** The limit the proposal writes: the 99th percentile rounded up to the next 10. */
	limit: number;
}

export interface ReceiverRoots {
	/** The top three receivers, most calls first. */
	top: Receiver[];

	/** The value of the key, or `null` when no receiver is valid. */
	value: string | null;

	/** The rules that read the key, from the catalog. */
	readers: string[];

	/** Whether the proposal writes it: only while one of the readers is on. */
	written: boolean;
}

/** What the survey found of a setting that picks a variant: how many of its places follow each value, and what the threshold makes of it. */
export interface VariantRow {
	key: string;

	/** The places where the values of the setting disagree. */
	places: number;

	/** The values the page accepts for the key, the default first and then in the order of the file. */
	values: VariantValueRow[];
	defaultValue: string;

	/** The value the threshold takes, or `mixed` when none reaches it, or `none` when the values never disagree and the default stays. */
	result: 'value' | 'mixed' | 'none';

	/** The value the proposal takes when `result` is `value`: the one with the fewest findings, the default when values tie. The rules the key changes are then judged by their counts under it. */
	value: string | null;

	/** The rules that read the key, from the catalog. */
	readers: string[];

	/** Whether the proposal writes the key: only a value other than the default, and only while one of the readers is on. */
	written: boolean;
}

export interface VariantValueRow {
	value: string;

	/** The share of the places that follow this value, from 0 to 100. */
	share: number;
}

export interface Proposal {
	threshold: number;
	pairs: PairRow[];
	singles: SingleRow[];
	variants: VariantRow[];
	levels: LevelCount[];
	level: Level;
	overrides: Override[];

	/** `Recommended plus 9 overrides`. */
	summary: string;

	/** The rules of the catalog that no row lists, which keep what the level sets. */
	uncounted: number;
	lineLimit: LineLimit | null;
	roots: ReceiverRoots | null;

	/** The form the proposal fills: the level, its overrides at suggestion, and the options it writes. */
	config: Config;
}

const stanzaFormatter = 'stanza-format';

/** The 99th percentile of the line lengths, from the buckets, or `null` when the file counts no line or the percentile falls in the `over` bucket. */
export function lineLimitOf(lengths: LineLengths): LineLimit | null {
	const total = lengths.counts.reduce((sum, count) => sum + count, 0) + lengths.over;

	if (total === 0) {
		return null;
	}

	let seen = 0;

	for (const [index, count] of lengths.counts.entries()) {
		seen += count;

		if (seen * 100 >= total * 99) {
			const p99 = index * lengths.bucket + lengths.bucket - 1;
			return { p99, limit: Math.ceil(p99 / 10) * 10 };
		}
	}

	return null;
}

const byId = (a: { id: string }, b: { id: string }): number => (a.id < b.id ? -1 : a.id > b.id ? 1 : 0);

/** The share of the whole that the part is, from 0 to 100. */
const percent = (part: number, whole: number): number => (whole === 0 ? 0 : (part / whole) * 100);

/** The option of the catalog with this key, which is the one of no rule's own scope. */
function optionOf<S>(catalog: Catalog<S>, key: string): Option<S> | undefined {
	return catalog.options.find((option) => option.key === key && option.scope === undefined);
}

/**
 * Computes the proposal of a survey for a threshold: the share of each half and each rule, the level that needs the fewest overrides,
 * and the overrides, with the options the counts give.
 * A rule is never taken for having few findings, and a rule or pair with no places, or one the survey does not list, is left to the level.
 */
export function propose<S>(catalog: Catalog<S>, survey: Survey, threshold: number): Proposal {
	const ruleOf = new Map<string, Rule<S>>(catalog.rules.map((rule) => [rule.id, rule]));
	const wants: Array<Override & { rule: Rule<S> }> = [];
	const inPair = new Set(catalog.pairs.flatMap((pair) => [pair.first, pair.second]));
	const pairs: PairRow[] = [];
	const singles: SingleRow[] = [];

	// The rules that a setting changes are judged by what the code follows under the value the proposal takes for it, and not under the default.
	const picked = pickVariants(catalog, survey, threshold);
	const under = countsUnder(survey, picked);

	for (const pair of catalog.pairs) {
		const first = ruleOf.get(pair.first);
		const second = ruleOf.get(pair.second);
		const a = under[pair.first];
		const b = under[pair.second];

		if (first === undefined || second === undefined || a === undefined || b === undefined) {
			continue;
		}

		// The findings of one half are the places that follow the other half, so the places of the pair are the two added.
		const places = a.findings + b.findings;

		const result: PairRow['result'] =
			places === 0 ? 'none' : b.findings * 100 >= threshold * places ? 'first' : a.findings * 100 >= threshold * places ? 'second' : 'mixed';

		pairs.push({
			first: { id: first.id, title: first.title, share: percent(b.findings, places) },
			second: { id: second.id, title: second.title, share: percent(a.findings, places) },
			places,
			result,
			override: false,
		});

		if (result !== 'none') {
			wants.push({ id: first.id, on: result === 'first', rule: first }, { id: second.id, on: result === 'second', rule: second });
		}
	}

	for (const rule of catalog.rules) {
		const counts = under[rule.id];

		if (counts?.followed === undefined || inPair.has(rule.id)) {
			continue;
		}

		const places = counts.findings + counts.followed;
		const on = counts.followed * 100 >= threshold * places;

		singles.push({
			id: rule.id,
			title: rule.title,
			share: percent(counts.followed, places),
			places,
			result: places === 0 ? 'none' : on ? 'on' : 'off',
			override: false,
		});

		if (places > 0) {
			wants.push({ id: rule.id, on, rule });
		}
	}

	const differsAt = (want: Override & { rule: Rule<S> }, level: Level): boolean => want.on !== enabledAt(want.rule, level, stanzaFormatter);
	const counts: LevelCount[] = levels.map((level) => ({ level, overrides: wants.filter((want) => differsAt(want, level)).length }));

	// A tie goes to the lower level, so only a strictly smaller count replaces the best so far.
	const best = counts.reduce((chosen, candidate) => (candidate.overrides < chosen.overrides ? candidate : chosen));
	const level = best.level;

	const overrides = wants
		.filter((want) => differsAt(want, level))
		.map(({ id, on }) => ({ id, on }))
		.sort(byId);

	const overridden = new Set(overrides.map((override) => override.id));

	for (const row of pairs) {
		row.override = overridden.has(row.first.id) || overridden.has(row.second.id);
	}

	for (const row of singles) {
		row.override = overridden.has(row.id);
	}

	let config: Config = { ...emptyConfig(), level, markupSection: false };

	for (const override of overrides) {
		config = withRule(config, override.id, override.on ? config.severity : 'none');
	}

	const lineLimit = lineLimitOf(survey.lineLengths);
	const lengthOption = optionOf(catalog, 'stanza_max_line_length');
	const checkedLimit = lineLimit !== null && lengthOption !== undefined ? checkOption(lengthOption, String(lineLimit.limit)) : null;

	if (lengthOption !== undefined && checkedLimit?.ok && checkedLimit.value !== null) {
		config = { ...config, options: { ...config.options, [optionId(lengthOption)]: checkedLimit.value } };
	}

	const roots = receiverRoots(catalog, survey, config);

	if (roots?.written && roots.value !== null) {
		const rootsOption = optionOf(catalog, 'stanza_receiver_roots')!;
		config = { ...config, options: { ...config.options, [optionId(rootsOption)]: roots.value } };
	}

	// A value is written only when it differs from the default and a rule that reads the key is on in the proposal.
	const variants = picked.map((row): VariantRow => {
		const reading = catalog.rules.filter((rule) => row.readers.includes(rule.id) && isReporting(effectiveState(rule, config)));
		return { ...row, written: row.value !== null && row.value !== row.defaultValue && reading.length > 0 };
	});

	for (const row of variants) {
		if (row.written) {
			config = { ...config, options: { ...config.options, [optionId(optionOf(catalog, row.key)!)]: row.value! } };
		}
	}

	const listed = pairs.length * 2 + singles.length;

	return {
		threshold,
		pairs,
		singles,
		variants,
		levels: counts,
		level,
		overrides,
		summary: overrides.length === 0 ? `${levelLabels[level]}, no overrides` : `${levelLabels[level]} plus ${counted(overrides.length, 'override')}`,
		uncounted: catalog.rules.length - listed,
		lineLimit: checkedLimit?.ok ? lineLimit : null,
		roots,
		config,
	};
}

/**
 * The value of each setting that picks a variant that the survey counted and the catalog knows, as the code follows it.
 * A value is followed when at least the threshold's share of the places of the key do; the one with the fewest findings is taken,
 * and a tie goes to the default and then to the earlier value, so a key the code follows no value of stays at its default.
 * A key the catalog lacks, or that holds fewer than two of the values the survey names, is left out, and so is a default the survey does not name.
 */
function pickVariants<S>(catalog: Catalog<S>, survey: Survey, threshold: number): VariantRow[] {
	const rows: VariantRow[] = [];

	for (const [key, counts] of Object.entries(survey.variants)) {
		const option = optionOf(catalog, key);
		const defaultValue = option?.defaultValue;

		if (
			option === undefined ||
			option.kind !== 'enum' ||
			defaultValue === null ||
			defaultValue === undefined ||
			counts.values[defaultValue] === undefined
		) {
			continue;
		}

		// The default comes first, so an equal count keeps it.
		const named = [defaultValue, ...Object.keys(counts.values).filter((value) => value !== defaultValue)].filter(
			(value) => option.choices.includes(value) && checkOption(option, value).ok,
		);

		if (named.length < 2) {
			continue;
		}

		const values = named.map((value) => ({ value, findings: counts.values[value]!.findings }));
		const followed = values.filter((entry) => (counts.places - entry.findings) * 100 >= threshold * counts.places);

		const taken = followed.reduce<(typeof values)[number] | null>(
			(best, entry) => (best === null || entry.findings < best.findings ? entry : best),
			null,
		);

		const result: VariantRow['result'] = counts.places === 0 ? 'none' : taken === null ? 'mixed' : 'value';
		const value = result === 'value' ? taken!.value : null;
		const readers = option.rules.filter((id) => catalog.rules.some((rule) => rule.id === id));

		rows.push({
			key,
			places: counts.places,
			values: values.map((entry) => ({ value: entry.value, share: percent(counts.places - entry.findings, counts.places) })),
			defaultValue,
			result,
			value,
			readers,
			written: false,
		});
	}

	return rows;
}

/**
 * The counts of the rules with those of the rules that a setting changes taken from the build of the value the proposal takes for it.
 * The value that is the default changes nothing, because the counts of the rules are the default's.
 * A rule that several settings change takes the counts of the first of them, in the order of the file, whose value is not the default.
 */
function countsUnder(survey: Survey, picked: readonly VariantRow[]): Record<string, RuleCounts> {
	const under = { ...survey.rules };
	const replaced = new Set<string>();

	for (const row of picked) {
		if (row.value === null || row.value === row.defaultValue) {
			continue;
		}

		for (const [id, counts] of Object.entries(survey.variants[row.key]!.values[row.value]!.rules)) {
			if (!replaced.has(id)) {
				under[id] = counts;
				replaced.add(id);
			}
		}
	}

	return under;
}

/** The three most-called receivers as the value of `stanza_receiver_roots`, written only while a rule that reads the key is on in the proposal. */
function receiverRoots<S>(catalog: Catalog<S>, survey: Survey, config: Config): ReceiverRoots | null {
	const option = optionOf(catalog, 'stanza_receiver_roots');

	if (option === undefined) {
		return null;
	}

	// A name that the key could not hold, such as one with a comma, would come back as two; it is left out.
	const usable = [...survey.receivers]
		.sort((a, b) => b.calls - a.calls)
		.filter((receiver) => !receiver.name.includes(',') && checkOption(option, receiver.name).ok && receiver.name.trim() !== '')
		.slice(0, 3);

	const checked = usable.length === 0 ? null : checkOption(option, csharpListValue(usable.map((receiver) => receiver.name)));
	const readers = option.rules.filter((id) => catalog.rules.some((rule) => rule.id === id));
	const reading = catalog.rules.filter((rule) => readers.includes(rule.id) && isReporting(effectiveState(rule, config)));

	return {
		top: usable,
		value: checked?.ok ? checked.value : null,
		readers,
		written: checked?.ok === true && checked.value !== null && reading.length > 0,
	};
}

/** What the file holds, for the summary under the drop zone: counts that need no threshold. */
export interface SurveyTotals {
	pairs: number;
	pairPlaces: number;
	singles: number;
	singlePlaces: number;
	variants: number;
	variantPlaces: number;
	receivers: number;
	calls: number;
}

export function totalsOf<S>(catalog: Catalog<S>, survey: Survey): SurveyTotals {
	const { pairs, singles, variants } = propose(catalog, survey, defaultThreshold);

	return {
		pairs: pairs.length,
		pairPlaces: pairs.reduce((sum, row) => sum + row.places, 0),
		singles: singles.length,
		singlePlaces: singles.reduce((sum, row) => sum + row.places, 0),
		variants: variants.length,
		variantPlaces: variants.reduce((sum, row) => sum + row.places, 0),
		receivers: survey.receivers.length,
		calls: survey.receivers.reduce((sum, receiver) => sum + receiver.calls, 0),
	};
}

/**
 * A share to one place, cut and not rounded: 94.96% is below a threshold of 95, so it must not read as 95.0%.
 * The nudge keeps a share that division left a hair under a tenth.
 */
export const formatShare = (share: number): string => `${(Math.floor(share * 10 + 1e-9) / 10).toFixed(1)}%`;

/** The file the check reads the proposal from; the visitor saves it beside the solution. */
export const proposalFile = 'stanza-proposal.editorconfig';

/**
 * The command that runs the check on the proposal.
 * The level and the formatter live in the MSBuild properties and not in the `.editorconfig`, and the script keeps a project's own level without a switch,
 * so the command always names both, with the values the MSBuild group writes.
 */
export function checkCommand(picks: Pick<Config, 'level' | 'formatter'>): string {
	return `pwsh survey.ps1 -Check -Proposal ${proposalFile} -Level ${picks.level} -Formatter ${picks.formatter}`;
}
