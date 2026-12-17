import { readFileSync } from 'node:fs';

import { describe, expect, it } from 'vitest';

import { decodeHash, encodeHash } from '../../src/address/hash.ts';
import {
	checkCommand,
	formatShare,
	lineLimitOf,
	maxSurveyBuckets,
	maxSurveyLength,
	propose,
	readSurvey,
	sizeRefusalOf,
	totalsOf,
	type Survey,
	type VariantValue,
} from '../../src/editorconfig/survey.ts';
import { csharp } from '../../src/languages/csharp.ts';
import { changedCount, effectiveState } from '../../src/state/config.ts';
import { generateEditorConfig } from '../../src/writers/editorconfig.ts';
import { changedProperties, generatePropertyGroup } from '../../src/writers/msbuild.ts';
import { catalog, option, realCatalog, rule } from '../fixtures.ts';

const sampleText = readFileSync(new URL('fixtures/stanza-survey.json', import.meta.url), 'utf8');

function sampleSurvey(): Survey {
	const read = readSurvey(sampleText, 'csharp');

	if (read.survey === null) {
		throw new Error(read.refused);
	}

	return read.survey;
}

/** A survey that counts only what the test gives, with 1000 lines at 10 to 19 columns. */
function surveyOf(rules: Survey['rules'], changes: Partial<Survey> = {}): Survey {
	return {
		format: 2,
		files: 1,
		lines: 1000,
		rules,
		variants: {},
		lineLengths: { bucket: 10, counts: [0, 1000], over: 0 },
		receivers: [],
		...changes,
	};
}

const text = (json: Record<string, unknown>): string => JSON.stringify({ ...JSON.parse(sampleText), ...json });

