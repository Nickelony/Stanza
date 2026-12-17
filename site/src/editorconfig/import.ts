import {
	applyImportedOption,
	applyImportedRule,
	checkOption,
	isRuleChanged,
	readsOption,
	severities,
	trimHorizontal,
	type Config,
	type Context,
} from '../state/config.ts';
import type { Catalog, Option, RuleSetting } from '../state/model.ts';
import { counted } from '../util/counted.ts';

/** The longest file the page reads, in characters; an `.editorconfig` that matters is far shorter. */
export const maxImportLength = 1 << 20;

/** How many skipped notes the report lists; a file of bogus keys would otherwise draw a list item for each. */
export const maxListedNotes = 200;

/** The longest stretch of a line a note quotes. */
const maxQuoted = 120;

/** A line, or a section, the import did not apply. */
export interface ImportNote {
	/** The line of the file, counted from 1. */
	line: number;

	/** The line as written, cut to a length a list can show. */
	text: string;
	reason: string;
}

export interface ImportResult {
	/** The configuration with the file applied; the configuration passed in, untouched, when the file was refused. */
	config: Config;

	/** The changes the form counts after import. */
	rules: number;
	options: number;

	/** The Stanza lines the import left out. */
	skipped: ImportNote[];

	/** The lines of other settings, such as `indent_style`, which the page has no use for and does not list. */
	ignored: number;

	/** Why the file was not read at all, or `null`. */
	refused: string | null;
}

/** What each scope assigned, by rule ID or option key. */
type ByScope = Record<Context, Map<string, string>>;
type Scope = 'analyzer' | `.${string}`;

/** What a severity word of a rule line is stored as: Roslyn reads `refactoring` as another name for `silent`, which is how the page shows it. */
const severityAliases: ReadonlyMap<string, string> = new Map([['refactoring', 'silent']]);
const severityWords: ReadonlySet<string> = new Set([...severities, ...severityAliases.keys(), 'default']);

/** Cuts the text at its first `#` or `;`, which a section header may escape with a backslash, as the C# reader does. */
function stripComment(text: string, honorsEscapes: boolean): string {
	for (let offset = 0; offset < text.length; offset++) {
		if (honorsEscapes && text[offset] === '\\') {
			offset++;
		} else if (text[offset] === '#' || text[offset] === ';') {
			return trimHorizontal(text.slice(0, offset));
		}
	}

	return trimHorizontal(text);
}

/** The key ends at the first `=` or `:`, whichever comes first, as it does in `stanza-markup`; the result is -1 when there is neither. */
function findSeparator(line: string): number {
	const equals = line.indexOf('=');
	const colon = line.indexOf(':');

	if (equals < 0) {
		return colon;
	}

	return colon < 0 ? equals : Math.min(equals, colon);
}

/** The value of a line cut of its trailing comment and, on a `csharp_` key, of its `:severity` suffix; a `stanza_` value keeps its colon. */
function stripCommentAndSeverity(key: string, raw: string): string {
	const value = stripComment(raw, false);

	if (key.startsWith('csharp_')) {
		const colon = value.indexOf(':');
		return colon < 0 ? value : value.slice(0, colon).trimEnd();
	}

	return value;
}

/** What the expansion of a section header may spend: how many alternatives it builds, and how many characters they hold together. */
export interface BraceLimits {
	alternatives: number;
	characters: number;
}

/** The limits of a header: a section that matches C# or markup files is a short glob, so a header that needs more is not one. */
export const braceLimits: Readonly<BraceLimits> = { alternatives: 64, characters: 4096 };

/**
 * Finds where the complete character class that opens at an offset ends, or -1: this reader skips only complete, nonempty classes.
 * The next `]` is kept between calls, so a header of many brackets is read in one pass.
 */
function classFinder(text: string): (offset: number) => number {
	let next = -2;

	return (offset) => {
		if (text[offset] !== '[') {
			return -1;
		}

		if (next !== -1 && next <= offset) {
			next = text.indexOf(']', offset + 1);
		}

		return next > offset + 1 ? next : -1;
	};
}

