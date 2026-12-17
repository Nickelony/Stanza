import type { TSESTree } from '@typescript-eslint/utils';

import type { Claimant, ClaimContext, ClaimSource, Order, Reading, RemovalContext } from './claimTypes.ts';
import { readJumpAsks } from './jumps.ts';
import type { AddRuleName, KeepRuleName } from './ruleNames.ts';
import type { Container } from './types.ts';

/**
 * Reads the claims of one container in the order the rules read each other:
 * the gaps runs hold, the keepers, the planned separations, the keepers that read them, then every separation.
 * A kept gap wins: no rule of the add order sees it as asked for, so the two kinds of rule never fight over it.
 */
export class ContainerClaims {
	public readonly claimed = new Map<AddRuleName, boolean[]>();
	public readonly kept = new Map<KeepRuleName, boolean[]>();

	/** The links eligible for a shared fix before a directive hands a gap to another keeper. */
	public readonly groupLinks = new Map<KeepRuleName, boolean[]>();

	/** Where a directive silences each keeper at a gap it claims, which the others judge as if that keeper were off. */
	public readonly silenced = new Map<KeepRuleName, (TSESTree.Position | undefined)[]>();

	private readonly keptGaps = new Set<number>();
	private readonly claimedGaps = new Set<number>();
	private readonly heldGaps = new Set<number>();
	private readonly pinnedGaps = new Set<number>();
	private readonly plannedGaps = new Set<number>();

	/** The flags each rule of the add order asked for while planning, reused so each claim is read once. */
	private readonly planned = new Map<AddRuleName, boolean[]>();
	private readonly context: ClaimContext;
	private readonly container: Container;
	private readonly source: ClaimSource;
	private readonly reading: Reading;
	private readonly order: Order;

	public constructor(container: Container, source: ClaimSource, reading: Reading, order: Order) {
		this.container = container;
		this.source = source;
		this.reading = reading;
		this.order = order;

		this.context = {
			...reading,
			isPlannedSeparation: (gapIndex) => this.plannedGaps.has(gapIndex),
			isClaimedByOthers: (gapIndex) => this.claimedGaps.has(gapIndex),
			isKept: (gapIndex) => this.keptGaps.has(gapIndex),
			isHeldByRun: (gapIndex) => this.heldGaps.has(gapIndex),
			isEnabled: source.isEnabled,
		};
	}

	public read(): this {
		this.readKeepers(false);
		this.readPlannedSeparations();
		this.readAnchoredKeepers();
		this.readSeparations();

		return this;
	}

	public isKept(gapIndex: number): boolean {
		return this.keptGaps.has(gapIndex);
	}

	public isClaimed(gapIndex: number): boolean {
		return this.order.enabled.some((name) => this.claimed.get(name)?.[gapIndex] === true);
	}

	/**
	 * Reads the keepers that read others together with the gaps runs hold, starting from every gap such a keeper could anchor on.
	 * Each round reads the holds with the anchors of the round before kept, and keeps the anchors whose stanza no run then takes.
	 * Dropping an anchor only lengthens the runs, so the anchors shrink until a round reads the same ones; the cap of one round for each gap only guards the loop.
	 */
	private readAnchoredKeepers(): void {
		const settledKept = new Set(this.keptGaps);

		// Without a keeper that reads others, the holds only pin the gaps a displaced separation may not move onto, and only a kept gap displaces one.
		if (!this.order.keepers.some((name) => this.source.claimantOf(name)?.readsOthers === true)) {
			if (settledKept.size > 0) {
				this.readHolds(settledKept);
			}

			return;
		}

		let anchored: ReadonlySet<number> | undefined;

		for (let round = 0; round <= this.container.gaps.length; round += 1) {
			this.keptGaps.clear();
			this.heldGaps.clear();
			this.pinnedGaps.clear();
			settledKept.forEach((index) => this.keptGaps.add(index));

			// The first round reads no holds, so every gap a keeper could anchor on counts.
			if (anchored !== undefined) {
				this.readHolds(new Set([...settledKept, ...anchored]));
			}

			this.readKeepers(true);

			const next = new Set([...this.keptGaps].filter((index) => !settledKept.has(index)));
			const previous = anchored;

			if (previous !== undefined && next.size === previous.size && [...next].every((index) => previous.has(index))) {
				return;
			}

			anchored = next;
		}
	}

	/**
	 * Reads the gaps runs hold where the planned separations, the jumps that ask above them and the given kept gaps leave them,
	 * as the removals will read them, so a keeper that reads others never anchors on a gap a run takes.
	 */
	private readHolds(keptGaps: ReadonlySet<number>): void {
		const jumpAsks = this.source.isEnabled('separate-jump-statements')
			? readJumpAsks(
					this.container,
					this.reading,
					(index) => keptGaps.has(index),
					(index) => this.plannedGaps.has(index),
				)
			: [];

		const context: RemovalContext = {
			...this.reading,
			isClaimed: (gapIndex) => this.plannedGaps.has(gapIndex) || jumpAsks[gapIndex + 1] === true,
			isKept: (gapIndex) => keptGaps.has(gapIndex),
			isEnabled: this.source.isEnabled,
			isSilenced: () => false,
		};

		// A gap an earlier rule holds reads as tight to the later ones, as the removals read it once that rule's fix has run.
		const taken = new Set<number>();

		for (const name of this.order.removers) {
			const hold = this.source.claimantOf(name)?.hold;
			const silenced = this.source.silencedGapsOf(name, this.container);
			const seen: RemovalContext = { ...context, isKept: (gapIndex) => context.isKept(gapIndex) || taken.has(gapIndex) };
			const held = hold?.read(this.container, { ...seen, isSilenced: (gapIndex) => silenced.has(gapIndex) }) ?? [];

			for (const index of held) {
				this.heldGaps.add(index);

				if (hold?.pinsBoundary === true) {
					this.pinnedGaps.add(index);
				}
			}

			for (const index of held) {
				taken.add(index);
			}
		}
	}