describe('reading a survey file', () => {
	it('reads the sample file of format 1, which counts no setting that picks a variant', () => {
		const survey = sampleSurvey();

		expect(survey.format).toBe(1);
		expect(survey.variants).toEqual({});
		expect(survey.files).toBe(1284);
		expect(survey.lines).toBe(182406);
		expect(survey.rules.ZA0306).toEqual({ findings: 60 });
		expect(survey.rules.ZA0001).toEqual({ findings: 250, followed: 6160 });
		expect(survey.lineLengths.bucket).toBe(10);
		expect(survey.receivers.map((receiver) => receiver.name)).toEqual(['db', 'logger', 'builder', 'services', 'mapper']);
	});

	it('bounds the chart even when empty buckets fit under the file size limit', () => {
		const input = (length: number) => text({ lineLengths: { bucket: 10, counts: Array(length).fill(0), over: 0 } });

		expect(readSurvey(input(maxSurveyBuckets), 'csharp').refused).toBeNull();

		for (const length of [maxSurveyBuckets + 1, 160000]) {
			const file = input(length);

			expect(file.length).toBeLessThan(maxSurveyLength);
			expect(readSurvey(file, 'csharp').refused).toContain('buckets');
		}
	});

	it('refuses another format with one line that names the formats it reads', () => {
		expect(readSurvey(text({ format: 3 }), 'csharp')).toEqual({
			survey: null,
			refused: 'This file is survey format 3. This page reads formats 1 and 2.',
		});

		expect(readSurvey(text({ format: 0 }), 'csharp').refused).toBe('This file is survey format 0. This page reads formats 1 and 2.');
	});

	it('refuses a file that names no format number', () => {
		expect(readSurvey(text({ format: '1' }), 'csharp').refused).toBe('This file names no survey format. This page reads formats 1 and 2.');
		expect(readSurvey(text({ format: 1.5 }), 'csharp').refused).toBe('This file names no survey format. This page reads formats 1 and 2.');
	});

	it("refuses another product than the page's, with the names of both", () => {
		expect(readSurvey(text({ product: 'js' }), 'csharp').refused).toBe('This file is a survey of JS/TS code. This page reads surveys of C# code.');
		expect(readSurvey(text({ product: 'rust' }), 'csharp').refused).toBe('This file is a survey of rust code. This page reads surveys of C# code.');
		expect(readSurvey(text({ product: 3 }), 'csharp').refused).toBe('This file names no product. This page reads surveys of C# code.');

		expect(readSurvey(text({ product: 'csharp' }), 'python').refused).toBe(
			'This file is a survey of C# code. This page reads surveys of Python code.',
		);
	});

	it('checks the format before the product', () => {
		expect(readSurvey(text({ format: 3, product: 'js' }), 'csharp').refused).toBe('This file is survey format 3. This page reads formats 1 and 2.');
	});

	describe('the settings that pick a variant', () => {
		const variants = {
			stanza_declaration_shapes: { places: 12, values: { merge: { findings: 12 }, split: { findings: 0 } } },
			stanza_region_padding: { places: 0, values: { padded: { findings: 0 }, tight: { findings: 0 } } },
		};

		it('reads the counts of a file of format 2, in the order of the file', () => {
			const read = readSurvey(text({ format: 2, variants }), 'csharp');

			expect(read.refused).toBeNull();
			expect(read.survey?.format).toBe(2);
			expect(Object.keys(read.survey!.variants)).toEqual(['stanza_declaration_shapes', 'stanza_region_padding']);

			expect(read.survey!.variants.stanza_declaration_shapes).toEqual({
				places: 12,

				values: {
					merge: { findings: 12, rules: {} },
					split: { findings: 0, rules: {} },
				},
			});

			expect(Object.keys(read.survey!.variants.stanza_declaration_shapes!.values)).toEqual(['merge', 'split']);
		});

		it('reads the counts of the rules of each value, the followed places only where the value reports them', () => {
			const withRules = {
				stanza_region_padding: {
					places: 4,

					values: {
						padded: { findings: 4, rules: { ZA0401: { findings: 4, followed: 6 }, ZA0404: { findings: 0 } } },
						tight: { findings: 0, rules: { ZA0401: { findings: 0, followed: 10 }, ZA0404: { findings: 0 } } },
					},
				},
			};

			const read = readSurvey(text({ format: 2, variants: withRules }), 'csharp');

			expect(read.refused).toBeNull();

			expect(read.survey!.variants.stanza_region_padding!.values).toEqual({
				padded: { findings: 4, rules: { ZA0401: { findings: 4, followed: 6 }, ZA0404: { findings: 0 } } },
				tight: { findings: 0, rules: { ZA0401: { findings: 0, followed: 10 }, ZA0404: { findings: 0 } } },
			});
		});

		it('refuses counts of a rule under a value that are not whole numbers, and names the key', () => {
			const message = 'The counts of stanza_region_padding in this file are not whole numbers, or one is more than its places.';

			const refusal = (rules: unknown): string | null =>
				readSurvey(text({ format: 2, variants: { stanza_region_padding: { places: 4, values: { padded: { findings: 4, rules } } } } }), 'csharp')
					.refused;

			expect(refusal({ ZA0401: { findings: -1 } })).toBe(message);
			expect(refusal({ ZA0401: { findings: 1, followed: 1.5 } })).toBe(message);
			expect(refusal({ ZA0401: 3 })).toBe(message);
			expect(refusal([])).toBe(message);
			expect(refusal('x')).toBe(message);
			expect(refusal({ ZA0401: { findings: 1 } })).toBeNull();
		});

		it('reads a file of format 2 that holds none as one with none, and ignores the settings of a file of format 1', () => {
			expect(readSurvey(text({ format: 2, variants: {} }), 'csharp').survey?.variants).toEqual({});
			expect(readSurvey(text({ format: 1 }), 'csharp').survey?.variants).toEqual({});
			expect(readSurvey(text({ format: 1, variants }), 'csharp').survey?.variants).toEqual({});

			const { variants: _variants, ...without } = JSON.parse(text({ format: 2 })) as Record<string, unknown>;

			expect(readSurvey(JSON.stringify(without), 'csharp').survey?.variants).toEqual({});
		});

		it('refuses a setting whose counts are not whole numbers, or are above its places, and names the key', () => {
			const refusal = (entry: unknown): string | null =>
				readSurvey(text({ format: 2, variants: { stanza_declaration_shapes: entry } }), 'csharp').refused;

			const message = 'The counts of stanza_declaration_shapes in this file are not whole numbers, or one is more than its places.';

			expect(refusal({ places: -1, values: { merge: { findings: 0 } } })).toBe(message);
			expect(refusal({ places: 1.5, values: { merge: { findings: 0 } } })).toBe(message);
			expect(refusal({ places: 3, values: { merge: { findings: 4 } } })).toBe(message);
			expect(refusal({ places: 3, values: { merge: { findings: '1' } } })).toBe(message);
			expect(refusal({ places: 3, values: { merge: 1 } })).toBe(message);
			expect(refusal({ places: 3, values: {} })).toBe(message);
			expect(refusal({ places: 3 })).toBe(message);
			expect(refusal(7)).toBe(message);
			expect(readSurvey(text({ format: 2, variants: [] }), 'csharp').refused).toBe('The settings counted in this file are not a list of keys.');
		});
	});

	it('refuses text that is not a JSON object', () => {
		expect(readSurvey('not json', 'csharp').refused).toBe('This file is not JSON, so it is not a stanza-survey.json.');
		expect(readSurvey('[1]', 'csharp').refused).toBe('This file holds no JSON object, so it is not a stanza-survey.json.');
		expect(readSurvey('null', 'csharp').refused).toBe('This file holds no JSON object, so it is not a stanza-survey.json.');
	});

	it('refuses counts that are not whole numbers, and names the rule', () => {
		expect(readSurvey(text({ files: -1 }), 'csharp').refused).toBe('The counts of files and lines in this file are not whole numbers.');

		expect(readSurvey(text({ rules: { ZA0001: { findings: 1.5 } } }), 'csharp').refused).toBe(
			'The counts of ZA0001 in this file are not whole numbers.',
		);

		expect(readSurvey(text({ rules: { ZA0001: { findings: 1, followed: '2' } } }), 'csharp').refused).toBe(
			'The counts of ZA0001 in this file are not whole numbers.',
		);

		expect(readSurvey(text({ rules: [] }), 'csharp').refused).toBe('This file has no rules to read.');
		expect(readSurvey(text({ lineLengths: { bucket: 0, counts: [], over: 0 } }), 'csharp').refused).toContain('line lengths');
		expect(readSurvey(text({ lineLengths: { bucket: 10, counts: [1, 'x'], over: 0 } }), 'csharp').refused).toContain('line lengths');
	});

	it('keeps five receivers at most and drops an entry that is no receiver', () => {
		const receivers = [...'abcdefg'].map((name, index) => ({ name, calls: 10 - index }));
		const read = readSurvey(text({ receivers: [{ name: 'x' }, 7, ...receivers] }), 'csharp');

		expect(read.survey?.receivers.map((receiver) => receiver.name)).toEqual(['a', 'b', 'c', 'd', 'e']);
	});

	it('ignores keys it does not know, and never decides from the generator or the version', () => {
		const read = readSurvey(text({ generator: 7, analyzersVersion: null, later: { anything: true } }), 'csharp');
		expect(read.refused).toBeNull();
	});

	it('takes a file with no receivers as one with none', () => {
		const { receivers: _receivers, ...without } = JSON.parse(sampleText) as Record<string, unknown>;
		expect(readSurvey(JSON.stringify(without), 'csharp').survey?.receivers).toEqual([]);
	});

	it('refuses a file larger than a survey can be', () => {
		expect(sizeRefusalOf(maxSurveyLength)).toBeNull();
		expect(sizeRefusalOf(maxSurveyLength + 1)).toBe('The file is larger than 1024 KB, which is more than a survey holds.');
	});
});

