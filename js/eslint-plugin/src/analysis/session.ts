import type { TSESLint, TSESTree } from '@typescript-eslint/utils';

import { carriesGroupFix } from '../createGroupFix.ts';

import { readSeedBuilder, readValueReferences } from './bindings.ts';
import { readDecoratorRemovals, type BlankRemoval } from './blankRemovals.ts';
import type { Claimant, ClaimSource, Order, OwnedGap, Reading, RemovalContext, SectionReading } from './claimTypes.ts';
import { readRuns } from './classify.ts';
import { ContainerClaims } from './containerClaims.ts';
import { collectContainers, type KeptJsdoc } from './containers.ts';
import { readDependentBindingGroups } from './dependentBindings.ts';
import { readSharedSettings, type Environment } from './environment.ts';
import { readOncePerContainer } from './memo.ts';
import { readReceiverGroups } from './receivers.ts';
import {
	readBlankLineEdits,
	readEmptyRuns,
	readPaddingRemovals,
	readRegionNeighbors,
	readRegions,
	readRemoval,
	readSuppressionEdits,
	readSuppressions,
	type BlankLineEdit,
	type EmptyRun,
	type Regions,
} from './regions.ts';
import {
	addOrder,
	declaratorRuleNames,
	jsdocRuleName,
	keepOrder,
	listRuleNames,
	pairRuleName,
	removeOrder,
	type RemoveRuleName,
	type RuleName,
} from './ruleNames.ts';
import { readSilencing, type Silencing } from './silencing.ts';
import { holdsTwoSingleLineUnits } from './twoUnits.ts';
import type { Container, Gap, Unit } from './types.ts';

type SourceCode = Readonly<TSESLint.SourceCode>;

/** Every rule of one lint run of a file registers here, so the rules share one map of gap owners. */
class Session {
	private readonly claimants = new Map<RuleName, Claimant>();
	private readonly ruleIds = new Map<RuleName, string>();
	private readonly sharedSettings: ReturnType<typeof readSharedSettings>;

	private owned: Map<RuleName, OwnedGap[]> | undefined;
	private decoratorRemovals: readonly BlankRemoval[] | undefined;
	private silencing: Silencing | undefined;
	private removedMarkers: ReadonlySet<TSESTree.Comment> | undefined;
	private removedLines: ReadonlySet<number> | undefined;
	private unpaddedLines: ReadonlySet<number> | undefined;
	private unpaddedRanges: readonly (readonly [number, number])[] | undefined;
	private regionEdits: readonly BlankLineEdit[] | undefined;
	private suppressionEdits: readonly BlankLineEdit[] | undefined;

	private readonly silencedGaps = new WeakMap<Container, Map<RuleName, ReadonlySet<number>>>();
	private readonly sourceCode: SourceCode;

	public constructor(sourceCode: SourceCode, settings: unknown) {
		this.sourceCode = sourceCode;
		this.sharedSettings = readSharedSettings(settings);
	}

	public getDecoratorRemovals(): readonly BlankRemoval[] {
		return (this.decoratorRemovals ??= readDecoratorRemovals(this.sourceCode));
	}

	/** Tells whether a suppression rule is on, so the rules that read region markers read the suppression comments as markers too. */
	public readsSuppressions(): boolean {
		return this.claimants.has('separate-suppression-blocks') || this.claimants.has('remove-suppression-block-padding');
	}

	/** Tells whether a directive silences a rule at a position, where a report of that rule would stand. */
	public silences(name: RuleName, position: TSESTree.Position): boolean {
		const ruleId = this.ruleIds.get(name);
		return ruleId !== undefined && this.readSilencing().silences(ruleId, position);
	}

	/** Keeps a silenced report so ESLint counts its directive as used, but never inserts a line under a directive for another rule. */
	public canReportInsertion(name: RuleName, index: number, position: TSESTree.Position): boolean {
		return !this.readSilencing().protectsInsertionAt(index) || this.silences(name, position);
	}

	/** Tells whether the rule is enabled for the file, which a rule that stands outside the owner order asks of the rules it yields to. */
	public isRegistered(name: RuleName): boolean {
		return this.claimants.has(name);
	}

	public register(ruleId: string, claimant: Claimant): void {
		this.ruleIds.set(claimant.name, ruleId);
		this.claimants.set(claimant.name, claimant);
	}

	/** Indexes the edits that meet an empty region so each removal can settle its gap without scanning the other reports. */
	public readRegionJoins() {
		this.owned ??= this.analyze();

		const insertions = new Set<number>();
		const removals = new Set<string>();

		for (const [name, gaps] of this.owned) {
			for (const { gap, next, silencedAt } of gaps) {
				if (gap.blankRange !== undefined) {
					removals.add(gap.blankRange.join(','));
				}

				// ESLint drops an insertion only where a directive covers the report at the unit below.
				if (!gap.isBlank && silencedAt === undefined && !this.silences(name, next.node.loc.start)) {
					insertions.add(gap.insertAt);
				}
			}
		}

		return {
			ownsBlankRange: (range: readonly [number, number]) => removals.has(range.join(',')),
			writesBlankAt: (index: number) => insertions.has(index),
		};
	}