/**
 * Splits the first `{a,b}` of a glob into its alternatives, and does the same for the braces left in each.
 * A backslash escapes the next character and a complete `[...]` class is skipped whole, so a brace or a comma in one is a literal, as in the glob matcher of `stanza-markup`.
 * The limits are charged before an alternative is built, so a header never builds more than they allow,
 * and the result is `null` when they run out, which the caller treats as a glob it cannot read.
 * A test passes its own budget and reads what is left.
 */
export function expandBraces(glob: string, budget: BraceLimits = { ...braceLimits }): string[] | null {
	const results: string[] = [];
	const pending = [glob];

	for (let current = pending.pop(); current !== undefined; current = pending.pop()) {
		let open = -1;
		let depth = 0;
		let close = -1;

		const commas: number[] = [];
		const classEnd = classFinder(current);

		for (let index = 0; index < current.length; index++) {
			const character = current[index];
			const classClose = classEnd(index);

			if (character === '\\') {
				index++;
			} else if (classClose >= 0) {
				index = classClose;
			} else if (character === '{') {
				open = open < 0 ? index : open;
				depth++;
			} else if (character === '}' && open >= 0) {
				depth--;

				if (depth === 0) {
					close = index;
					break;
				}
			} else if (character === ',' && depth === 1) {
				commas.push(index);

				if (commas.length > budget.alternatives) {
					return null;
				}
			}
		}

		// A brace with no comma, or none that closes, is a literal as far as this reader goes.
		if (open < 0 || close < 0 || commas.length === 0) {
			results.push(current);
			continue;
		}

		const bounds = [open, ...commas, close];
		const rest = current.length - close - 1;

		for (let part = bounds.length - 2; part >= 0; part--) {
			const length = open + (bounds[part + 1]! - bounds[part]! - 1) + rest;

			budget.alternatives--;
			budget.characters -= length;

			if (budget.alternatives < 0 || budget.characters < 0) {
				return null;
			}

			pending.push(current.slice(0, open) + current.slice(bounds[part]! + 1, bounds[part + 1]) + current.slice(close + 1));
		}
	}

	return results;
}

/**
 * The tools whose sections the glob of a header reaches: the analyzer for C# files, `stanza-markup` for the markup files of the profiles, both for a glob of every file.
 * The result is `null` for a header that needs more than the limits to expand, which is a glob the reader cannot read and no section for other files.
 */
function scopesOf(header: string, markupExtensions: readonly string[]): Scope[] | null {
	// Roslyn reads ** before expanding braces. Two stars joined by expansion still match one name.
	// The page refuses NUL in the input, and two keep the expansion budget unchanged.
	const doubleStar = '\0\0';
	const alternatives = expandBraces(header.replaceAll('**', doubleStar));

	if (alternatives === null) {
		return null;
	}

	// A slash anywhere anchors every alternative to the directory of the .editorconfig.
	// A single star then reaches only the root, and **/ needs a directory below it.
	const anchored = header.includes('/');
	const start = header.startsWith('/') ? 1 : 0;
	const root = new Set<string>();
	const nested = new Set<string>();

	for (const alternative of alternatives) {
		// A run crosses directories only when it contains a double star from the header itself.
		const glob = alternative.slice(start).replace(/[*\0]+/g, (stars) => (stars.includes(doubleStar) ? '**' : '*'));
		const match = /^(\*\*\/)?(\*{1,2})(?:\.([a-z0-9]+))?$/.exec(glob);

		if (!match) {
			continue;
		}

		const extension = match[3] ?? '*';

		if (!match[1]) {
			root.add(extension);
		}

		if (!anchored || match[1] || match[2] === '**') {
			nested.add(extension);
		}
	}

	const covers = (extension: string): boolean => (root.has('*') || root.has(extension)) && (nested.has('*') || nested.has(extension));
	const scopes: Scope[] = covers('cs') ? ['analyzer'] : [];

	for (const extension of markupExtensions) {
		if (covers(extension)) {
			scopes.push(`.${extension}`);
		}
	}

	return scopes;
}

function quoted(line: string): string {
	return line.length > maxQuoted ? `${line.slice(0, maxQuoted)}...` : line;
}

/** Why a file of that many characters or bytes is not read, or `null` when its size is fine. */
export function sizeRefusal(size: number): string | null {
	return size > maxImportLength ? `The file is larger than ${maxImportLength / 1024} KB, which is more than an .editorconfig holds.` : null;
}