describe('a pair', () => {
	const pairs = [{ first: 'ZA0001', second: 'ZA0002', defaultHalf: 'ZA0001', ownerWhenBothEnabled: 'ZA0001' }];
	const halves = catalog([rule('ZA0001'), rule('ZA0002', { onByDefault: false })], [], pairs);

	// The findings of one half are the places that follow the other half, so the first half's share is the second half's findings.
	const share = (first: number, second: number, threshold: number) =>
		propose(halves, surveyOf({ ZA0001: { findings: first }, ZA0002: { findings: second } }), threshold).pairs[0]!;

	it('gives each half the share of places that follow it, from the findings of the other half', () => {
		const row = share(5, 95, 95);

		expect(row.places).toBe(100);
		expect(row.first.share).toBe(95);
		expect(row.second.share).toBe(5);
	});

	it('takes the half that reaches the threshold, and counts a share that equals it', () => {
		expect(share(5, 95, 95).result).toBe('first');
		expect(share(95, 5, 95).result).toBe('second');
		expect(share(6, 94, 95).result).toBe('mixed');
		expect(share(5, 95, 96).result).toBe('mixed');
		expect(share(5, 95, 90).result).toBe('first');
	});

	it('is mixed when neither half reaches the threshold, and then wants both halves off', () => {
		const proposal = propose(halves, surveyOf({ ZA0001: { findings: 40 }, ZA0002: { findings: 60 } }), 95);

		expect(proposal.pairs[0]!.result).toBe('mixed');

		// Both halves off is what the none level gives, so no override is needed.
		expect(proposal.level).toBe('none');
		expect(proposal.overrides).toEqual([]);
	});

	it('has no result for a pair with no places, which is left to the level', () => {
		const proposal = propose(halves, surveyOf({ ZA0001: { findings: 0 }, ZA0002: { findings: 0 } }), 95);

		expect(proposal.pairs[0]!.result).toBe('none');
		expect(proposal.overrides).toEqual([]);
		expect(proposal.summary).toBe('None, no overrides');
	});

	it('is left out when the file lists only one of its halves, or neither', () => {
		expect(propose(halves, surveyOf({ ZA0001: { findings: 5 } }), 95).pairs).toEqual([]);
		expect(propose(halves, surveyOf({}), 95).pairs).toEqual([]);
	});

	it('is not a single rule, even when the file gives its halves followed counts', () => {
		const proposal = propose(halves, surveyOf({ ZA0001: { findings: 5, followed: 95 }, ZA0002: { findings: 95, followed: 5 } }), 95);

		expect(proposal.singles).toEqual([]);
		expect(proposal.pairs).toHaveLength(1);
	});
});

describe('a single rule', () => {
	const rules = catalog([rule('ZA0001'), rule('ZA0002', { onByDefault: false })], []);

	const row = (findings: number, followed: number, threshold = 95) =>
		propose(rules, surveyOf({ ZA0001: { findings, followed } }), threshold).singles[0]!;

	it('has the share of its places that already follow it, and is on from the threshold', () => {
		expect(row(5, 95).share).toBe(95);
		expect(row(5, 95).places).toBe(100);
		expect(row(5, 95).result).toBe('on');
		expect(row(6, 94).result).toBe('off');
		expect(row(5, 95, 96).result).toBe('off');
	});

	it('is never taken for having few findings', () => {
		expect(row(1, 0).result).toBe('off');
		expect(row(0, 50).result).toBe('on');
	});

	it('has no result with no places, and the level decides', () => {
		const proposal = propose(rules, surveyOf({ ZA0001: { findings: 0, followed: 0 } }), 95);

		expect(proposal.singles[0]).toMatchObject({ places: 0, result: 'none', override: false });
		expect(proposal.overrides).toEqual([]);
	});

	it('is left to the level when the file does not survey it, or counts no places that follow it', () => {
		const proposal = propose(rules, surveyOf({ ZA0001: { findings: 12 }, ZA0099: { findings: 3, followed: 3 } }), 95);

		expect(proposal.singles).toEqual([]);
		expect(proposal.overrides).toEqual([]);
	});

	it('counts the rules no row lists as left to the level', () => {
		expect(propose(rules, surveyOf({ ZA0001: { findings: 1, followed: 9 } }), 95).uncounted).toBe(1);
		expect(propose(rules, surveyOf({}), 95).uncounted).toBe(2);
	});
});