	/**
	 * Reads the blank lines that a rule of the remove or keep order, the pair rule, `remove-empty-regions` or `remove-suppression-block-padding`
	 * removes in its own fix, where no directive silences it, so the collapse rule leaves those lines to that rule.
	 */
	public readOwnedRemovals(): readonly (readonly [number, number])[] {
		this.owned ??= this.analyze();

		const removers = new Set<RuleName>([...removeOrder, ...keepOrder, pairRuleName]);
		const removes = this.readRemoves();

		// An empty region goes with the blank lines around it, whatever text its fix leaves, which holds one blank line at most.
		const regions = removes === undefined ? [] : readEmptyRuns(this.sourceCode, readRegions(this.sourceCode)).filter(removes);
		const seen = new Set<readonly Gap[]>();

		const gaps = [...this.owned].flatMap(([name, owned]) => {
			const ruleId = this.ruleIds.get(name);

			if (!removers.has(name)) {
				return [];
			}

			return owned.flatMap((report) => {
				const { gap, group, next, silencedAt } = report;

				if (
					silencedAt !== undefined ||
					!carriesGroupFix(report) ||
					(ruleId !== undefined && this.readSilencing().silences(ruleId, next.node.loc.start))
				) {
					return [];
				}

				// Several reports may carry the same fix. Only an unsilenced carrier reserves its group's lines.
				if (group !== undefined) {
					if (seen.has(group)) {
						return [];
					}

					seen.add(group);
				}

				return (group ?? [gap]).flatMap((each) => (each.isBlank && each.blankRange !== undefined ? [each.blankRange] : []));
			});
		});

		return [...regions.map((run) => readRemoval(this.sourceCode, run).range), ...this.readUnpaddedRanges(), ...gaps];
	}

	/** Tells whether `keep-jsdoc-block-with-declaration` keeps a JSDoc block with its declaration: it is enabled and no directive silences it there. */
	public keepsJsdoc(comment: TSESTree.Comment): boolean {
		return this.readKeptJsdoc()?.(comment) === true;
	}

	/** Reads the markers that `remove-empty-regions` removes while it is enabled, which a JSDoc block above them documents across. */
	public readSkippedMarkers(): ReadonlySet<TSESTree.Comment> {
		return this.claimants.has('remove-empty-regions') ? this.readRemovedMarkers() : new Set();
	}

	/** Tells whether a directive silences `remove-empty-regions` at a position, where its report stands. */
	public silencesRemoval(position: TSESTree.Position): boolean {
		const ruleId = this.ruleIds.get('remove-empty-regions');
		return ruleId !== undefined && this.readSilencing().silences(ruleId, position);
	}

	/**
	 * Reads the blank lines `separate-region-markers` writes beside the region markers, with the padding the rule reads.
	 * The markers of an empty region are left to the rule that takes the region away, so no fix order changes the text.
	 */
	public readRegionEdits(): readonly BlankLineEdit[] {
		this.regionEdits ??= readBlankLineEdits(
			this.sourceCode,
			readRegions(this.sourceCode),
			this.claimants.get('separate-region-markers')?.regionPadding ?? 'padded',
			this.readRemoves(),

			{
				neighbors: readRegionNeighbors(this.sourceCode),
			},
		);

		return this.regionEdits;
	}

	/** Reads the blank lines `separate-suppression-blocks` writes beside the suppression blocks, where no blank line goes beside a region marker the region rule judges. */
	public readSuppressionEdits(): readonly BlankLineEdit[] {
		this.suppressionEdits ??= readSuppressionEdits(
			this.sourceCode,
			this.sharedSettings.suppressionBlockPadding,
			this.readRemoves(),
			this.claimants.has('separate-region-markers'),
		);

		return this.suppressionEdits;
	}

	public getOwnedGaps(name: RuleName): readonly OwnedGap[] {
		this.owned ??= this.analyze();
		return this.owned.get(name) ?? [];
	}

	private analyze(): Map<RuleName, OwnedGap[]> {
		const reading = this.readReading();
		const owned = new Map<RuleName, OwnedGap[]>();
		const order = this.readOrder(() => true);
		const twoUnitOrder = this.readOrder((name) => this.claimants.get(name)?.judgesTwoUnits === true);
		const includeLists = listRuleNames.some((name) => this.claimants.has(name));
		const includeDeclarators = declaratorRuleNames.some((name) => this.claimants.has(name));
		const isKept = this.readKeptJsdoc();
		const reads = collectContainers(this.sourceCode, includeLists, isKept, this.readSkippedMarkers(), this.readRemovedLines(), includeDeclarators);

		const families: Regions[] = [];
		const written = new Set<number>();

		// A blank line either marker rule writes counts for both families in every container.
		if (this.claimants.has('separate-region-markers')) {
			families.push(readRegions(this.sourceCode));

			for (const edit of this.readRegionEdits()) {
				written.add(edit.line);
			}
		}

		if (this.claimants.has('separate-suppression-blocks')) {
			families.push(readSuppressions(this.sourceCode));

			for (const edit of this.readSuppressionEdits()) {
				if (edit.kept !== true) {
					written.add(edit.line);
				}
			}
		}

		for (const read of reads) {
			const gaps = this.readCutAtClosers(this.readUnpaddedGaps(this.readWithoutEmptyRegions(read)));
			const container = gaps.kind === 'jsx' ? gaps : families.reduce((current, blocks) => this.readFamilyGaps(current, blocks, written), gaps);

			if (!holdsTwoSingleLineUnits(container)) {
				this.ownGaps(container, reading, order, owned);
			} else if (this.claimants.has(pairRuleName)) {
				this.ownPair(container, owned);
				this.ownHeaderGap(container, reading, twoUnitOrder, owned);
			} else {
				this.ownGaps(container, reading, twoUnitOrder, owned);
			}
		}

		return owned;
	}