/** The result for a file that was not read at all: the configuration stays as it was. */
export function refusal(config: Config, refused: string): ImportResult {
	return { config, rules: 0, options: 0, skipped: [], ignored: 0, refused };
}

/** Reads the value of an option line the way its page allows; an enum is matched without regard to case, as an `.editorconfig` reads values. */
function checkImported<S>(option: Option<S>, value: string): ReturnType<typeof checkOption> {
	const checked = checkOption(option, value);

	if (checked.ok && checked.value === null && option.key === 'stanza_markup_separated_elements') {
		return { ok: true, value: 'none' };
	}

	if (checked.ok || option.kind !== 'enum') {
		return checked;
	}

	const lower = value.toLowerCase();
	const match = option.choices.find((choice) => choice.toLowerCase() === lower);

	return match === undefined ? checked : { ok: true, value: match };
}

/** What the lines of a file give before the values are resolved: the assignments by scope, the lines left out and the sections seen. */
interface Reading {
	analyzer: Map<string, string>;
	markupOnCs: Map<string, string>;
	brokenHeader: boolean;
	markup: Map<string, Map<string, string>>;
	skipped: ImportNote[];
	ignored: number;
	analyzerSeen: boolean;
}

/** Why a text is not read at all, or `null` when it is. */
function refusalOf(text: unknown): string | null {
	if (typeof text !== 'string') {
		return 'The file could not be read as text.';
	}

	return sizeRefusal(text.length) ?? (text.includes('\0') ? 'The file is not text: it holds a NUL character.' : null);
}

const byteOrderMark = String.fromCharCode(0xfeff);

/** Splits the text into its lines at a CRLF, a CR or an LF, as the readers do, after the byte order mark a file may open with. */
function readLines(text: string): string[] {
	return (text.startsWith(byteOrderMark) ? text.slice(1) : text).split(/\r\n|\r|\n/);
}

/** The reason a line is left out when the page has no such rule or key: the page that holds it, or that this one does not. */
function missingReason<S>(catalog: Catalog<S>, kind: 'rule' | 'option', name: string): string {
	const { elsewhere } = catalog;
	const moved = kind === 'rule' ? elsewhere?.rules : elsewhere?.options;

	if (elsewhere && moved?.includes(name)) {
		return `${name} belongs to the ${elsewhere.page} page; import the file there.`;
	}

	return kind === 'rule' ? `The page has no rule ${name}.` : `The page has no option ${quoted(name)}.`;
}

/** Keep the last assignment for each extension until all the sections have been read. */
function assign(reading: Reading, scopes: readonly Scope[], key: string, assignment: string): void {
	for (const scope of scopes) {
		if (scope === 'analyzer') {
			reading.analyzer.set(key, assignment);

			// A profile in this file or a parent can give stanza-markup the same C# files.
			if (!reading.brokenHeader) {
				reading.markupOnCs.set(key, assignment);
			}
		} else {
			const extension = scope.slice(1);
			const values = reading.markup.get(extension) ?? new Map<string, string>();

			values.set(key, assignment);
			reading.markup.set(extension, values);
		}
	}
}

/** Drops what earlier lines assigned to the key under the scopes. */
function unassign(reading: Reading, scopes: readonly Scope[], key: string): void {
	for (const scope of scopes) {
		if (scope === 'analyzer') {
			reading.analyzer.delete(key);

			if (!reading.brokenHeader) {
				reading.markupOnCs.delete(key);
			}
		} else {
			const extension = scope.slice(1);
			const values = reading.markup.get(extension);

			values?.delete(key);

			// An extension with no value left needs no section.
			if (values?.size === 0) {
				reading.markup.delete(extension);
			}
		}
	}
}

/** Notes the rule line, or collects its severity under each scope that read it. */
function collectRule<S>(
	catalog: Catalog<S>,
	reading: Reading,
	scopes: readonly Scope[],
	ruleId: string,
	value: string,
	note: (reason: string) => ImportNote,
): void {
	if (!catalog.rules.some((rule) => rule.id === ruleId)) {
		reading.skipped.push(note(missingReason(catalog, 'rule', ruleId)));
	} else if (value.toLowerCase() !== 'unset' && !severityWords.has(value.toLowerCase())) {
		reading.skipped.push(note(`"${quoted(value)}" is not a severity; use ${[...severityWords].join(', ')}.`));
	} else if (!scopes.includes('analyzer') && !isReadByMarkup(catalog, ruleId)) {
		reading.skipped.push(note(`${ruleId} is a rule for C# files, but this section covers only markup files, which it does not judge.`));
	} else {
		const severity = value.toLowerCase();
		assign(reading, scopes, ruleId, severityAliases.get(severity) ?? severity);
	}
}

