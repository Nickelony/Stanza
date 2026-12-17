import type { TSESTree } from '@typescript-eslint/utils';

import type { readSeedBuilder, ValueReferences } from './bindings.ts';
import type { Runs } from './classify.ts';
import type { DependentBindingReader } from './dependentBindings.ts';
import type { Environment } from './environment.ts';
import type { ReceiverGroupReader } from './receivers.ts';
import type { RegionPadding } from './regions.ts';
import type { AddRuleName, KeepRuleName, RemoveRuleName, RuleName } from './ruleNames.ts';
import type { Container, Gap, Unit } from './types.ts';

/** The readers a keeper's protected sections come from. */
export type SectionReading = Pick<Reading, 'receiverGroupsOf' | 'dependentBindingsOf'>;

/** What the analysis reads about a file once, for every rule to share. */
export interface Reading {
	readonly environment: Environment;

	/** Tells whether a comment is an ESLint directive, a disable or enable comment, which a run of blank lines reads through, unless it opens or closes a suppression block that a suppression rule judges. */
	readonly isEslintDirective: (comment: TSESTree.Comment) => boolean;

	/**
	 * Tells whether a comment is a region marker that a region rule judges, so no rule reads it as the heading of a unit:
	 * a marker of a region while `separate-region-markers` is enabled, and a marker of an empty region while `remove-empty-regions` is enabled.
	 */
	readonly isRegionMarker: (comment: TSESTree.Comment) => boolean;
	readonly receiverGroupsOf: ReceiverGroupReader;
	readonly dependentBindingsOf: DependentBindingReader;

	/** The gaps whose authored blank line an enabled keeper protects as a section boundary, so no run reads across them. */
	readonly protectedSectionsOf: (container: Container) => ReadonlySet<number>;
	readonly buildsSeed: ReturnType<typeof readSeedBuilder>;
	readonly valueReferences: ValueReferences;
	readonly runsOf: (container: Container) => Runs;

	/** The runs of a container whose members are read with their modifiers, as `separate-modifier-groups` reads them. */
	readonly modifierRunsOf: (container: Container) => Runs;
}

export interface ClaimContext extends Reading {
	/** Tells whether a rule of the add order asks for the gap before any keeper that reads others moves it, so a keeper sees the stanza that rule opens. */
	readonly isPlannedSeparation: (gapIndex: number) => boolean;

	/** Tells whether another enabled rule asks for a blank line at the gap, which only a rule that `readsOthers` may call. */
	readonly isClaimedByOthers: (gapIndex: number) => boolean;

	/** Tells whether an enabled rule of the keep order keeps the units around the gap together, so no blank line stays there. */
	readonly isKept: (gapIndex: number) => boolean;

	/** Tells whether an enabled rule that removes the blank lines of a run holds the gap inside that run. */
	readonly isHeldByRun: (gapIndex: number) => boolean;

	/** Tells whether a rule is enabled, so the separating half of a pair can yield the gaps to the tight half. */
	readonly isEnabled: (name: RuleName) => boolean;
}

/** Tells whether a rule asks for a blank line at the gap between `units[gapIndex]` and `units[gapIndex + 1]`. */
export type Claim = (container: Container, gapIndex: number, context: ClaimContext) => boolean;

/** Reads, once for each container, the gaps a rule of the add order asks to separate. */
export type Plan = (container: Container, context: ClaimContext) => ReadonlySet<number>;

/** What a rule that removes blank lines reads about the container and about the rules that add them. */
export interface RemovalContext extends Reading {
	/** Tells whether an enabled rule asks for a blank line at the gap, so removing the one that stands there would only be undone. */
	readonly isClaimed: (gapIndex: number) => boolean;

	/** Tells whether an enabled rule of the keep order keeps the units around the gap together, so its blank line goes whatever the rule reads. */
	readonly isKept: (gapIndex: number) => boolean;

	/** Tells whether a rule is enabled, so a rule that removes blank lines reads the runs of the rules that are on and no others. */
	readonly isEnabled: (name: RuleName) => boolean;