	/** Reads the JSDoc blocks that lead their declaration, which are all of them while `keep-jsdoc-block-with-declaration` is enabled but where a directive silences it. */
	private readKeptJsdoc(): KeptJsdoc | undefined {
		const ruleId = this.ruleIds.get(jsdocRuleName);

		if (ruleId === undefined) {
			return undefined;
		}

		return (comment) => !this.readSilencing().silences(ruleId, comment.loc.start);
	}

	/**
	 * Reads a gap that holds only empty regions as the gap `remove-empty-regions` leaves, so a keeper claims the blank line it keeps
	 * and one pass of fixes writes the final text.
	 * A gap without a blank line beside the regions stays as it is.
	 */
	private readWithoutEmptyRegions(container: Container): Container {
		if (!this.claimants.has('remove-empty-regions') || container.kind === 'jsx' || readRegions(this.sourceCode).emptyMarkers.size === 0) {
			return container;
		}

		const gaps = container.gaps.map((gap, index): Gap => {
			const previous = container.units[index];
			const next = container.units[index + 1];
			const first = gap.comments[0];
			const last = gap.comments.at(-1);

			if (previous === undefined || next === undefined || first === undefined || last === undefined || gap.isJoined) {
				return gap;
			}

			const removed = this.readRemovedMarkers();

			// A comment that trails the unit above is no part of the run, so the run is read from the comments on lines of their own.
			const own = gap.comments.filter((comment) => comment.loc.start.line > previous.lastLine);
			const removedCount = own.findIndex((comment) => !removed.has(comment));
			const keptFirst = own[removedCount];

			// A run that goes from below a kept comment leaves the comments above it leading the unit below,
			// unless a JSDoc block the keeper holds already leads the unit across the run.
			const lastKept = gap.leadingComments.findLast((comment) => !removed.has(comment));
			const documents = lastKept?.type === 'Block' && lastKept.value.startsWith('*') && this.keepsJsdoc(lastKept);

			if (keptFirst !== undefined && !documents && own.slice(removedCount).some((comment) => removed.has(comment))) {
				return this.readGapWithout(gap, previous, next, this.readRemovedLines());
			}

			// A run that goes leaves the comments below it, so the gap is read as the removal leaves it.
			if (keptFirst !== undefined && removedCount > 0) {
				const firstOwn = own[0] ?? first;
				const lastRemoved = own[removedCount - 1] ?? first;
				const keptStart = this.sourceCode.getIndexFromLoc({ line: keptFirst.loc.start.line, column: 0 });
				const leadingComments = gap.leadingComments.filter((comment) => comment.range[0] >= keptFirst.range[0]);
				const leadLine = leadingComments[0]?.loc.start.line ?? next.firstLine;
				const hasBlank = (from: number, to: number): boolean => this.sourceCode.lines.slice(from, to - 1).some((line) => line.trim() === '');

				return {
					...gap,
					comments: [...gap.comments.filter((comment) => comment.loc.start.line <= previous.lastLine), ...own.slice(removedCount)],
					leadingComments,
					insertAt: Math.max(gap.insertAt, keptStart),

					// Only a blank line beside the run survives its removal; one inside the run goes with it.
					isBlank: hasBlank(previous.lastLine, firstOwn.loc.start.line) || hasBlank(lastRemoved.loc.end.line, leadLine),
				};
			}

			const hasBlankBeside = first.loc.start.line - previous.lastLine >= 2 || next.firstLine - last.loc.end.line >= 2;

			// A gap the removal empties is tight, so a rule that writes a blank line writes it above the unit below.
			if (!hasBlankBeside && first.loc.start.line > previous.lastLine && gap.comments.every((comment) => removed.has(comment))) {
				const insertAt = this.sourceCode.getIndexFromLoc({ line: next.firstLine, column: 0 });
				return { ...gap, leadingComments: [], comments: [], hasComment: false, isBlank: false, insertAt, blankRange: undefined };
			}

			if (!hasBlankBeside || first.loc.start.line <= previous.lastLine) {
				return gap;
			}

			const start = this.sourceCode.getIndexFromLoc({ line: previous.lastLine + 1, column: 0 });
			const end = this.sourceCode.getIndexFromLoc({ line: next.firstLine, column: 0 });

			// A detached comma can mark an empty array slot. Leave the removal to the region rule if any token stands between the units.
			let cursor = start;

			for (const comment of gap.comments) {
				if (!removed.has(comment) || this.sourceCode.text.slice(cursor, comment.range[0]).trim() !== '') {
					return gap;
				}

				cursor = comment.range[1];
			}

			if (this.sourceCode.text.slice(cursor, end).trim() !== '') {
				return gap;
			}

			return { ...gap, leadingComments: [], comments: [], hasComment: false, isBlank: true, insertAt: end, blankRange: [start, end] };
		});

		return { ...container, gaps };
	}