/** Notes the option line, or collects its value under each scope that read it. */
function collectOption<S>(
	catalog: Catalog<S>,
	reading: Reading,
	scopes: readonly Scope[],
	key: string,
	value: string,
	note: (reason: string) => ImportNote,
): void {
	const option = catalog.options.find((candidate) => candidate.key === key);

	if (!option) {
		reading.skipped.push(note(missingReason(catalog, 'option', key)));
		return;
	}

	// Keep a reset until a later line replaces it or the form has to represent it.
	const checked = value.toLowerCase() === 'unset' ? { ok: true as const, value: 'unset' } : checkImported(option, value);

	if (!checked.ok) {
		reading.skipped.push(note(checked.reason));
	} else if (checked.value === null && !hasAssignment(reading, scopes, option.key)) {
		reading.skipped.push(note('The value is empty.'));
	} else if (!scopes.includes('analyzer') && !readsOption(option, 'markup')) {
		reading.skipped.push(note(`${key} is an option for C# files, but this section covers only markup files, which do not read it.`));
	} else if (checked.value === null && option.kind !== 'list') {
		// A later empty value brings back the default, which the form writes as no line at all.
		unassign(reading, scopes, option.key);
	} else {
		// A list can say the same with `unset`.
		assign(reading, scopes, option.key, checked.value ?? 'unset');
	}
}

/** Whether an earlier line gave the key a value that a line under the scopes can clear. */
function hasAssignment(reading: Reading, scopes: readonly Scope[], key: string): boolean {
	return scopes.some((scope) =>
		scope === 'analyzer'
			? reading.analyzer.has(key) || (!reading.brokenHeader && reading.markupOnCs.has(key))
			: reading.markup.get(scope.slice(1))?.has(key),
	);
}

/** Whether `stanza-markup` reads the rule ID or option key. */
function isReadByMarkup<S>(catalog: Catalog<S>, key: string): boolean {
	if (key.startsWith('ZA')) {
		return catalog.rules.find((rule) => rule.id === key)?.csharp?.readByMarkup === true;
	}

	const option = catalog.options.find((candidate) => candidate.key === key);

	return option !== undefined && readsOption(option, 'markup');
}