describe('the level', () => {
	const rules = catalog([rule('ZA0001'), rule('ZA0002'), rule('ZA0003', { onByDefault: false }), rule('ZA0004', { onByDefault: false })], []);

	it('is the one that needs the fewest overrides, with the levels it holds read from the rules of the catalog', () => {
		// ZA0001 and ZA0002 are recommended, ZA0003 and ZA0004 are stanza: wanting the first two on and the others off is exactly the Recommended level.
		const proposal = propose(
			rules,

			surveyOf({
				ZA0001: { findings: 0, followed: 10 },
				ZA0002: { findings: 0, followed: 10 },
				ZA0003: { findings: 10, followed: 0 },
				ZA0004: { findings: 10, followed: 0 },
			}),

			95,
		);

		expect(proposal.levels).toEqual([
			{ level: 'none', overrides: 2 },
			{ level: 'minimal', overrides: 2 },
			{ level: 'recommended', overrides: 0 },
			{ level: 'stanza', overrides: 2 },
		]);

		expect(proposal.level).toBe('recommended');
		expect(proposal.summary).toBe('Recommended, no overrides');
	});

	it('goes to the lower level when two need as many overrides', () => {
		// Recommended and Stanza both enable ZA0001, so neither needs an override, and the lower one wins.
		const proposal = propose(rules, surveyOf({ ZA0001: { findings: 0, followed: 10 } }), 95);

		expect(proposal.levels.map((entry) => entry.overrides)).toEqual([1, 1, 0, 0]);
		expect(proposal.level).toBe('recommended');
	});

	it('goes to the lowest level when nothing is counted', () => {
		const proposal = propose(rules, surveyOf({}), 95);

		expect(proposal.level).toBe('none');
		expect(proposal.overrides).toEqual([]);
	});

	it('lists the overrides in the order of their IDs, each on or off against the level', () => {
		const proposal = propose(
			rules,

			surveyOf({
				ZA0004: { findings: 0, followed: 10 },
				ZA0001: { findings: 10, followed: 0 },
				ZA0003: { findings: 0, followed: 10 },
				ZA0002: { findings: 10, followed: 0 },
			}),

			95,
		);

		// Stanza needs two overrides and so does none, and a tie goes to the lower level.
		expect(proposal.level).toBe('none');

		expect(proposal.overrides).toEqual([
			{ id: 'ZA0003', on: true },
			{ id: 'ZA0004', on: true },
		]);

		expect(proposal.singles.map((single) => [single.id, single.override])).toEqual([
			['ZA0001', false],
			['ZA0002', false],
			['ZA0003', true],
			['ZA0004', true],
		]);
	});

	it('marks a pair as an override when either half differs from the level, and sets both halves', () => {
		const pair = [{ first: 'ZA0001', second: 'ZA0003', defaultHalf: 'ZA0001', ownerWhenBothEnabled: 'ZA0001' }];
		const recommended = [rule('ZA0001'), rule('ZA0003', { onByDefault: false, level: 'opt-in' }), rule('ZA0005'), rule('ZA0006')];

		const proposal = propose(
			catalog(recommended, [], pair),
			surveyOf({ ZA0001: { findings: 95 }, ZA0003: { findings: 5 }, ZA0005: { findings: 0, followed: 10 }, ZA0006: { findings: 0, followed: 10 } }),
			95,
		);

		// The second half is taken, but the Recommended level enables the first, so both halves are set.
		expect(proposal.level).toBe('recommended');
		expect(proposal.pairs[0]).toMatchObject({ result: 'second', override: true });

		expect(proposal.overrides).toEqual([
			{ id: 'ZA0001', on: false },
			{ id: 'ZA0003', on: true },
		]);
	});
});

describe('the options of the data', () => {
	it('puts the 99th percentile in the bucket it falls in and rounds it up to the next 10', () => {
		// 1000 lines: 990 up to column 119, so the percentile is the last column of the bucket from 110 to 119.
		expect(lineLimitOf({ bucket: 10, counts: [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 990, 10], over: 0 })).toEqual({ p99: 119, limit: 120 });
		expect(lineLimitOf({ bucket: 10, counts: [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 989, 11], over: 0 })).toEqual({ p99: 129, limit: 130 });
		expect(lineLimitOf({ bucket: 10, counts: [500, 500], over: 0 })).toEqual({ p99: 19, limit: 20 });
		expect(lineLimitOf({ bucket: 5, counts: [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 990, 10], over: 0 })).toEqual({ p99: 64, limit: 70 });
	});

	it('proposes no limit when the percentile is past the buckets, or no line was counted', () => {
		expect(lineLimitOf({ bucket: 10, counts: [980, 0], over: 20 })).toBeNull();
		expect(lineLimitOf({ bucket: 10, counts: [0, 0], over: 0 })).toBeNull();
		expect(lineLimitOf({ bucket: 10, counts: [], over: 0 })).toBeNull();
	});

	it('writes stanza_max_line_length from the sample file, and none when the percentile is past the buckets', () => {
		const proposal = propose(realCatalog, sampleSurvey(), 95);

		expect(proposal.lineLimit).toEqual({ p99: 129, limit: 130 });
		expect(proposal.config.options.stanza_max_line_length).toBe('130');

		const past = propose(realCatalog, sampleSurvey(), 95);
		const survey = { ...sampleSurvey(), lineLengths: { bucket: 10, counts: [980], over: 20 } };

		expect(past.config.options.stanza_max_line_length).toBe('130');
		expect(propose(realCatalog, survey, 95).config.options.stanza_max_line_length).toBeUndefined();
	});

	it('takes the three most-called receivers, whatever order the file lists them in', () => {
		const survey = surveyOf(
			{},

			{
				receivers: [
					{ name: 'a', calls: 5 },
					{ name: 'b', calls: 50 },
					{ name: 'c', calls: 20 },
					{ name: 'd', calls: 30 },
				],
			},
		);

		const roots = propose(realCatalog, survey, 95).roots;

		expect(roots?.top.map((receiver) => receiver.name)).toEqual(['b', 'd', 'c']);
		expect(roots?.value).toBe('b, d, c');
	});

	it('leaves a receiver out that the key could not hold', () => {
		const survey = surveyOf(
			{},

			{
				receivers: [
					{ name: 'a,b', calls: 50 },
					{ name: 'x:y', calls: 40 },
					{ name: 'db', calls: 30 },
				],
			},
		);

		expect(propose(realCatalog, survey, 95).roots?.value).toBe('db');
	});

	it.each(['None', 'none', 'unset', 'UnSeT'])('keeps the lone receiver %s through the address and output', (name) => {
		const survey = { ...sampleSurvey(), receivers: [{ name, calls: 202 }] };
		const { config } = propose(realCatalog, survey, 80);

		const hash = encodeHash(realCatalog, { config, selection: null }, csharp);
		const restored = decodeHash(realCatalog, `#${hash}`, csharp);

		expect(config.options.stanza_receiver_roots).toBe(`${name},`);
		expect(restored.config.options.stanza_receiver_roots).toBe(`${name},`);
		expect(generateEditorConfig(realCatalog, restored.config)).toContain(`stanza_receiver_roots = ${name},`);
	});

	it('keeps reserved names as written among other receivers', () => {
		const receivers = [
			{ name: 'None', calls: 202 },
			{ name: 'unset', calls: 100 },
		];

		const { config } = propose(realCatalog, { ...sampleSurvey(), receivers }, 80);

		expect(config.options.stanza_receiver_roots).toBe('None, unset');
	});

	it('writes stanza_receiver_roots only while a rule that reads it is on, with the readers from the catalog', () => {
		const survey = sampleSurvey();
		const at95 = propose(realCatalog, survey, 95);
		const at80 = propose(realCatalog, survey, 80);

		// ZA0004 is the one reader the sample puts below 95% and above 80%.
		expect(at95.roots).toMatchObject({
			value: 'db, logger, builder',
			written: false,
			readers: ['ZA0004', 'ZA0006', 'ZA0010', 'ZA0052', 'ZA0055', 'ZA0064'],
		});

		expect(at95.config.options.stanza_receiver_roots).toBeUndefined();
		expect(generateEditorConfig(realCatalog, at95.config)).not.toContain('stanza_receiver_roots');

		expect(at80.roots?.written).toBe(true);
		expect(at80.config.options.stanza_receiver_roots).toBe('db, logger, builder');
		expect(generateEditorConfig(realCatalog, at80.config)).toContain('stanza_receiver_roots = db, logger, builder');

		expect(
			effectiveState(
				realCatalog.rules.find((entry) => entry.id === 'ZA0004')!,
				at80.config,
			),
		).toBe('suggestion');
	});

	it('writes nothing for an option that the catalog lacks, and for a survey with no receivers', () => {
		const bare = catalog([rule('ZA0001')], []);

		const withKeys = catalog(
			[rule('ZA0001')],
			[option('stanza_max_line_length'), option('stanza_receiver_roots', { kind: 'list', defaultValue: 'none' })],
		);

		const survey = surveyOf({ ZA0001: { findings: 0, followed: 10 } });

		expect(propose(bare, survey, 95).roots).toBeNull();
		expect(propose(bare, survey, 95).config.options).toEqual({});
		expect(propose(withKeys, survey, 95).roots?.value).toBeNull();
		expect(propose(withKeys, survey, 95).config.options).toEqual({ stanza_max_line_length: '20' });
	});
});