	/**
	 * Reads the comments that lead a unit from below the last closing comment of a suppression block among them, while a suppression rule is on.
	 * The closing comment ends the block above, so a rule that writes a blank line above the comments writes it below the closing comment, outside the block.
	 * The lines of the empty regions `remove-empty-regions` takes away are read as gone.
	 */
	private readCutAtClosers(container: Container): Container {
		if (!this.readsSuppressions() || container.kind === 'jsx') {
			return container;
		}

		const openers = readSuppressions(this.sourceCode).openers;
		const held = readRegions(this.sourceCode).openers;
		const removed = this.readRemovedLines();

		let changed = false;

		const gaps = container.gaps.map((gap, index): Gap => {
			const previous = container.units[index];
			const next = container.units[index + 1];

			// The file header takes its blank line directly below it, above a block that opens below it.
			let closer = gap.leadingComments.findLast((comment) => this.closesAbove(openers.get(comment), previous));

			if (closer === undefined || next === undefined || gap.isJoined) {
				return gap;
			}

			// A closing region marker directly below the closing comment stays with it, whether or not the region rule is on.
			for (const comment of gap.leadingComments.slice(gap.leadingComments.indexOf(closer) + 1)) {
				if (!held.has(comment) || comment.loc.start.line !== closer.loc.end.line + 1) {
					break;
				}

				closer = comment;
			}

			// The markers of an empty region that goes are read as gone, so the comments below them lead the unit.
			const kept = gap.leadingComments.filter((comment) => comment.range[0] > closer.range[0] && !removed.has(comment.loc.start.line));
			const leadLine = kept[0]?.loc.start.line ?? next.firstLine;
			const isBlankAt = (line: string, offset: number): boolean => line.trim() === '' && !removed.has(closer.loc.end.line + 1 + offset);

			changed = true;

			return {
				...gap,
				leadingComments: kept,
				insertAt: this.sourceCode.getIndexFromLoc({ line: leadLine, column: 0 }),
				isBlank: this.sourceCode.lines.slice(closer.loc.end.line, leadLine - 1).some(isBlankAt),
			};
		});

		return changed ? { ...container, gaps } : container;
	}

	/** Tells whether a closing comment ends a block, opened by `opener`, that the comments of a gap are read from below: any block, but below the file header only one that opens above the gap. */
	private closesAbove(opener: TSESTree.Comment | undefined, previous: Unit | undefined): boolean {
		return opener !== undefined && (previous?.isHeader !== true || opener.loc.start.line <= previous.lastLine);
	}

	/**
	 * Reads a gap whose blank line `remove-suppression-block-padding` takes from below an opening comment as the gap the removal leaves.
	 * The comments down to the opening comment then lead the unit below, so a rule that writes a blank line above them
	 * writes it in the same pass as the removal, and the text does not depend on the padding the block had.
	 * The lines of the empty regions `remove-empty-regions` takes away are read as gone too.
	 */
	private readUnpaddedGaps(container: Container): Container {
		const unpadded = this.readUnpaddedLines();

		if (unpadded.size === 0 || container.kind === 'jsx') {
			return container;
		}

		const gaps = container.gaps.map((gap, index): Gap => {
			const previous = container.units[index];
			const next = container.units[index + 1];

			// The file header takes its blank line directly below it, whatever blank line stands inside the block below it.
			if (
				previous === undefined ||
				next === undefined ||
				gap.isJoined ||
				previous.isHeader ||
				gap.leadingComments.length > 0 ||
				!unpadded.has(next.firstLine - 1)
			) {
				return gap;
			}

			const read = this.readGapWithout(gap, previous, next, new Set([...unpadded, ...this.readRemovedLines()]));

			return read.leadingComments.length > 0 ? read : gap;
		});

		return gaps.some((gap, index) => gap !== container.gaps[index]) ? { ...container, gaps } : container;
	}

	/** Reads a gap as it stands once the lines in `skip` are gone: the comments that then lead the unit below, and whether a blank line stands above them. */
	private readGapWithout(gap: Gap, previous: Unit, next: Unit, skip: ReadonlySet<number>): Gap {
		const own = gap.comments.filter((comment) => comment.loc.start.line > previous.lastLine && !skip.has(comment.loc.start.line));
		const lead: TSESTree.Comment[] = [];

		let line = next.firstLine - 1;

		for (let index = own.length - 1; ; index -= 1) {
			while (line > previous.lastLine && skip.has(line)) {
				line -= 1;
			}

			const comment = own[index];

			if (comment?.loc.end.line !== line) {
				break;
			}

			lead.unshift(comment);
			line = comment.loc.start.line - 1;
		}

		return {
			...gap,
			leadingComments: lead,
			isBlank: line > previous.lastLine,
			blankRange: undefined,
			insertAt: this.sourceCode.getIndexFromLoc({ line: lead[0]?.loc.start.line ?? next.firstLine, column: 0 }),
		};
	}

