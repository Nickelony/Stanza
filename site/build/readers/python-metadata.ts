import type { DeclaredNumber } from './guides.ts';
import type { SourceFile } from './source.ts';
import { ExtractionError } from './source.ts';

/** The format of `py/metadata.json` this reader understands, which `nickelony_stanza.metadata` writes. */
const supportedFormat = 1;

/** The closed set of words the code declares for a key, the file that reports them, and the default of a key that takes one word. */
export interface DeclaredWords {
	file: string;
	values: string[];
	defaultValue: string | null;
}

/** The code, the name, the level and the opposite a rule registers. */
export interface Registered {
	code: string;
	name: string;
	level: string;

	/** The code of the rule that does the opposite at the same gaps, which `metadata.json` names for the rules of a pair. */
	opposite: string | null;

	/** Whether the rule removes the blank line of a gap, as a tight half of a pair does. */
	keeps: boolean;
}

/** What Python Stanza reports about its options and its rules, in `py/metadata.json`. */
export interface PythonMetadata {
	file: string;

	/** The keys the `[tool.stanza]` table accepts. */
	keys: Set<string>;

	/** The default and the bounds of each key that takes a whole number. */
	numbers: Map<string, DeclaredNumber>;

	/** The words of each key that takes one word, with its default, and of each list whose items are closed to a set of words. */
	words: Map<string, DeclaredWords>;

	/** The default of each key that takes a list of strings. */
	lists: Map<string, string[]>;
	rules: Registered[];
}

type Json = Record<string, unknown>;

const isObject = (value: unknown): value is Json => typeof value === 'object' && value !== null && !Array.isArray(value);

/** Reads the metadata of Python Stanza from the text of its file, and fails with the file when a field is missing or has another type. */
export function parsePythonMetadata(source: SourceFile): PythonMetadata {
	const { file } = source;

	const fail = (message: string): never => {
		throw new ExtractionError(file, message);
	};

	const object = (value: unknown, where: string): Json => (isObject(value) ? value : fail(`${where} is not an object`));

	const strings = (value: unknown, where: string): string[] =>
		Array.isArray(value) && value.every((item) => typeof item === 'string') ? (value as string[]) : fail(`${where} is not a list of strings`);

	const text = (value: unknown, where: string): string => (typeof value === 'string' ? value : fail(`${where} is not a string`));
	const whole = (value: unknown, where: string): number => (Number.isInteger(value) ? (value as number) : fail(`${where} is not a whole number`));

	let parsed: unknown;

	try {
		parsed = JSON.parse(source.text);
	} catch (error) {
		return fail(`is not JSON: ${(error as Error).message}`);
	}

	const root = object(parsed, 'the file');

	if (root.format !== supportedFormat) {
		fail(`has format ${String(root.format)}, but this build reads format ${supportedFormat}`);
	}

	const keys = new Set(strings(root.keys, 'keys'));
	const numbers = new Map<string, DeclaredNumber>();
	const words = new Map<string, DeclaredWords>();
	const lists = new Map<string, string[]>();

	for (const [key, value] of Object.entries(object(root.options, 'options'))) {
		const where = `options.${key}`;
		const facts = object(value, where);

		if (!keys.has(key)) {
			fail(`${where} describes a key that keys does not list`);
		}

		switch (facts.kind) {
			case 'number':
				numbers.set(key, {
					value: whole(facts.default, `${where}.default`),
					min: whole(facts.min, `${where}.min`),
					max: whole(facts.max, `${where}.max`),
				});

				break;

			case 'word': {
				const values = strings(facts.choices, `${where}.choices`);
				const defaultValue = text(facts.default, `${where}.default`);

				if (!values.includes(defaultValue)) {
					fail(`the default of ${key} "${defaultValue}" is none of the values ${values.join(', ')}`);
				}

				words.set(key, { file, values, defaultValue });
				break;
			}

			case 'words':
				words.set(key, { file, values: strings(facts.choices, `${where}.choices`), defaultValue: null });
				lists.set(key, strings(facts.default, `${where}.default`));
				break;

			case 'list':
				lists.set(key, strings(facts.default, `${where}.default`));
				break;

			default:
				fail(`${where}.kind is ${String(facts.kind)}, which is none of number, word, words, list`);
		}
	}

	if (!Array.isArray(root.rules)) {
		fail('rules is not a list');
	}

	const rules = (root.rules as unknown[]).map((entry, index): Registered => {
		const where = `rules[${index}]`;
		const rule = object(entry, where);
		const opposite = rule.opposite === null ? null : text(rule.opposite, `${where}.opposite`);

		return {
			code: text(rule.code, `${where}.code`),
			name: text(rule.name, `${where}.name`),
			level: text(rule.level, `${where}.level`),
			opposite,
			keeps: text(rule.role, `${where}.role`) === 'keep',
		};
	});

	return { file, keys, numbers, words, lists, rules };
}