describe('the proposal of the sample file', () => {
	const proposal = propose(realCatalog, sampleSurvey(), 95);

	it('is Minimal plus fourteen overrides at 95%, which are the rules the check screen shows', () => {
		expect(proposal.level).toBe('minimal');
		expect(proposal.summary).toBe('Minimal plus 14 overrides');

		expect(proposal.overrides).toEqual([
			{ id: 'ZA0001', on: true },
			{ id: 'ZA0017', on: true },
			{ id: 'ZA0019', on: true },
			{ id: 'ZA0102', on: true },
			{ id: 'ZA0111', on: true },
			{ id: 'ZA0132', on: true },
			{ id: 'ZA0152', on: true },
			{ id: 'ZA0162', on: true },
			{ id: 'ZA0172', on: true },
			{ id: 'ZA0301', on: true },
			{ id: 'ZA0305', on: true },
			{ id: 'ZA0306', on: true },
			{ id: 'ZA0651', on: true },
			{ id: 'ZA0951', on: true },
		]);
	});

	it('counts the overrides each level would need', () => {
		expect(proposal.levels.map((entry) => [entry.level, entry.overrides])).toEqual([
			['none', 17],
			['minimal', 14],
			['recommended', 14],
			['stanza', 17],
		]);
	});

	it('lists every pair and single rule the file surveys, and counts the rest', () => {
		expect(proposal.pairs).toHaveLength(13);
		expect(proposal.singles).toHaveLength(14);
		expect(proposal.uncounted).toBe(realCatalog.rules.length - 13 * 2 - 14);
		expect(proposal.singles.find((single) => single.id === 'ZA0007')).toMatchObject({ result: 'none', places: 0 });
	});

	it('gives the form each override as a changed rule, and each option it writes as a changed option', () => {
		expect(proposal.config.level).toBe('minimal');
		expect(proposal.config.severity).toBe('suggestion');
		expect(proposal.config.formatter).toBe('stanza-format');
		expect(changedCount(realCatalog, proposal.config)).toBe(proposal.overrides.length + Object.keys(proposal.config.options).length);
	});

	it('writes the same text for the form as the proposal screen shows', () => {
		expect(generateEditorConfig(realCatalog, proposal.config)).toBe(
			[
				'[*.cs]',
				'dotnet_diagnostic.ZA0001.severity = suggestion',
				'dotnet_diagnostic.ZA0017.severity = suggestion',
				'dotnet_diagnostic.ZA0019.severity = suggestion',
				'dotnet_diagnostic.ZA0102.severity = suggestion',
				'dotnet_diagnostic.ZA0111.severity = suggestion',
				'dotnet_diagnostic.ZA0132.severity = suggestion',
				'dotnet_diagnostic.ZA0152.severity = suggestion',
				'dotnet_diagnostic.ZA0162.severity = suggestion',
				'dotnet_diagnostic.ZA0172.severity = suggestion',
				'dotnet_diagnostic.ZA0951.severity = suggestion',
				'dotnet_diagnostic.ZA0301.severity = suggestion',
				'dotnet_diagnostic.ZA0305.severity = suggestion',
				'dotnet_diagnostic.ZA0306.severity = suggestion',
				'dotnet_diagnostic.ZA0651.severity = suggestion',
				'',
				'stanza_max_line_length = 130',
				'',
			].join('\n'),
		);
	});

	it('fills the form so that each override differs from the level it names, whatever the threshold', () => {
		for (const threshold of [80, 85, 90, 95, 99, 100]) {
			const result = propose(realCatalog, sampleSurvey(), threshold);
			const options = Object.keys(result.config.options).length;

			expect(changedCount(realCatalog, result.config)).toBe(result.overrides.length + options);
		}
	});

	it('moves to the lower levels as the threshold rises', () => {
		const levelAt = (threshold: number) => propose(realCatalog, sampleSurvey(), threshold).level;

		expect([80, 90, 95].map(levelAt)).toEqual(['stanza', 'recommended', 'minimal']);
		expect(levelAt(99)).toBe('minimal');
		expect(levelAt(100)).toBe('none');
	});
});