	/**
	 * Reads the gaps of a container beside the markers of one rule, `blocks`, with the lines either marker rule writes.
	 * A closing marker among the leading comments of a region that opens above them puts the blank line above them inside the region,
	 * so any line the rule writes in the gap is the gap's,
	 * and the line the rule writes below an opening marker among them sets the comments above it apart from the unit, so they lead nothing.
	 * In a blank gap the comments below a closing comment of a suppression block lead the unit below, whatever blank line stands inside the block,
	 * and when they end with a paired marker the blank line goes above them, where a closing marker keeps the gap blank, as its blank line below is the gap's.
	 */
	private readFamilyGaps(container: Container, blocks: Regions, written: ReadonlySet<number>): Container {
		const held = readRegions(this.sourceCode).openers;
		const openers = this.readsSuppressions() ? readSuppressions(this.sourceCode).openers : undefined;
		const removed = this.readRemovedLines();

		const gaps = container.gaps.map((gap, index): Gap => {
			const previous = container.units[index];
			const next = container.units[index + 1];

			if (previous === undefined || next === undefined || gap.isJoined) {
				return gap;
			}

			let read = gap;

			// The line a marker rule writes where a rule writes the gap's line is the gap's, so no other rule asks for it.
			if (written.has(this.sourceCode.getLocFromIndex(gap.insertAt).line)) {
				return gap.isBlank ? gap : { ...gap, isBlank: true };
			}

			if (gap.leadingComments.length > 0) {
				const lead = new Set(gap.leadingComments);

				const closes = gap.leadingComments.some((comment) => {
					const start = blocks.openers.get(comment);
					return start !== undefined && !lead.has(start);
				});

				if (!gap.isBlank && closes && written.size > 0) {
					for (let line = previous.lastLine + 1; line <= next.firstLine; line += 1) {
						if (written.has(line)) {
							return { ...gap, isBlank: true };
						}
					}
				}

				const opener = gap.leadingComments.findLast(
					(comment) => blocks.paired.has(comment) && !blocks.openers.has(comment) && written.has(comment.loc.end.line + 1),
				);

				if (opener !== undefined) {
					read = { ...gap, leadingComments: gap.leadingComments.filter((comment) => comment.range[0] > opener.range[0]) };
				}
			}

			if (!gap.isBlank) {
				return read;
			}

			// The comments below a closing comment lead the unit below, whatever blank line stands inside the block above it,
			// but below the file header the blank line goes above a block that opens below it.
			// A blank line between them and the comments that lead the unit is read the same way.
			const own = gap.comments.filter((comment) => comment.loc.start.line > previous.lastLine);
			let cut = own.findLastIndex((comment) => this.closesAbove(openers?.get(comment), previous));

			while (cut >= 0 && own[cut + 1] !== undefined && held.has(own[cut + 1]!) && own[cut + 1]!.loc.start.line === own[cut]!.loc.end.line + 1) {
				cut += 1;
			}

			// The run of comments directly below, read past the empty regions that go.
			const run: TSESTree.Comment[] = [];
			let line = cut >= 0 ? own[cut]!.loc.end.line + 1 : previous.lastLine + 1;

			for (const comment of own.slice(cut + 1).filter((candidate) => !removed.has(candidate.loc.start.line))) {
				while (line < comment.loc.start.line && removed.has(line)) {
					line += 1;
				}

				// A blank line a marker rule writes below an opening marker in this pass cuts the run as a written one does.
				if (comment.loc.start.line !== line || (run.length > 0 && written.has(line))) {
					break;
				}

				run.push(comment);
				line = comment.loc.end.line + 1;
			}

			const first = run[0];
			const last = run.at(-1);

			if (first === undefined || last === undefined || !blocks.paired.has(last)) {
				return read;
			}

			const closes = blocks.openers.has(last);
			const isBlank = closes || written.has(first.loc.start.line);

			return {
				...read,
				isBlank,
				blankRange: isBlank ? gap.blankRange : undefined,
				insertAt: this.sourceCode.getIndexFromLoc({ line: first.loc.start.line, column: 0 }),
			};
		});

		return gaps.some((gap, index) => gap !== container.gaps[index]) ? { ...container, gaps } : container;
	}

