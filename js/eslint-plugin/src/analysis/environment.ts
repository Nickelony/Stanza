/** The values several rules share, so every rule reads a statement the same way. */
export interface Environment extends SharedSettings {
	readonly receiverEnabled: boolean;
	readonly receiverSeparationEnabled: boolean;

	/** With `separate-await-runs` enabled, test, assertion and configured receiver groups still take precedence over await runs. */
	readonly awaitEnabled: boolean;
}

export const defaultReceiverRoots: readonly string[] = [];
export const defaultReceiverComparison = 'root';
export const defaultReturnGaps = 'multiline';
export const defaultDeclarationShapes = 'split';
export const defaultSuppressionBlockPadding = 'tight';

export const defaultGuardRoots: readonly string[] = ['assert', 'invariant'];
export const defaultAssertionRoots: readonly string[] = ['assert', 'expect', 'expectTypeOf', 't'];

export const defaultTestRoots: readonly string[] = [
	'describe',
	'it',
	'test',
	'suite',
	'context',
	'specify',
	'before',
	'beforeAll',
	'beforeEach',
	'after',
	'afterAll',
	'afterEach',
];

export const defaultMaxLooseRunSize = 3;
export const leastMaxLooseRunSize = 0;
export const greatestMaxLooseRunSize = 1000;

/** The settings that `settings.stanza` holds, which `readSharedSettings` returns once they are read. */
export type SharedSettings = {
	readonly [Key in keyof typeof settingTable]: ReturnType<(typeof settingTable)[Key]['read']>;
};

/** Reads one setting from its configured value, which is never `undefined`, and throws when the value is invalid. */
type SettingReader<Value> = (key: string, value: unknown) => Value;

/** Tells a value in a message, with a string quoted. */
function describeValue(value: unknown): string {
	if (typeof value === 'string') {
		return JSON.stringify(value);
	}

	if (typeof value !== 'object' || value === null) {
		return String(value);
	}

	try {
		return JSON.stringify(value);
	} catch {
		return Object.prototype.toString.call(value);
	}
}

/** Lists words as `a, b and c`. */
function listWords(words: readonly string[]): string {
	return words.length < 2 ? words.join('') : `${words.slice(0, -1).join(', ')} and ${words.at(-1)}`;
}

/** Reads a list of names; an empty list is no names, and a value that is no array of strings, or a name that is blank or padded with spaces, is an error. */
function readNames(): SettingReader<ReadonlySet<string>> {
	return (key, value) => {
		if (!Array.isArray(value)) {
			throw new Error(`Stanza: setting "${key}" must be an array of strings, but is ${describeValue(value)}.`);
		}

		const index = value.findIndex((item) => typeof item !== 'string');

		if (index >= 0) {
			throw new Error(`Stanza: setting "${key}" must be an array of strings, but item ${index} is ${describeValue(value[index])}.`);
		}

		// A name is matched exactly, so a blank one or one with spaces around it would match nothing and only hide a typo.
		const padded = (value as string[]).findIndex((item) => item === '' || item.trim() !== item);

		if (padded >= 0) {
			throw new Error(
				`Stanza: setting "${key}" must list names that are not blank and have no spaces around them, but item ${padded} is ${describeValue(value[padded])}.`,
			);
		}

		return new Set(value as string[]);
	};
}

/** Reads the size of a loose run; a value that is no whole number from the least to the greatest is an error. */
const readLooseRunSize: SettingReader<number> = (key, value) => {
	if (typeof value === 'number' && Number.isInteger(value) && value >= leastMaxLooseRunSize && value <= greatestMaxLooseRunSize) {
		return value;
	}

	throw new Error(
		`Stanza: setting "${key}" must be a whole number from ${leastMaxLooseRunSize} to ${greatestMaxLooseRunSize}, but is ${describeValue(value)}.`,
	);
};

/** The choices of a setting drive both validation and the dropdown of the configurator. */
function wordSetting<const Choices extends readonly string[]>(defaultValue: NoInfer<Choices[number]>, choices: Choices) {
	const read: SettingReader<Choices[number]> = (key, value) => {
		const match = choices.find((word) => word === value);

		if (match !== undefined) {
			return match;
		}

		const words = choices.map((word) => JSON.stringify(word));
		const last = words.pop();
		const allowed = words.join(', ') + (words.length > 1 ? ',' : '') + ' or ' + last;

		throw new Error(`Stanza: setting "${key}" must be ${allowed}, but is ${describeValue(value)}.`);
	};

	return { defaultValue, choices, read };
}

/** The one table of the settings: each key `settings.stanza` accepts, with the default of an absent key and how a present value is read. */
export const settingTable = {
	returnGaps: wordSetting(defaultReturnGaps, ['multiline', 'multiline-or-unrelated', 'unrelated']),
	declarationShapes: wordSetting(defaultDeclarationShapes, ['merge', 'split']),
	receiverComparison: wordSetting(defaultReceiverComparison, ['root', 'path']),
	receiverRoots: { defaultValue: new Set(defaultReceiverRoots), read: readNames() },
	assertionRoots: { defaultValue: new Set(defaultAssertionRoots), read: readNames() },
	guardRoots: { defaultValue: new Set(defaultGuardRoots), read: readNames() },
	maxLooseRunSize: { defaultValue: defaultMaxLooseRunSize, read: readLooseRunSize, min: leastMaxLooseRunSize, max: greatestMaxLooseRunSize },
	testRoots: { defaultValue: new Set(defaultTestRoots), read: readNames() },
	suppressionBlockPadding: wordSetting(defaultSuppressionBlockPadding, ['padded', 'tight']),
};

const settingKeys = Object.keys(settingTable) as (keyof typeof settingTable)[];
const sortedSettingKeys = [...settingKeys].sort();

/** Validates `settings.stanza` and reads each key, with the default for a key it leaves out; an invalid setting throws an error that says what to change. */
function readStanzaSettings(stanza: unknown): SharedSettings {
	if (stanza !== undefined && (typeof stanza !== 'object' || stanza === null || Array.isArray(stanza))) {
		throw new Error(
			`Stanza: settings.stanza must be an object of settings, but is ${describeValue(stanza)}; the settings are ${listWords(sortedSettingKeys)}.`,
		);
	}

	const values = (stanza ?? {}) as Record<string, unknown>;

	for (const key of Object.keys(values)) {
		if (!Object.hasOwn(settingTable, key)) {
			throw new Error(`Stanza: unknown setting "${key}" in settings.stanza; the settings are ${listWords(sortedSettingKeys)}.`);
		}
	}

	const read: Record<string, unknown> = {};

	for (const key of settingKeys) {
		const value = values[key];
		read[key] = value === undefined ? settingTable[key].defaultValue : settingTable[key].read(key, value);
	}

	return read as unknown as SharedSettings;
}

const noSettings = readStanzaSettings(undefined);
const readSettings = new WeakMap<object, SharedSettings>();

/**
 * Reads `settings.stanza`, and throws an error for an unknown key or a value of the wrong type or range, so no mistake is silently ignored.
 * A settings object is validated once, so every rule and file of one configuration shares the reading.
 */
export function readSharedSettings(settings: unknown): SharedSettings {
	if (typeof settings !== 'object' || settings === null) {
		return noSettings;
	}

	let shared = readSettings.get(settings);

	if (shared === undefined) {
		shared = readStanzaSettings((settings as Record<string, unknown>)['stanza']);
		readSettings.set(settings, shared);
	}

	return shared;
}