describe('what the file holds', () => {
	it('totals the pairs, the single rules and the receivers it counted', () => {
		const totals = totalsOf(realCatalog, sampleSurvey());

		expect(totals.pairs).toBe(13);
		expect(totals.singles).toBe(14);
		expect(totals.receivers).toBe(5);
		expect(totals.calls).toBe(4961);
		expect(totals.pairPlaces).toBeGreaterThan(15000);
		expect(totals.singlePlaces).toBeGreaterThan(50000);
	});
});

describe('a share as the screens show it', () => {
	it('is cut to one place, so a share below the threshold never reads as the threshold', () => {
		expect(formatShare(94.96)).toBe('94.9%');
		expect(formatShare(94.999)).toBe('94.9%');
		expect(formatShare(95)).toBe('95.0%');
		expect(formatShare(100)).toBe('100.0%');
		expect(formatShare(0)).toBe('0.0%');
	});

	it('keeps a share that division left a hair under a tenth', () => {
		expect(formatShare((57 / 100) * 100)).toBe('57.0%');
		expect(formatShare((29 / 100) * 100)).toBe('29.0%');
		expect(formatShare((1 / 3) * 100)).toBe('33.3%');
	});
});

describe('the command that checks a proposal', () => {
	const picks = (level: 'none' | 'minimal' | 'recommended' | 'stanza', formatter: 'stanza-format' | 'csharpier' = 'stanza-format') => ({
		level,
		formatter,
		severity: 'suggestion' as const,
	});

	const base = 'pwsh survey.ps1 -Check -Proposal stanza-proposal.editorconfig';

	it('names the level and the formatter even at the defaults, so a project that sets its own is not checked at that', () => {
		expect(generatePropertyGroup(picks('recommended'))).toBe('');
		expect(checkCommand(picks('recommended'))).toBe(`${base} -Level recommended -Formatter stanza-format`);
	});

	it('names every level, with the value the MSBuild group writes', () => {
		for (const level of ['none', 'minimal', 'recommended', 'stanza'] as const) {
			expect(checkCommand(picks(level))).toBe(`${base} -Level ${level} -Formatter stanza-format`);
		}

		for (const level of ['none', 'minimal', 'stanza'] as const) {
			expect(generatePropertyGroup(picks(level))).toContain(`<StanzaLevel>${level}</StanzaLevel>`);
		}
	});

	it('names the formatter after the level', () => {
		expect(checkCommand(picks('stanza', 'csharpier'))).toBe(`${base} -Level stanza -Formatter csharpier`);
		expect(checkCommand(picks('recommended', 'csharpier'))).toBe(`${base} -Level recommended -Formatter csharpier`);
	});

	it('is built from the same properties as the MSBuild group, which the group and the command read together', () => {
		const stanza = picks('stanza', 'csharpier');

		expect(changedProperties(stanza)).toEqual([
			{ name: 'StanzaLevel', value: 'stanza' },
			{ name: 'StanzaFormatter', value: 'csharpier' },
		]);

		expect(generatePropertyGroup(stanza)).toBe(
			'<PropertyGroup>\n\t<StanzaLevel>stanza</StanzaLevel>\n\t<StanzaFormatter>csharpier</StanzaFormatter>\n</PropertyGroup>',
		);
	});

	it('follows the proposal of the sample file', () => {
		expect(checkCommand(propose(realCatalog, sampleSurvey(), 95).config)).toBe(`${base} -Level minimal -Formatter stanza-format`);
		expect(checkCommand(propose(realCatalog, sampleSurvey(), 99).config)).toBe(`${base} -Level minimal -Formatter stanza-format`);
	});
});