	private readReading(): Reading {
		const environment: Environment = {
			...this.sharedSettings,
			awaitEnabled: this.claimants.has('separate-await-runs'),

			receiverEnabled:
				this.claimants.has('separate-invocation-runs') ||
				this.claimants.has('separate-receiver-groups') ||
				this.claimants.has('keep-receiver-groups-together'),

			receiverSeparationEnabled: this.claimants.has('separate-receiver-groups'),
		};

		const valueReferences = readValueReferences(this.sourceCode);
		const receiverGroupsOf = readOncePerContainer((container: Container) => readReceiverGroups(container, environment));
		const dependentBindingsOf = readOncePerContainer((container: Container) => readDependentBindingGroups(container, valueReferences));

		const protectedSectionsOf = readOncePerContainer((container: Container) =>
			this.readProtectedSections(container, { receiverGroupsOf, dependentBindingsOf }),
		);

		return {
			environment,
			isEslintDirective: (comment) => this.readSilencing().isEslintDirective(comment) && !this.isSuppressionMarker(comment),
			isRegionMarker: (comment) => this.isRegionMarker(comment),
			receiverGroupsOf,
			dependentBindingsOf,
			protectedSectionsOf,
			buildsSeed: readSeedBuilder(valueReferences),
			valueReferences,
			runsOf: readOncePerContainer((container: Container) => readRuns(container, environment, receiverGroupsOf, false, protectedSectionsOf)),
			modifierRunsOf: readOncePerContainer((container: Container) => readRuns(container, environment, receiverGroupsOf, true, protectedSectionsOf)),
		};
	}

	/** Tells whether a comment opens or closes a suppression block that a suppression rule judges, which ends a run as a region marker does. */
	private isSuppressionMarker(comment: TSESTree.Comment): boolean {
		return this.readsSuppressions() && readSuppressions(this.sourceCode).paired.has(comment);
	}

	private isRegionMarker(comment: TSESTree.Comment): boolean {
		const regions = readRegions(this.sourceCode);

		return (
			(this.claimants.has('separate-region-markers') && regions.paired.has(comment)) ||
			(this.claimants.has('remove-empty-regions') && this.readRemovedMarkers().has(comment))
		);
	}

	/** Reads whether `remove-empty-regions` takes an empty run away while it is on: it does unless a directive silences it at the run. */
	private readRemoves(): ((run: EmptyRun) => boolean) | undefined {
		return this.claimants.has('remove-empty-regions') ? (run) => !this.silencesRemoval(run.first.loc.start) : undefined;
	}

	/** Reads the lines of the empty regions that `remove-empty-regions` takes away while it is on, the blank lines inside them included. */
	private readRemovedLines(): ReadonlySet<number> {
		if (this.removedLines === undefined) {
			const removes = this.readRemoves();
			const runs = removes === undefined ? [] : readEmptyRuns(this.sourceCode, readRegions(this.sourceCode)).filter(removes);

			this.removedLines = new Set(
				runs.flatMap((run) => Array.from({ length: run.lastLine - run.firstLine + 1 }, (_, offset) => run.firstLine + offset)),
			);
		}

		return this.removedLines;
	}

	/** Reads the blank lines `remove-suppression-block-padding` takes from inside the tight suppression blocks, leaving out a removal a directive silences. */
	private readUnpaddedLines(): ReadonlySet<number> {
		if (this.unpaddedLines !== undefined) {
			return this.unpaddedLines;
		}

		const lines = new Set<number>();

		for (const [start, end] of this.readUnpaddedRanges()) {
			const first = this.sourceCode.getLocFromIndex(start).line;
			const last = this.sourceCode.getLocFromIndex(end).line;

			for (let line = first; line < last; line += 1) {
				lines.add(line);
			}
		}

		this.unpaddedLines = lines;

		return lines;
	}

	/** Reads the ranges of the blank lines `remove-suppression-block-padding` takes from inside the tight suppression blocks, where no directive silences it. */
	private readUnpaddedRanges(): readonly (readonly [number, number])[] {
		if (this.unpaddedRanges !== undefined) {
			return this.unpaddedRanges;
		}

		const name = 'remove-suppression-block-padding';
		const ranges: (readonly [number, number])[] = [];

		if (this.claimants.has(name) && this.sharedSettings.suppressionBlockPadding === 'tight') {
			const suppressions = readSuppressions(this.sourceCode);
			const closers = new Map(suppressions.regions.map((block) => [block.start, block.end]));

			for (const removal of readPaddingRemovals(this.sourceCode, suppressions)) {
				// The report moves to the closing comment where an `eslint-disable` that names no rule silences it at the opener, as the rule reports it.
				const closer = closers.get(removal.marker);
				const moves = closer !== undefined && removal.marker.label === '' && this.silences(name, removal.marker.comment.loc.start);

				if (!this.silences(name, (moves ? closer : removal.marker).comment.loc.start)) {
					ranges.push(removal.range);
				}
			}
		}

		this.unpaddedRanges = ranges;

		return ranges;
	}

	/** Reads the markers of the empty regions that `remove-empty-regions` removes, which leaves out a run that a directive silences. */
	private readRemovedMarkers(): ReadonlySet<TSESTree.Comment> {
		if (this.removedMarkers === undefined) {
			const regions = readRegions(this.sourceCode);
			const lines = this.readRemovedLines();

			this.removedMarkers = new Set([...regions.emptyMarkers].filter((comment) => lines.has(comment.loc.start.line)));
		}

		return this.removedMarkers;
	}

	/** Reads the sections the enabled keepers protect, leaving out a gap where a directive silences the keeper. */
	private readProtectedSections(container: Container, reading: SectionReading): ReadonlySet<number> {
		const sections = new Set<number>();

		for (const claimant of this.claimants.values()) {
			for (const index of claimant.protects?.(container, reading) ?? []) {
				if (this.silencedAt(claimant.name, container, index) === undefined) {
					sections.add(index);
				}
			}
		}

		return sections;
	}