	/** Tells whether a directive silences the rule being read at the gap, so a run ends there and no fix removes the blank line. */
	readonly isSilenced: (gapIndex: number) => boolean;
}

/** Reads the gaps whose blank line a rule removes, as groups of gap indexes that one fix removes together. */
export type Removal = (container: Container, context: RemovalContext) => readonly (readonly number[])[];

/** The gaps a rule that removes blank lines holds inside its runs, read before the keepers that read others so they know which gaps a run takes. */
export interface RunHold {
	/** Reads the held gaps; the context reports the planned separations as claimed and the gaps of the keepers that read no others as kept. */
	readonly read: (container: Container, context: RemovalContext) => Iterable<number>;

	/** True when a separation that a keeper displaces may not move onto a held gap. */
	readonly pinsBoundary: boolean;
}

export interface Claimant {
	readonly name: RuleName;
	readonly regionPadding?: RegionPadding;

	/** For a rule of the add order, the gaps it asks to separate; for a rule of the keep order, the gaps it keeps together. */
	readonly claim?: Claim;

	/** For a rule of the add order whose gaps keepers read as planned separations, the gaps it asks to separate, read in place of `claim`. */
	readonly plan?: Plan;

	/** The reading of a rule that removes blank lines instead of adding them. */
	readonly removal?: Removal;
	readonly hold?: RunHold;

	/** For a rule that removes the blank lines of runs, the gaps it could remove were a run long enough, so it reports each one a directive silences and the directive stays used. */
	readonly reach?: (container: Container, context: RemovalContext) => Iterable<number>;

	/** True when the rule reads the claims of the other rules, so it is evaluated after them. */
	readonly readsOthers?: boolean;

	/**
	 * For a keeper whose claim also reads what stands around its pair, tells whether the pair stands at the gap.
	 * A silenced keeper reports wherever its pair stands, because the gap it hands back may change what stands around the pair.
	 */
	readonly pairs?: Claim;

	/** True when one fix removes the blank lines of a whole stretch of kept gaps, because removing one alone could leave a section boundary. */
	readonly fixTogether?: boolean;

	/** True when the rule judges a container of two single-line units while `keep-two-units-together` is off; every other rule leaves it alone. */
	readonly judgesTwoUnits?: boolean;

	/** The gaps whose authored blank line the rule protects as a section boundary while it is enabled. */
	readonly protects?: (container: Container, reading: SectionReading) => ReadonlySet<number>;
}

/** A gap a rule owns and reports. */
export interface OwnedGap {
	readonly container: Container;
	readonly gap: Gap;
	readonly next: Unit;

	/** The gaps whose blank lines one fix removes together, for a rule that removes the blank lines of a whole run. */
	readonly group?: readonly Gap[];

	/** True on the first report of a group, which carries the fix of the group at any size; `carriesGroupFix` says which of the others carry it too. */
	readonly fixesGroup?: boolean;

	/** Where a directive silences the rule at the gap, so the report stands there, only uses the directive and carries no fix. */
	readonly silencedAt?: TSESTree.Position;
}

/** The rules of one reading, each list in the order that decides which rule reports a gap. */
export interface Order {
	readonly enabled: readonly AddRuleName[];
	readonly keepers: readonly KeepRuleName[];
	readonly removers: readonly RemoveRuleName[];
}

/** What the claims of one container read from the session. */
export interface ClaimSource {
	readonly claimantOf: (name: RuleName) => Claimant | undefined;
	readonly isEnabled: (name: RuleName) => boolean;
	readonly silencedAt: (name: RuleName, container: Container, gapIndex: number) => TSESTree.Position | undefined;

	/** Reads the gaps where a directive silences a rule that removes blank lines. */
	readonly silencedGapsOf: (name: RuleName, container: Container) => ReadonlySet<number>;

	/** Tells whether a comment is an ESLint directive, which a silenced keeper reads through. */
	readonly isEslintDirective: (comment: TSESTree.Comment) => boolean;
}