/** Walks the lines once, keeping the scope of the section it is in, and collects every Stanza setting a section reads. */
function collectLines<S>(catalog: Catalog<S>, lines: readonly string[]): Reading {
	const reading: Reading = {
		analyzer: new Map(),
		markupOnCs: new Map(),
		brokenHeader: false,
		markup: new Map(),
		skipped: [],
		ignored: 0,
		analyzerSeen: false,
	};

	let scopes: readonly Scope[] = ['analyzer'];
	let header: ImportNote | null = null;
	let tooLarge = false;
	let unread = 0;

	const closeSection = (): void => {
		if (header !== null && unread > 0) {
			const lines = `its ${counted(unread, 'Stanza line')} ${unread === 1 ? 'is' : 'are'} not read`;

			reading.skipped.push({
				...header,

				reason: tooLarge
					? `Its header needs more than ${braceLimits.alternatives} alternatives or ${braceLimits.characters} characters to expand, so ${lines}.`
					: `Not a section for all C# files or the markup files, so ${lines}.`,
			});
		}

		header = null;
		tooLarge = false;
		reading.brokenHeader = false;
		unread = 0;
	};

	lines.forEach((raw, index) => {
		const line = trimHorizontal(raw);
		const note = (reason: string): ImportNote => ({ line: index + 1, text: quoted(line), reason });

		if (line === '' || line.startsWith('#') || line.startsWith(';')) {
			return;
		}

		if (line.startsWith('[')) {
			const bracketed = stripComment(line, true);

			if (!bracketed.endsWith(']') || bracketed.length < 3) {
				// Roslyn keeps the previous section, but stanza-markup ignores keys until the next header.
				closeSection();

				reading.brokenHeader = true;
				scopes = scopes.filter((scope) => scope === 'analyzer');

				reading.skipped.push(note('A header needs a name between [ and ]. stanza-markup skips lines until the next section.'));

				return;
			}

			closeSection();
			const reached = scopesOf(bracketed.slice(1, -1), catalog.markupExtensions);

			tooLarge = reached === null;
			scopes = reached ?? [];

			if (scopes.length === 0) {
				header = note('');
			}

			return;
		}

		const at = findSeparator(line);
		const key = (at < 0 ? line : line.slice(0, at)).trim().toLowerCase();
		const value = at < 0 ? '' : stripCommentAndSeverity(key, line.slice(at + 1));
		const ruleId = /^dotnet_diagnostic\.(za\d+)\.severity$/.exec(key)?.[1]?.toUpperCase();
		const stanza = ruleId !== undefined || key.startsWith('stanza_');

		if (at < 0 || key === '') {
			if (scopes.length === 0) {
				reading.ignored++;
			} else {
				reading.skipped.push(note('Not a setting: it needs a key, an equals sign or a colon, and a value.'));
			}

			return;
		}

		if (!stanza) {
			reading.ignored++;
			return;
		}

		if (scopes.length === 0) {
			unread++;
			return;
		}

		if (reading.brokenHeader && catalog.options.some((option) => option.key === key && !readsOption(option, 'analyzer'))) {
			return;
		}

		// A section of the markup files alone gives the tool every line; one that also covers C# files gives it the lines it reads.
		const analyzer = scopes.includes('analyzer');
		const read: readonly Scope[] = analyzer && !isReadByMarkup(catalog, ruleId ?? key) ? ['analyzer'] : scopes;

		reading.analyzerSeen ||= analyzer;

		if (ruleId !== undefined) {
			collectRule(catalog, reading, read, ruleId, value, note);
		} else {
			collectOption(catalog, reading, read, key, value, note);
		}
	});

	closeSection();

	return reading;
}

/** Both sections agree wherever they share a key. */
function resolve(by: ByScope, key: string): { value: string; section: Context | 'both' } | undefined {
	const analyzer = by.analyzer.get(key);
	const markup = by.markup.get(key);

	if (analyzer !== undefined) {
		return { value: analyzer, section: markup === undefined ? 'analyzer' : 'both' };
	}

	return markup === undefined ? undefined : { value: markup, section: 'markup' };
}