	private readOrder(includes: (name: RuleName) => boolean): Order {
		const isIncluded = (name: RuleName): boolean => this.claimants.has(name) && includes(name);
		return { enabled: addOrder.filter(isIncluded), keepers: keepOrder.filter(isIncluded), removers: removeOrder.filter(isIncluded) };
	}

	/**
	 * Reads where a directive silences the rule's report at a gap: at the unit below the gap, where the report stands,
	 * or at a directive in the gap itself, such as an `eslint-disable-line` comment that trails the unit above.
	 */
	private silencedAt(name: RuleName, container: Container, gapIndex: number): TSESTree.Position | undefined {
		const ruleId = this.ruleIds.get(name);
		const next = container.units[gapIndex + 1];

		if (ruleId === undefined || next === undefined) {
			return undefined;
		}

		const silencing = this.readSilencing();

		if (silencing.silences(ruleId, next.node.loc.start)) {
			return next.node.loc.start;
		}

		return container.gaps[gapIndex]?.comments.find((comment) => silencing.isEslintDirective(comment) && silencing.silences(ruleId, comment.loc.start))
			?.loc.start;
	}

	/** Reads the gaps with a blank line where a directive silences a rule, which a rule that removes blank lines neither removes nor reads a run across. */
	private silencedGapsOf(name: RuleName, container: Container): ReadonlySet<number> {
		const byRule = this.silencedGaps.get(container) ?? new Map<RuleName, ReadonlySet<number>>();
		let gaps = byRule.get(name);

		if (gaps === undefined) {
			gaps = new Set(
				container.gaps.flatMap((gap, index) =>
					gap.blankRange !== undefined && this.silencedAt(name, container, index) !== undefined ? [index] : [],
				),
			);

			byRule.set(name, gaps);
			this.silencedGaps.set(container, byRule);
		}

		return gaps;
	}

	private readSilencing(): Silencing {
		this.silencing ??= readSilencing(this.sourceCode);
		return this.silencing;
	}

	private ownPair(container: Container, owned: Map<RuleName, OwnedGap[]>): void {
		const skip = container.units[0]?.isHeader === true ? 1 : 0;
		const gap = container.gaps[skip];
		const second = container.units[skip + 1];

		if (gap?.isBlank === true && second !== undefined) {
			addOwnedGap(owned, pairRuleName, { container, gap, next: second });
		}
	}

	/** Gives the gap below the file header to its owner while the pair rule judges the two units below it. */
	private ownHeaderGap(container: Container, reading: Reading, order: Order, owned: Map<RuleName, OwnedGap[]>): void {
		const [headerGap] = container.gaps;

		if (container.units[0]?.isHeader !== true || headerGap === undefined) {
			return;
		}

		const judged = new Map<RuleName, OwnedGap[]>();
		this.ownGaps(container, reading, order, judged);

		for (const [name, gaps] of judged) {
			for (const entry of gaps.filter((entry) => entry.gap === headerGap)) {
				addOwnedGap(owned, name, entry);
			}
		}
	}

	/** Gives each gap of a container to its owner: a blank line to the keeper or the remover that removes it, a tight gap to the rule that writes one. */
	private ownGaps(container: Container, reading: Reading, order: Order, owned: Map<RuleName, OwnedGap[]>): void {
		// A rule the order leaves out judges nothing here, so the rules that yield to it read it as off.
		const judging = new Set<RuleName>([...order.enabled, ...order.keepers, ...order.removers]);

		const source: ClaimSource = {
			claimantOf: (name) => this.claimants.get(name),
			isEnabled: (name) => judging.has(name),
			silencedAt: (name, target, gapIndex) => this.silencedAt(name, target, gapIndex),
			silencedGapsOf: (name, target) => this.silencedGapsOf(name, target),
			isEslintDirective: (comment) => this.readSilencing().isEslintDirective(comment),
		};

		const claims = new ContainerClaims(container, source, reading, order).read();
		const keepGroups = this.readKeepGroups(container, claims);
		const reported = new Set<Gap>();

		container.gaps.forEach((gap, index) => {
			const next = container.units[index + 1];

			// A getter and setter are glued against insertions, but a backing field can still join them across a blank line.
			if (next === undefined || (gap.isJoined && container.kind !== 'class-body')) {
				return;
			}

			// A silenced keeper still reports, tight gap or blank, so ESLint counts its directive as used, while the others judge the gap as if it were off.
			for (const name of order.keepers) {
				const silencedAt = claims.silenced.get(name)?.[index];

				if (silencedAt !== undefined) {
					addOwnedGap(owned, name, { container, gap, next, silencedAt });
				}
			}

			if (gap.isJoined && !claims.isKept(index)) {
				return;
			}

			if (!gap.isBlank) {
				const owner = order.enabled.find((name) => claims.claimed.get(name)?.[index]);

				if (owner !== undefined && this.canReportInsertion(owner, gap.insertAt, next.node.loc.start)) {
					addOwnedGap(owned, owner, { container, gap, next });
				}

				return;
			}

			if (gap.blankRange === undefined) {
				return;
			}

			const keeper = order.keepers.find((name) => claims.kept.get(name)?.[index]);

			if (keeper !== undefined) {
				const group = keepGroups.get(gap);

				reported.add(gap);
				addOwnedGap(owned, keeper, { container, gap, next, group, fixesGroup: group?.[0] === gap });
			}
		});

		const context: RemovalContext = {
			...reading,
			isClaimed: (gapIndex) => claims.isClaimed(gapIndex),
			isKept: (gapIndex) => claims.isKept(gapIndex),
			isEnabled: source.isEnabled,
			isSilenced: () => false,
		};

		this.readRemovals(container, order.removers, context, reported, owned);
	}

