import type { TSESLint, TSESTree } from '@typescript-eslint/utils';

import { readSeedBuilder, readValueReferences } from './bindings.ts';
import type { Claimant, ClaimSource, Order, OwnedGap, Reading, RemovalContext, SectionReading } from './claimTypes.ts';
import { readRuns } from './classify.ts';
import { ContainerClaims } from './containerClaims.ts';
import { collectContainers } from './containers.ts';
import { readDependentBindingGroups } from './dependentBindings.ts';
import { readSharedSettings, type Environment } from './environment.ts';
import { readOncePerContainer } from './memo.ts';
import { readReceiverGroups } from './receivers.ts';
import { addOrder, keepOrder, pairRuleName, removeOrder, type KeepRuleName, type RemoveRuleName, type RuleName } from './ruleNames.ts';
import { readSilencing, type Silencing } from './silencing.ts';
import { holdsTwoSingleLineUnits } from './twoUnits.ts';
import type { Container, Gap } from './types.ts';

type SourceCode = Readonly<TSESLint.SourceCode>;

/** Every rule of one lint run of a file registers here, so the analysis reads the file once and each gap has one owner. */
class Session {
	private readonly claimants = new Map<RuleName, Claimant>();
	private readonly ruleIds = new Map<RuleName, string>();
	private readonly sharedSettings: ReturnType<typeof readSharedSettings>;

	private owned: Map<RuleName, OwnedGap[]> | undefined;
	private silencing: Silencing | undefined;

	private readonly silencedGaps = new WeakMap<Container, Map<RuleName, ReadonlySet<number>>>();
	private readonly sourceCode: SourceCode;

	public constructor(sourceCode: SourceCode, settings: unknown) {
		this.sourceCode = sourceCode;
		this.sharedSettings = readSharedSettings(settings);
	}

	public hasRule(ruleId: string): boolean {
		return [...this.ruleIds.values()].includes(ruleId);
	}

	public register(ruleId: string, claimant: Claimant): void {
		this.ruleIds.set(claimant.name, ruleId);
		this.claimants.set(claimant.name, claimant);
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
		const includeLists = this.claimants.has('separate-multi-line-elements') || this.claimants.has('keep-single-line-elements-together');

		for (const container of collectContainers(this.sourceCode, includeLists)) {
			if (!holdsTwoSingleLineUnits(container)) {
				this.ownGaps(container, reading, order, owned);
			} else if (this.claimants.has(pairRuleName)) {
				this.ownPair(container, owned);
			} else {
				this.ownGaps(container, reading, twoUnitOrder, owned);
			}
		}

		return owned;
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
			isEslintDirective: (comment) => this.readSilencing().isEslintDirective(comment),
			receiverGroupsOf,
			dependentBindingsOf,
			protectedSectionsOf,
			buildsSeed: readSeedBuilder(valueReferences),
			valueReferences,
			runsOf: readOncePerContainer((container: Container) => readRuns(container, environment, receiverGroupsOf, false, protectedSectionsOf)),
			modifierRunsOf: readOncePerContainer((container: Container) => readRuns(container, environment, receiverGroupsOf, true, protectedSectionsOf)),
		};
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
		const [gap] = container.gaps;
		const [, second] = container.units;

		if (gap?.isBlank === true && second !== undefined) {
			addOwnedGap(owned, pairRuleName, { container, gap, next: second });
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
		const keepGroups = this.readKeepGroups(container, order.keepers, claims.kept);
		const reported = new Set<Gap>();

		container.gaps.forEach((gap, index) => {
			const next = container.units[index + 1];

			if (next === undefined || gap.isJoined) {
				return;
			}

			// A silenced keeper still reports, tight gap or blank, so ESLint counts its directive as used, while the others judge the gap as if it were off.
			for (const name of order.keepers) {
				const silencedAt = claims.silenced.get(name)?.[index];

				if (silencedAt !== undefined) {
					addOwnedGap(owned, name, { container, gap, next, silencedAt });
				}
			}

			if (!gap.isBlank) {
				const owner = order.enabled.find((name) => claims.claimed.get(name)?.[index]);

				if (owner !== undefined) {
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

	/** Groups the stretches of kept gaps a rule that fixes together owns, so one fix never leaves a lone blank line that reads as a section boundary. */
	private readKeepGroups(container: Container, keepers: readonly KeepRuleName[], kept: Map<KeepRuleName, boolean[]>): Map<Gap, readonly Gap[]> {
		const groups = new Map<Gap, readonly Gap[]>();
		const owners = container.gaps.map((_, index) => keepers.find((name) => kept.get(name)?.[index] === true));

		for (const name of keepers) {
			if (this.claimants.get(name)?.fixTogether !== true) {
				continue;
			}

			for (let start = 0; start < owners.length;) {
				if (owners[start] !== name) {
					start += 1;
					continue;
				}

				let end = start + 1;

				while (owners[end] === name) {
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

const sessions = new WeakMap<object, Session>();

/** Registers a rule for the file being linted, and starts a new session when the rule has registered for this file before. */
export function registerClaimant(sourceCode: SourceCode, ruleId: string, settings: unknown, claimant: Claimant): Session {
	let session = sessions.get(sourceCode);

	if (session === undefined || session.hasRule(ruleId)) {
		session = new Session(sourceCode, settings);
		sessions.set(sourceCode, session);
	}

	session.register(ruleId, claimant);

	return session;
}

export type { Session };