/** Settles each rule and option from the scopes that gave it, and builds the result the page shows. */
function resolveReading<S>(catalog: Catalog<S>, reading: Reading, current: Config): ImportResult {
	const { analyzer, skipped } = reading;

	const extensions = catalog.markupExtensions.filter((extension) => reading.markup.has(extension));
	const first = extensions[0];
	const markup = first === undefined ? new Map<string, string>() : reading.markup.get(first)!;

	for (const key of new Set([...analyzer.keys(), ...reading.markupOnCs.keys()])) {
		if (reading.markupOnCs.get(key) !== analyzer.get(key) && isReadByMarkup(catalog, key)) {
			return refusal(current, `Only Roslyn reads ${key} after a broken header. Writing it under [*.cs] could also set it for stanza-markup.`);
		}
	}

	for (const [extension, values] of reading.markup) {
		if (values.size !== markup.size || [...values].some(([key, assignment]) => markup.get(key) !== assignment)) {
			return refusal(current, `The extensions .${first} and .${extension} have different settings. The form can write only one markup section.`);
		}
	}

	for (const [key, assignment] of markup) {
		const other = analyzer.get(key);

		if (other !== undefined && other !== assignment) {
			return refusal(current, `The C# and markup sections give ${key} different values. The form holds one value for both.`);
		}
	}

	for (const [key, value] of [...analyzer, ...markup]) {
		if (value === 'unset' && !catalog.options.some((option) => option.key === key && option.kind === 'list')) {
			return refusal(current, `The form cannot write unset for ${key}.`);
		}
	}

	const collected = { analyzer, markup };
	const config: Config = { ...current, rules: {}, options: {} };

	delete config.imported;

	const resolved = new Map(catalog.rules.map((rule) => [rule.id, resolve(collected, rule.id)]));

	// A choice for both tools writes an extra suppression for the tool alone. Recompute it from the opposite after each edit.
	for (const rule of catalog.rules) {
		const line = resolved.get(rule.id);
		const opposite = rule.opposite === undefined ? undefined : resolved.get(rule.opposite);

		if (
			rule.level === 'no-level' &&
			rule.csharp?.markupOnByDefault &&
			line?.section === 'markup' &&
			line.value === 'none' &&
			opposite?.section === 'both' &&
			opposite.value !== 'default' &&
			opposite.value !== 'none'
		) {
			resolved.delete(rule.id);
		}
	}

	for (const rule of catalog.rules) {
		const line = resolved.get(rule.id);

		if (line) {
			const opposite = rule.opposite === undefined ? undefined : resolved.get(rule.opposite);
			const pair = opposite !== undefined && opposite.value !== 'default';

			applyImportedRule(config, rule, line.section, line.value as RuleSetting, pair ? 'explicit' : 'infer');
		}
	}

	for (const option of catalog.options) {
		const line = resolve(collected, option.key);

		if (line) {
			applyImportedOption(config, option, line.section, line.value);
		}
	}

	skipped.sort((a, b) => a.line - b.line);

	// A default Markup download needs analyzer lines alone. Keep the checkbox ready for edits that require a tool line.
	const ruleCount = catalog.rules.filter((rule) => isRuleChanged(rule, config)).length;
	const optionCount = Object.keys(config.options).length;
	const defaults = ruleCount === 0 && optionCount === 0 && catalog.rules.some((rule) => rule.level === 'no-level');

	config.markupSection = extensions.length > 0 || ((!reading.analyzerSeen || defaults) && current.markupSection);

	if (extensions.length > 0 && extensions.length < catalog.markupExtensions.length) {
		config.markupExtensions = extensions;
	} else {
		delete config.markupExtensions;
	}

	return {
		config,
		rules: ruleCount,
		options: optionCount,
		skipped,
		ignored: reading.ignored,
		refused: null,
	};
}

/**
 * Reads the text of an `.editorconfig` and gives a copy of the configuration whose rules and options are the ones the text sets.
 * It never throws: text that is too large, and input that is not text, is refused whole, which keeps the configuration as it was.
 * A line it cannot apply, such as a malformed header, is listed in `skipped`, so a file of such lines clears the rules and options.
 * A section covering C# files at every depth gives the analyzer values, and one covering a markup extension at every depth gives the `stanza-markup` values,
 * and a section that matches both, such as `[*]`, gives both. The form refuses a key set to different values for the two tools.
 * Markup extensions with different settings need more than one section, so the file is refused.
 * A header too large to expand is a glob it cannot read, so its section is skipped like one for other files.
 */
export function importEditorConfig<S>(catalog: Catalog<S>, text: string, current: Config): ImportResult {
	const refused = refusalOf(text);
	return refused === null ? resolveReading(catalog, collectLines(catalog, readLines(text)), current) : refusal(current, refused);
}

/** The notes the report lists, and how many more the cap left out. */
export function listedNotes(skipped: readonly ImportNote[]): { shown: ImportNote[]; more: number } {
	return { shown: skipped.slice(0, maxListedNotes), more: Math.max(0, skipped.length - maxListedNotes) };
}

/** The sentence that tells the visitor what an import did, for the report beside the output. */
export function summarize(result: ImportResult, name: string): string {
	if (result.refused !== null) {
		return `Nothing was imported from ${name}. ${result.refused}`;
	}

	const read = `Imported ${counted(result.rules, 'rule setting')} and ${counted(result.options, 'option')} from ${name}.`;
	const listed = result.skipped.length > maxListedNotes ? `the first ${maxListedNotes} listed below` : 'listed below';
	const skipped = result.skipped.length > 0 ? ` ${counted(result.skipped.length, 'line')} skipped, ${listed}.` : ' No Stanza line was skipped.';

	const ignored =
		result.ignored > 0
			? ` ${counted(result.ignored, 'line')} of other settings ${result.ignored === 1 ? 'was' : 'were'} not Stanza's and left alone.`
			: '';

	return read + skipped + ignored;
}