	/** A link stays in the group while any keeper owns it, so one fix cannot create a section boundary. */
	private readKeepGroups(container: Container, claims: ContainerClaims): Map<Gap, readonly Gap[]> {
		const groups = new Map<Gap, readonly Gap[]>();

		for (const links of claims.groupLinks.values()) {
			const joins = (index: number): boolean => links[index] === true && claims.isKept(index);

			for (let start = 0; start < links.length;) {
				if (!joins(start)) {
					start += 1;
					continue;
				}

				let end = start + 1;

				while (joins(end)) {
					end += 1;
				}

				const gaps = container.gaps.slice(start, end).filter((gap) => gap.isBlank && gap.blankRange !== undefined);

				for (const gap of gaps) {
					groups.set(gap, gaps);
				}

				start = end;
			}
		}

		return groups;
	}

	/**
	 * Gives each blank line a rule removes to the first rule of the remove order that asks for it, with the gaps its fix removes together.
	 * A gap where a directive silences the rule ends a run and loses its blank line to no fix, so the directive keeps what it covers.
	 * The rule still reports that gap, silenced and without a fix, wherever a run could take it, so ESLint counts the directive as used.
	 * A later rule reads a gap that an earlier rule's fix takes as tight, so it judges the gap as if that fix had run and no two fixes disagree.
	 */
	private readRemovals(
		container: Container,
		removers: readonly RemoveRuleName[],
		context: RemovalContext,
		reported: Set<Gap>,
		owned: Map<RuleName, OwnedGap[]>,
	): void {
		for (const name of removers) {
			const claimant = this.claimants.get(name);
			const removal = claimant?.removal;

			if (removal === undefined) {
				continue;
			}

			const silenced = this.silencedGapsOf(name, container);

			// A gap an earlier rule's fix removes reads as tight, as a kept gap does, so this rule judges the text that fix leaves.
			const seen: RemovalContext = {
				...context,
				isKept: (gapIndex) => context.isKept(gapIndex) || reported.has(container.gaps[gapIndex] as Gap),
			};

			const groups = removal(container, { ...seen, isSilenced: (gapIndex) => silenced.has(gapIndex) });
			const reach = silenced.size === 0 ? [] : [...removal(container, seen).flat(), ...(claimant?.reach?.(container, seen) ?? [])];

			for (const index of new Set(reach)) {
				const gap = container.gaps[index];
				const next = container.units[index + 1];
				const silencedAt = silenced.has(index) ? this.silencedAt(name, container, index) : undefined;

				if (gap !== undefined && next !== undefined && silencedAt !== undefined) {
					addOwnedGap(owned, name, { container, gap, next, silencedAt });
				}
			}

			for (const group of groups) {
				const gaps = group.flatMap((index) => (silenced.has(index) ? [] : (container.gaps[index] ?? [])));
				let hasFix = false;

				for (const index of group) {
					const gap = container.gaps[index];
					const next = container.units[index + 1];

					if (gap !== undefined && next !== undefined && !silenced.has(index) && !reported.has(gap)) {
						const fixesGroup = !hasFix;

						hasFix = true;
						reported.add(gap);
						addOwnedGap(owned, name, { container, gap, next, group: gaps, fixesGroup });
					}
				}
			}
		}
	}
}

function addOwnedGap(owned: Map<RuleName, OwnedGap[]>, name: RuleName, gap: OwnedGap): void {
	const list = owned.get(name) ?? [];

	list.push(gap);
	owned.set(name, list);
}

// Another rule can lint the same source while rules are still registering, with its own settings.
const registrations = new WeakMap<SourceCode, WeakMap<object, Session>>();

/** ESLint creates all rules before it visits the program. Their listeners keep the session even if another run reuses the source. */
export function endRegistration(sourceCode: SourceCode, settings: object): void {
	registrations.get(sourceCode)?.delete(settings);
}

export function registerClaimant(sourceCode: SourceCode, ruleId: string, settings: object, claimant: Claimant): Session {
	let sessions = registrations.get(sourceCode);

	if (sessions === undefined) {
		sessions = new WeakMap();
		registrations.set(sourceCode, sessions);
	}

	let session = sessions.get(settings);

	if (session === undefined) {
		session = new Session(sourceCode, settings);
		sessions.set(settings, session);
	}

	session.register(ruleId, claimant);

	return session;
}

export type { Session };