describe('the value of a setting that picks a variant', () => {
	const shapes = option('stanza_declaration_shapes', { kind: 'enum', choices: ['merge', 'split'], defaultValue: 'merge', rules: ['ZA0301'] });

	const part = option('stanza_multi_line_member_part', {
		kind: 'enum',
		choices: ['either', 'body', 'signature', 'both'],
		defaultValue: 'either',
		rules: ['ZA0301'],
	});

	const withKeys = catalog([rule('ZA0301')], [shapes, part]);

	// The rule is followed everywhere, so the level that needs no override holds it and the readers of both keys are on.
	const rules = { ZA0301: { findings: 0, followed: 10 } };
	const survey = (variants: Survey['variants']): Survey => surveyOf(rules, { variants });

	// A number is the findings of a value and no counts of its rules, which a file may leave out.
	const counts = (places: number, values: Record<string, number | VariantValue>) => ({
		places,

		values: Object.fromEntries(
			Object.entries(values).map(([value, found]) => [value, typeof found === 'number' ? { findings: found, rules: {} } : found]),
		),
	});

	const key = 'stanza_multi_line_member_part';

	const row = (variants: Survey['variants'], name: string, threshold = 95) =>
		propose(withKeys, survey(variants), threshold).variants.find((entry) => entry.key === name)!;

	it('takes a value other than the default that the code follows, and writes it', () => {
		const proposal = propose(withKeys, survey({ stanza_declaration_shapes: counts(10, { merge: 10, split: 0 }) }), 95);

		expect(proposal.variants).toHaveLength(1);

		expect(proposal.variants[0]).toMatchObject({
			key: 'stanza_declaration_shapes',
			places: 10,
			defaultValue: 'merge',
			result: 'value',
			value: 'split',
			readers: ['ZA0301'],
			written: true,
		});

		expect(proposal.variants[0]!.values).toEqual([
			{ value: 'merge', share: 0 },
			{ value: 'split', share: 100 },
		]);

		expect(proposal.config.options.stanza_declaration_shapes).toBe('split');
		expect(generateEditorConfig(withKeys, proposal.config)).toContain('stanza_declaration_shapes = split');
	});

	it('takes the value with the fewest findings among those that reach the threshold', () => {
		const found = row({ [key]: counts(100, { either: 5, body: 1, signature: 3, both: 0 }) }, key);

		expect(found.result).toBe('value');
		expect(found.value).toBe('both');
		expect(found.values.map((entry) => entry.value)).toEqual(['either', 'body', 'signature', 'both']);
	});

	it('breaks a tie towards the default, and between the others towards the one the file lists first', () => {
		expect(row({ [key]: counts(100, { either: 0, body: 0, signature: 0, both: 0 }) }, key).value).toBe('either');
		expect(row({ [key]: counts(100, { either: 40, body: 0, signature: 0, both: 0 }) }, key).value).toBe('body');
		expect(row({ [key]: counts(100, { either: 40, body: 9, signature: 2, both: 2 }) }, key, 80).value).toBe('signature');
	});

	it('takes the default when the code follows it and writes nothing', () => {
		const proposal = propose(withKeys, survey({ stanza_declaration_shapes: counts(10, { merge: 0, split: 10 }) }), 95);

		expect(proposal.variants[0]).toMatchObject({ result: 'value', value: 'merge', written: false });
		expect(proposal.config.options.stanza_declaration_shapes).toBeUndefined();
	});

	it('leaves a setting the code follows no value of at its default, and follows the threshold', () => {
		const variants = { [key]: counts(100, { either: 30, body: 20, signature: 90, both: 85 }) };

		expect(row(variants, key, 95)).toMatchObject({ result: 'mixed', value: null, written: false });
		expect(propose(withKeys, survey(variants), 95).config.options[key]).toBeUndefined();

		// At 80 only the value with 20 findings is followed.
		expect(row(variants, key, 80)).toMatchObject({ result: 'value', value: 'body', written: true });
		expect(row(variants, key, 100)).toMatchObject({ result: 'mixed', value: null });
	});

	it('leaves a setting with no places at its default', () => {
		const found = row({ stanza_declaration_shapes: counts(0, { merge: 0, split: 0 }) }, 'stanza_declaration_shapes');

		expect(found).toMatchObject({ result: 'none', value: null, written: false });
		expect(found.values.map((entry) => entry.share)).toEqual([0, 0]);
	});

	it('writes no value while no rule that reads the key is on, and says which rules read it', () => {
		const proposal = propose(withKeys, surveyOf({}, { variants: { stanza_declaration_shapes: counts(10, { merge: 10, split: 0 }) } }), 95);

		expect(proposal.variants[0]).toMatchObject({ result: 'value', value: 'split', readers: ['ZA0301'], written: false });
		expect(proposal.config.options).toEqual({});
	});

	it('leaves out a key the catalog lacks, a key that is no choice, and a key with too few of its values or no default', () => {
		const proposal = propose(
			withKeys,

			survey({
				stanza_unknown_key: counts(10, { a: 0, b: 10 }),
				stanza_max_line_length: counts(10, { a: 0, b: 10 }),
				stanza_declaration_shapes: counts(10, { merge: 10, other: 0 }),
				[key]: counts(10, { body: 0, both: 10 }),
			}),

			95,
		);

		expect(proposal.variants).toEqual([]);
	});

	it('keeps a value the page offers and drops one it does not, so a newer file still reads', () => {
		const found = row({ stanza_declaration_shapes: counts(10, { merge: 10, split: 0, later: 0 }) }, 'stanza_declaration_shapes');

		expect(found.values.map((entry) => entry.value)).toEqual(['merge', 'split']);
		expect(found.value).toBe('split');
	});

	it('proposes no value for a file of format 1, and counts the settings of a file of format 2 in what it holds', () => {
		expect(propose(realCatalog, sampleSurvey(), 95).variants).toEqual([]);

		const counted = totalsOf(
			withKeys,
			survey({ stanza_declaration_shapes: counts(10, { merge: 10, split: 0 }), [key]: counts(4, { either: 0, body: 0 }) }),
		);

		expect(counted).toMatchObject({ variants: 2, variantPlaces: 14 });
		expect(totalsOf(realCatalog, sampleSurvey())).toMatchObject({ variants: 0, variantPlaces: 0 });
	});

	// The counts of these rules are the ones the survey script writes: ZA0001 reports followed places, and ZA0016 and ZA0401 report findings only.
	it('writes the value the code follows of the keys of the real catalog, with the counts the survey script writes', () => {
		const real = propose(
			realCatalog,

			surveyOf(
				{ ZA0001: { findings: 0, followed: 10 }, ZA0016: { findings: 8 }, ZA0401: { findings: 8 } },

				{
					variants: {
						stanza_commented_sibling_scope: counts(8, {
							all: { findings: 8, rules: { ZA0016: { findings: 8 }, ZA0133: { findings: 0 } } },
							blocks: { findings: 0, rules: { ZA0016: { findings: 0 }, ZA0133: { findings: 0 } } },
						}),

						stanza_region_padding: counts(8, {
							padded: { findings: 8, rules: { ZA0401: { findings: 8 }, ZA0404: { findings: 0 } } },
							tight: { findings: 0, rules: { ZA0401: { findings: 0 }, ZA0404: { findings: 0 } } },
						}),
					},
				},
			),

			95,
		);

		expect(real.level).toBe('stanza');

		expect(real.variants.map((entry) => [entry.key, entry.value, entry.written])).toEqual([
			['stanza_commented_sibling_scope', 'blocks', true],
			['stanza_region_padding', 'tight', true],
		]);

		expect(real.config.options).toMatchObject({ stanza_commented_sibling_scope: 'blocks', stanza_region_padding: 'tight' });
		expect(real.variants[0]!.readers).toEqual(['ZA0016', 'ZA0103', 'ZA0113', 'ZA0123', 'ZA0133', 'ZA0143', 'ZA0153', 'ZA0163', 'ZA0173']);
	});

	it('selects the opening base call when only the closing gap is missing', () => {
		const survey = surveyOf(
			{ ZA0001: { findings: 0, followed: 10 }, ZA0013: { findings: 0, followed: 10 }, ZA0014: { findings: 8 } },

			{
				variants: {
					stanza_base_call_gaps: counts(8, {
						both: { findings: 8, rules: { ZA0014: { findings: 8 } } },
						opening: { findings: 0, rules: { ZA0014: { findings: 0 } } },
						closing: { findings: 8, rules: { ZA0014: { findings: 8 } } },
					}),
				},
			},
		);

		expect(propose(realCatalog, survey, 95).config.options).toMatchObject({ stanza_base_call_gaps: 'opening' });

		const recommended = propose(
			realCatalog,

			{
				...survey,
				rules: { ...survey.rules, ZA0019: { findings: 0, followed: 10 }, ZA0007: { findings: 8, followed: 0 }, ZA0001: { findings: 8, followed: 0 } },
			},

			95,
		);

		expect(recommended.level).toBe('recommended');
		expect(recommended.config.options).not.toHaveProperty('stanza_base_call_gaps');
		expect(recommended.variants[0]).toMatchObject({ readers: ['ZA0014'], written: false });
	});

	it('judges the rules by the counts under the value taken, so code that follows a value other than the default is not mixed', () => {
		// A rule that reports followed places has them in the file under each value. Here the code has a region with no padding inside in every one of ten places,
		// which `padded` finds twice a region and `tight` follows: under the default the rule would read as followed in half its places and off.
		const padding = counts(20, {
			padded: { findings: 20, rules: { ZA0401: { findings: 20, followed: 20 } } },
			tight: { findings: 0, rules: { ZA0401: { findings: 0, followed: 40 } } },
		});

		const proposal = propose(realCatalog, surveyOf({ ZA0401: { findings: 20, followed: 20 } }, { variants: { stanza_region_padding: padding } }), 95);

		expect(proposal.singles.find((entry) => entry.id === 'ZA0401')).toMatchObject({ share: 100, places: 40, result: 'on', override: false });
		expect(proposal.overrides.map((entry) => entry.id)).not.toContain('ZA0401');
		expect(proposal.variants[0]).toMatchObject({ key: 'stanza_region_padding', value: 'tight', written: true });
		expect(proposal.config.options.stanza_region_padding).toBe('tight');

		expect(
			effectiveState(
				realCatalog.rules.find((entry) => entry.id === 'ZA0401')!,
				proposal.config,
			),
		).not.toBe('none');

		// With no value taken, the default's counts judge the rule, which reads as half followed and off.
		const mixed = propose(
			realCatalog,
			surveyOf({ ZA0401: { findings: 20, followed: 20 } }, { variants: { stanza_region_padding: counts(20, { padded: 10, tight: 10 }) } }),
			95,
		);

		expect(mixed.singles.find((entry) => entry.id === 'ZA0401')).toMatchObject({ share: 50, result: 'off' });
		expect(mixed.variants[0]).toMatchObject({ result: 'mixed', value: null });
	});

	it('takes the counts of the default when the default is the value, and of the first key whose value is not when keys share a rule', () => {
		const first = option('stanza_declaration_shapes', { kind: 'enum', choices: ['merge', 'split'], defaultValue: 'merge', rules: ['ZA0301'] });
		const second = option('stanza_multi_line_member_part', { kind: 'enum', choices: ['either', 'body'], defaultValue: 'either', rules: ['ZA0301'] });
		const shared = catalog([rule('ZA0301')], [first, second]);

		const ruleAt = (followed: number) => ({ ZA0301: { findings: 0, followed } });
		const baseline = { ZA0301: { findings: 5, followed: 5 } };

		const variants: Survey['variants'] = {
			stanza_declaration_shapes: counts(10, {
				merge: { findings: 10, rules: { ZA0301: { findings: 5, followed: 5 } } },
				split: { findings: 0, rules: ruleAt(30) },
			}),

			stanza_multi_line_member_part: counts(10, {
				either: { findings: 10, rules: { ZA0301: { findings: 5, followed: 5 } } },
				body: { findings: 0, rules: ruleAt(60) },
			}),
		};

		// Both keys take their second value, and the rule takes the counts of the first key in the file: 30 followed in 30 places.
		const both = propose(shared, surveyOf(baseline, { variants }), 95);

		expect(both.singles[0]).toMatchObject({ id: 'ZA0301', places: 30, share: 100, result: 'on' });

		// The default is the value of the first key, so the second key's counts apply.
		const second2 = propose(
			shared,
			surveyOf(baseline, { variants: { ...variants, stanza_declaration_shapes: counts(10, { merge: 0, split: 10 }) } }),
			95,
		);

		expect(second2.variants[0]).toMatchObject({ value: 'merge', written: false });
		expect(second2.singles[0]).toMatchObject({ places: 60, share: 100, result: 'on' });

		// A value that is the default changes nothing: the rule is judged by the counts of the file.
		const none = propose(shared, surveyOf(baseline, { variants: { stanza_declaration_shapes: counts(10, { merge: 0, split: 10 }) } }), 100);

		expect(none.singles[0]).toMatchObject({ places: 10, share: 50, result: 'off' });
	});

	it('leaves the counts of the file alone for a value whose file holds no counts of the rules', () => {
		const bare = catalog(
			[rule('ZA0301')],
			[option('stanza_declaration_shapes', { kind: 'enum', choices: ['merge', 'split'], defaultValue: 'merge', rules: ['ZA0301'] })],
		);

		const proposal = propose(
			bare,
			surveyOf({ ZA0301: { findings: 5, followed: 5 } }, { variants: { stanza_declaration_shapes: counts(10, { merge: 10, split: 0 }) } }),
			95,
		);

		expect(proposal.variants[0]).toMatchObject({ value: 'split' });
		expect(proposal.singles[0]).toMatchObject({ places: 10, share: 50, result: 'off' });
	});
});