	private readKeepers(readsOthers: boolean): void {
		for (const name of this.order.keepers) {
			const claimant = this.source.claimantOf(name);

			if ((claimant?.readsOthers ?? false) !== readsOthers) {
				continue;
			}

			const flags = this.container.gaps.map((_, index) => claimant?.claim?.(this.container, index, this.context) === true);
			const silenced = flags.map((flag, index) => (claimant === undefined ? undefined : this.readSilencedAt(claimant, name, index, flag)));
			const kept = flags.map((flag, index) => flag && silenced[index] === undefined);

			if (claimant?.fixTogether === true) {
				this.groupLinks.set(name, flags);
			}

			this.kept.set(name, kept);
			this.silenced.set(name, silenced);

			kept.forEach((flag, index) => {
				if (flag) {
					this.keptGaps.add(index);
				}
			});
		}
	}

	/**
	 * Reads where a directive silences a keeper at a gap it claims, or, for a keeper that reads its pairs apart, at a gap where a pair stands.
	 * A gap that holds directives and nothing else is read as if they were not there,
	 * so the keeper still reports it and ESLint counts a directive in its own gap as used, as it counts one anywhere else.
	 */
	private readSilencedAt(claimant: Claimant, name: KeepRuleName, gapIndex: number, claimed: boolean): TSESTree.Position | undefined {
		const gap = this.container.gaps[gapIndex];
		const throughDirectives = gap?.hasComment === true && gap.comments.every(this.source.isEslintDirective);

		if (gap === undefined || (!claimed && claimant.pairs === undefined && !throughDirectives)) {
			return undefined;
		}

		const at = this.source.silencedAt(name, this.container, gapIndex);
		const container = throughDirectives ? withoutComments(this.container, gapIndex) : this.container;

		return at !== undefined && (claimed || (claimant.pairs ?? claimant.claim)?.(container, gapIndex, this.context) === true) ? at : undefined;
	}

	/** Reads where the rules that read no others ask for a gap, then the plans built on them, before a keeper that reads others moves any. */
	private readPlannedSeparations(): void {
		const planContext: ClaimContext = { ...this.context, isClaimedByOthers: (index) => this.plannedGaps.has(index) };

		for (const name of this.order.enabled) {
			const claimant = this.source.claimantOf(name);

			if (claimant?.plan === undefined && claimant?.readsOthers !== true) {
				const flags = this.container.gaps.map((_, index) => claimant?.claim?.(this.container, index, planContext) === true);

				this.planned.set(name, flags);
				this.addPlannedGaps(flags.flatMap((flag, index) => (flag ? [index] : [])));
			}
		}

		for (const name of this.order.enabled) {
			const gaps = this.source.claimantOf(name)?.plan?.(this.container, planContext);

			if (gaps !== undefined) {
				this.planned.set(
					name,
					this.container.gaps.map((_, index) => gaps.has(index)),
				);

				this.addPlannedGaps(gaps);
			}
		}
	}

	private addPlannedGaps(gaps: Iterable<number>): void {
		for (const index of gaps) {
			if (this.container.gaps[index]?.isJoined === false && !this.keptGaps.has(index)) {
				this.plannedGaps.add(index);
			}
		}
	}

	/** Reads each separation, moving one that a keeper displaces to the free gap above the kept stretch. */
	private readSeparations(): void {
		const upperEdges: number[] = [];
		let upper = -1;

		for (let index = 0; index < this.container.gaps.length; index += 1) {
			if (!this.keptGaps.has(index)) {
				upper = index;
			}

			upperEdges[index] = upper;
		}

		const readsOthers = (name: AddRuleName): boolean => this.source.claimantOf(name)?.readsOthers === true;

		for (const name of [...this.order.enabled.filter((rule) => !readsOthers(rule)), ...this.order.enabled.filter(readsOthers)]) {
			const claimant = this.source.claimantOf(name);
			const asked = this.planned.get(name) ?? this.container.gaps.map((_, index) => claimant?.claim?.(this.container, index, this.context) === true);
			const flags = this.container.gaps.map(() => false);

			asked.forEach((ask, index) => {
				const target = this.keptGaps.has(index) ? (upperEdges[index] ?? -1) : index;
				const upperGap = this.container.gaps[target];

				if (ask && target >= 0 && (target === index || (upperGap?.hasComment === false && !upperGap.isJoined && !this.pinnedGaps.has(target)))) {
					flags[target] = true;
				}
			});

			this.claimed.set(name, flags);

			// A planned rule settled its gaps before the rules that read others, so `separate-jump-statements` reads them too.
			if (!readsOthers(name) || this.planned.has(name)) {
				flags.forEach((flag, index) => {
					if (flag) {
						this.claimedGaps.add(index);
					}
				});
			}
		}
	}
}

/** Reads a container as if the comments of one gap were not there. */
function withoutComments(container: Container, gapIndex: number): Container {
	return {
		...container,
		gaps: container.gaps.map((gap, index) => (index === gapIndex ? { ...gap, comments: [], leadingComments: [], hasComment: false } : gap)),
	};
}
