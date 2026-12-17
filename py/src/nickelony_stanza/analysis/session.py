"""Gives each gap to the one enabled rule that owns it."""

from __future__ import annotations

import ast

from collections.abc import Callable, Sequence
from dataclasses import dataclass, replace
from typing import Literal, Protocol, TypeVar

from nickelony_stanza.analysis.classify import Environment, Family, Runs, find_runs
from nickelony_stanza.analysis.containers import collect_containers, read_head_last_line
from nickelony_stanza.analysis.dependent_bindings import DependentBindingGroups, find_dependent_binding_groups
from nickelony_stanza.analysis.model import UNIT_KINDS, Container, Gap, LeadComment, Restriction, Unit
from nickelony_stanza.analysis.receivers import RECEIVER_CONSUMERS, ReceiverGroups, find_receiver_groups
from nickelony_stanza.analysis.regions import (
    BlankLine,
    MarkerSet,
    Regions,
    read_blank_lines,
    read_edge_blank_lines,
    read_regions,
    read_suppressions,
)
from nickelony_stanza.analysis.source import SourceFile
from nickelony_stanza.analysis.syntax import read_type_names
from nickelony_stanza.analysis.two_units import find_two_unit_gap
from nickelony_stanza.options import Options

# The rule that writes the blank lines beside the region markers.
REGION_CODE = "ZA3401"

# The rule that writes the blank lines beside a suppression block, and the rule that removes the ones inside it.
SUPPRESSION_CODE = "ZA3403"
SUPPRESSION_PADDING_CODE = "ZA3404"

# The rules that own only the blank lines they write beside their markers.
MARKER_CODES = frozenset({REGION_CODE, SUPPRESSION_CODE})

# The key and the value of a cache that one analysis keeps by the identity of a container.
_Key = TypeVar("_Key")
_Value = TypeVar("_Value")

# The stand-in container of the blank lines at the two ends of a file, which no gap holds; no reader reads its units.
_FILE_EDGES = Container(kind="module", node=ast.Module(body=[], type_ignores=[]), units=(), gaps=())

# What a rule does at a gap it owns:
# "separate": writes a blank line.
# "keep": removes the blank line of a gap it asks for, and no separating rule may ask for that gap.
# "keep-run": removes the blank line of a gap it asks for, unless a separating rule asks for the gap too.
# "gather": gathers loose units after transferred separation settles;
# it reports every gap of a run, and the fix of any of them removes the blank lines of the whole run.
Role = Literal["separate", "keep", "keep-run", "gather"]


@dataclass(frozen=True)
class ClaimContext:
    """What a claim may read besides the container: the shared environment and the runs of any container."""

    environment: Environment
    enabled_codes: frozenset[str]
    runs_of: Callable[[Container], Runs]

    # The runs of neighbors that share a declared type, which only the rule that separates them reads.
    typed_runs_of: Callable[[Container], Runs]
    receivers_of: Callable[[Container], ReceiverGroups]
    dependent_bindings_of: Callable[[Container], DependentBindingGroups]
    protected_sections_of: Callable[[Container], frozenset[int]]

    # Joins already held by strong keepers, including the bounded preview of run-border readers;
    # the rules asked after every keeper read the joins of every keeper.
    is_kept: Callable[[int], bool]

    # Tells whether the keeper of a code holds the gap, unless a noqa comment silences it there; it reads the keepers
    # that read no rule, which are asked first.
    is_held_by: Callable[[str, int], bool]

    # Tells whether a separating rule asks for a blank line at the gap, which only a rule that reads others may call.
    is_claimed_by_others: Callable[[int], bool]

    # Tells whether a comment line is a region marker that ZA3401 judges, so the gaps beside it are that rule's.
    is_region_marker: Callable[[int], bool]

    # What a claim keeps from one gap to the next of the container it judges.
    memo: dict[str, object]


# Tells whether a rule asks for a blank line at the gap between `units[index]` and `units[index + 1]`.
Claim = Callable[[Container, int, ClaimContext], bool]


class Claimant(Protocol):
    """What the session reads of a rule, so the analysis depends on no rule."""

    @property
    def code(self) -> str:
        """The code the owned gaps are keyed by."""
        ...

    @property
    def claim(self) -> Claim | None:
        """The question the rule asks of a gap, or None for a rule the session does not ask."""
        ...

    @property
    def role(self) -> Role:
        """What the rule does at a gap it owns."""
        ...

    @property
    def transfers_separation(self) -> bool:
        """Tells whether a kept pair preserves separation above its group."""
        ...

    @property
    def removes_group(self) -> bool:
        """Tells whether one finding removes the eligible inner gaps of its owned group."""
        ...

    @property
    def family(self) -> Family | None:
        """The family of runs the rule groups, or None for a rule that groups none."""
        ...

    @property
    def reads_others(self) -> bool:
        """Tells whether the rule reads the claims of the other rules, so it is asked after them."""
        ...

    @property
    def restrictions(self) -> frozenset[Restriction]:
        """The restricted gaps the rule may ask for."""
        ...


@dataclass(frozen=True)
class OwnedGap:
    """A gap a rule owns and reports."""

    container: Container
    index: int
    group_indices: tuple[int, ...] = ()

    # The blank lines ZA3401 or ZA3403 writes in the gap, which it owns before any other rule; empty for the others.
    blank_lines: tuple[BlankLine, ...] = ()

    @property
    def gap(self) -> Gap:
        """The gap between the two units."""
        return self.container.gaps[self.index]

    @property
    def following(self) -> Unit:
        """The unit below the gap."""
        return self.container.units[self.index + 1]


@dataclass(frozen=True)
class _Runs:
    """Cached container readers shared by native runs and relationship claims."""

    base: Callable[[Container], Runs]
    typed: Callable[[Container], Runs]
    receivers: Callable[[Container], ReceiverGroups]
    dependent_bindings: Callable[[Container], DependentBindingGroups]
    protected_sections: Callable[[Container], frozenset[int]]


def _asks(rule: Claimant, gap: Gap) -> bool:
    return not gap.is_joined and (gap.restriction is None or gap.restriction in rule.restrictions)


# Reads the gaps each rule asks for in a container, by rule code, before they are given to owners.
ClaimsObserver = Callable[[Container, dict[str, list[bool]]], None]

# Tells whether a noqa comment silences the rule of a code at the gap of a container with the given index.
Silenced = Callable[[str, Container, int], bool]


def _merge(into: list[bool], flags: Sequence[bool]) -> None:
    into[:] = [taken or flag for taken, flag in zip(into, flags, strict=True)]


class _ClaimReader:
    """Asks the enabled rules about the gaps of one container in phases, each phase reading the ones before it."""

    def __init__(
        self,
        container: Container,
        enabled: Sequence[Claimant],
        environment: Environment,
        runs: _Runs,
        silenced: Silenced,
        is_region_marker: Callable[[int], bool],
    ) -> None:
        size = len(container.gaps)

        self.is_region_marker = is_region_marker
        self.container = container
        self.enabled = enabled
        self.environment = environment
        self.runs = runs
        self.silenced = silenced
        self.codes = frozenset(rule.code for rule in enabled)
        self.memo: dict[str, object] = {}
        self.claimed: dict[str, list[bool]] = {}

        # The gaps a keeper holds, and the ones whose kept pair moves a displaced separation above its group.
        self.kept = [False] * size
        self.transferable = [False] * size

        # The joins a jump stanza may reach through: those of the strong keepers and the previewed late keepers.
        self.prospective = [False] * size

        # The gaps the independent separators ask for, and the ones every separator asks for.
        self.union = [False] * size
        self.everything = [False] * size
        self.asked_by_rule: dict[str, list[bool]] = {}

        separating = [rule for rule in enabled if rule.role == "separate"]

        self.independent = [rule for rule in separating if not rule.reads_others]
        self.dependent = [rule for rule in separating if rule.reads_others]
        self.late_keepers = [rule for rule in enabled if rule.role == "keep" and rule.reads_others]

    def ask(self, rule: Claimant, is_claimed_by_others: Callable[[int], bool], memo: dict[str, object]) -> list[bool]:
        context = ClaimContext(
            self.environment,
            self.codes,
            self.runs.base,
            self.runs.typed,
            self.runs.receivers,
            self.runs.dependent_bindings,
            self.runs.protected_sections,
            self.prospective.__getitem__,
            self.is_held_by,
            is_claimed_by_others,
            self.is_region_marker,
            memo,
        )

        claim = rule.claim

        return [
            claim is not None and _asks(rule, gap) and claim(self.container, index, context)
            for index, gap in enumerate(self.container.gaps)
        ]

    def is_held_by(self, code: str, index: int) -> bool:
        flags = self.claimed.get(code)
        return flags is not None and flags[index]

    def hold(self, rule: Claimant, flags: list[bool]) -> list[bool]:
        """Leaves out each gap where a `# noqa` silences the keeper, so the gap is judged as if the keeper were off."""
        return [flag and not self.silenced(rule.code, self.container, index) for index, flag in enumerate(flags)]

    def read_keepers(self, keepers: Sequence[Claimant], is_claimed_by_others: Callable[[int], bool]) -> None:
        for rule in keepers:
            held = self.hold(rule, self.ask(rule, is_claimed_by_others, self.memo))
            self.claimed[rule.code] = held

            _merge(self.kept, held)

            if rule.transfers_separation:
                _merge(self.transferable, held)

    def read_separators(self, rules: Sequence[Claimant]) -> None:
        for rule in rules:
            asked = self.ask(rule, self.union.__getitem__, self.memo)
            flags = [flag and not stays for flag, stays in zip(asked, self.kept, strict=True)]

            self.asked_by_rule[rule.code] = asked
            self.claimed[rule.code] = flags

            _merge(self.everything, flags)

            # A separator that reads others sees the ones asked before it too, in the order of the rules.
            _merge(self.union, flags)

    def preview_late_keepers(self) -> None:
        """
        Shows a separator that reads others the joins of the late keepers before those keepers read every separator.

        The preview reads with a memo of its own, so the final read judges its candidates against every separator.
        """
        for rule in self.late_keepers:
            _merge(self.prospective, self.hold(rule, self.ask(rule, self.union.__getitem__, {})))

        # The independent separators read the previewed joins again, from the same cached container readers.
        self.union[:] = [False] * len(self.union)
        self.everything[:] = [False] * len(self.everything)

        self.read_separators(self.independent)

    def settle_separators(self) -> dict[str, set[int]]:
        """Drops each separating claim at a kept gap, and lists the upper edges its displaced claims move to."""
        size = len(self.container.gaps)

        # Each kept chain shares one upper edge, computed once so long chains stay linear.
        edges: list[int | None] = [None] * size

        for index in range(size):
            if self.transferable[index]:
                edges[index] = edges[index - 1] if index > 0 and self.transferable[index - 1] else index - 1

        self.everything[:] = [False] * size
        transfers: dict[str, set[int]] = {}

        for rule in (*self.independent, *self.dependent):
            asked = self.asked_by_rule[rule.code]
            flags = [flag and not stays for flag, stays in zip(asked, self.kept, strict=True)]

            self.claimed[rule.code] = flags
            _merge(self.everything, flags)

            transfers[rule.code] = {
                edge
                for index, flag in enumerate(asked)
                if flag and self.transferable[index] and (edge := edges[index]) is not None and edge >= 0
            }

        return transfers

    def apply_transfers(self, transfers: dict[str, set[int]]) -> None:
        """Moves each displaced claim to the upper edge of its kept group while no keeper or comment holds it."""
        run_keepers = [rule for rule in self.enabled if rule.role == "keep-run"]

        for rule in (*self.independent, *self.dependent):
            for index in transfers[rule.code]:
                gap = self.container.gaps[index]

                if (
                    not self.kept[index]
                    and not gap.has_comment
                    and _asks(rule, gap)
                    and not any(self.claimed[keeper.code][index] for keeper in run_keepers)
                ):
                    self.claimed[rule.code][index] = True
                    self.everything[index] = True

    def read_yielding(self, role: Role) -> None:
        """Asks the rules of a role that yields every gap a separating rule asks for."""
        for rule in (rule for rule in self.enabled if rule.role == role):
            self.claimed[rule.code] = self.hold(rule, self.ask(rule, self.everything.__getitem__, self.memo))


def _read_claims(
    container: Container,
    enabled: Sequence[Claimant],
    environment: Environment,
    runs: _Runs,
    silenced: Silenced,
    is_region_marker: Callable[[int], bool],
) -> dict[str, list[bool]]:
    reader = _ClaimReader(container, enabled, environment, runs, silenced, is_region_marker)

    # A strong keeper wins its gap, so no separating rule sees that gap as asked for.
    strong = [rule for rule in enabled if rule.role == "keep" and not rule.reads_others]

    reader.read_keepers(strong, reader.kept.__getitem__)
    reader.prospective[:] = reader.kept
    reader.read_separators(reader.independent)

    if reader.dependent and reader.late_keepers:
        reader.preview_late_keepers()

    reader.read_separators(reader.dependent)

    # A keeper that reads run borders judges them after the separating claims exist.
    reader.read_keepers(reader.late_keepers, reader.everything.__getitem__)
    reader.prospective[:] = reader.kept
    transfers = reader.settle_separators()

    # Run keepers judge the original borders, before a displaced claim can take their upper gap.
    reader.read_yielding("keep-run")
    reader.apply_transfers(transfers)

    # Gathering judges the final borders; otherwise a loose group could erase the edge the next pass writes.
    reader.read_yielding("gather")

    return reader.claimed


def _removes_components(rule: Claimant) -> bool:
    """Tells whether a finding of the rule removes the blank lines of its whole component, not of its own gap."""
    return rule.removes_group or rule.role == "gather"


def _find_removal_groups(
    container: Container, keepers: Sequence[Claimant], claimed: dict[str, list[bool]]
) -> dict[int, tuple[int, ...]]:
    """Finds each grouped remover's contiguous owned components once, including their already-tight edges."""
    if not any(_removes_components(rule) for rule in keepers):
        return {}

    owners = [
        next((rule for rule in keepers if claimed[rule.code][index]), None) for index in range(len(container.gaps))
    ]

    groups: dict[int, tuple[int, ...]] = {}
    start = 0

    while start < len(owners):
        owner = owners[start]

        if owner is None or not _removes_components(owner):
            start += 1
            continue

        end = start + 1

        while end < len(owners) and owners[end] is owner:
            end += 1

        indices = tuple(index for index in range(start, end) if container.gaps[index].blank_lines)
        groups.update((index, indices) for index in indices)
        start = end

    return groups


def analyze(
    source: SourceFile,
    enabled: Sequence[Claimant],
    options: Options,
    *,
    pair: Claimant | None,
    two_unit_rules: Sequence[Claimant],
    silenced: Silenced,
    observer: ClaimsObserver | None = None,
    removed_lines: frozenset[int] | None = None,
    unpadded_lines: frozenset[int] | None = None,
) -> dict[str, list[OwnedGap]]:
    """
    Reads the file once and returns the gaps each rule owns, keyed by rule code.

    The enabled rules come in the order that decides which of them reports a gap several ask for,
    and `pair` is the rule that removes the blank line of a pair, or None while it is off.
    While it is off, the enabled `two_unit_rules` alone judge such a pair.
    `silenced` tells where a `# noqa` silences a keeper or the pair, which then leaves the gap as if it were off there.
    `observer` sees the claims of each container the enabled rules judge, so a test can read what a rule asks.
    `removed_lines` holds the lines of the empty regions ZA3407 takes away, or is None while it is off.
    `unpadded_lines` holds the blank lines ZA3404 takes from inside the suppression blocks, or is None while it is off.
    The rule claims no gap, so a gap is read as its removal leaves it.
    """
    families = frozenset(rule.family for rule in enabled if rule.family is not None)
    codes = frozenset(rule.code for rule in enabled)

    environment = Environment(
        options=options,
        families=families,
        receiver_calls=bool(options.receiver_roots) and not codes.isdisjoint(RECEIVER_CONSUMERS),
        receiver_separation=bool(options.receiver_roots) and "ZA3010" in codes,
        type_names=read_type_names(source.tree) if "ZA3063" in codes else frozenset(),
    )

    receivers_by_container: dict[int, tuple[Container, ReceiverGroups]] = {}

    def receivers_of(container: Container) -> ReceiverGroups:
        return _cached(
            receivers_by_container, id(container), container, lambda: find_receiver_groups(container, options)
        )

    bindings_by_container: dict[int, tuple[Container, DependentBindingGroups]] = {}

    def dependent_bindings_of(container: Container) -> DependentBindingGroups:
        return _cached(
            bindings_by_container, id(container), container, lambda: find_dependent_binding_groups(container)
        )

    sections_by_container: dict[int, tuple[Container, frozenset[int]]] = {}

    def protected_sections_of(container: Container) -> frozenset[int]:
        def read() -> frozenset[int]:
            sections = receivers_of(container).sections if "ZA3064" in codes else frozenset()

            if "ZA3061" in codes:
                sections |= dependent_bindings_of(container).sections

            return sections

        return _cached(sections_by_container, id(container), container, read)

    runs_by_container: dict[tuple[int, bool], tuple[Container, Runs]] = {}

    def runs_for(typed: bool) -> Callable[[Container], Runs]:
        def runs_of(container: Container) -> Runs:
            def read() -> Runs:
                borders = receivers_of(container).borders if environment.receiver_separation else frozenset()

                borders |= protected_sections_of(container)

                return find_runs(container, environment, typed=typed, borders=borders)

            return _cached(runs_by_container, (id(container), typed), container, read)

        return runs_of

    runs = _Runs(
        runs_for(typed=False), runs_for(typed=True), receivers_of, dependent_bindings_of, protected_sections_of
    )

    owned: dict[str, list[OwnedGap]] = {}

    # The gap below a function docstring is no gap of a pair, so the rule that owns it judges it.
    docstring_rules = [rule for rule in enabled if "function-docstring" in rule.restrictions]
    marking = REGION_CODE in codes
    suppressions = read_suppressions(source)

    # A block a suppression rule judges ends at its closing comment, so the comments below it lead the unit below.
    cuts = bool(suppressions.regions) and (SUPPRESSION_CODE in codes or unpadded_lines is not None)
    marker_families = _read_marker_families(source, options, marking=marking, suppressing=SUPPRESSION_CODE in codes)

    # A closing region marker directly below a closing comment stays with it, whether or not the region rule is on.
    held = frozenset(read_regions(source).opener_by_end)
    closers = suppressions.opener_by_end if cuts else {}

    # The markers of an empty region are left to ZA3407 while it is on, which takes the region away.
    skip = removed_lines or frozenset[int]()
    gone = unpadded_lines | skip if unpadded_lines else skip
    is_region_marker = read_regions(source).paired_lines.__contains__ if marking else frozenset[int]().__contains__

    for container in collect_containers(source, clauses=True, headers=True, skip=skip):
        if removed_lines:
            container = _read_removed_gaps(source, container, removed_lines)

        if unpadded_lines:
            container = _read_unpadded_gaps(source, container, unpadded_lines, gone)

        if cuts:
            container = _cut_at_closers(source, container, suppressions, held, skip)

        for _, markers in marker_families:
            container = _open_marker_gaps(source, container, markers, skip, (closers, held))

        # ZA3401 and ZA3403 own only the lines they write, so another rule still writes its own blank line in a gap.
        for code, markers in marker_families:
            _own_marked_gaps(source, container, code, markers, skip, owned)

        judging: Sequence[Claimant] = [rule for rule in enabled if rule.code not in MARKER_CODES]
        pair_index = find_two_unit_gap(container)

        if pair_index is not None:
            pair_gap = container.gaps[pair_index]

            # A pair that a noqa comment silences at its gap is off there, so the other two-unit rules judge it.
            judge = None if pair is None or silenced(pair.code, container, pair_index) else pair

            if judge is not None and pair_gap.is_blank and len(pair_gap.blank_lines) > 0:
                owned.setdefault(judge.code, []).append(OwnedGap(container, pair_index))

            if judge is not None or not two_unit_rules:
                if docstring_rules and pair_index > 0:
                    claimed = _read_claims(container, docstring_rules, environment, runs, silenced, is_region_marker)
                    _own_gaps(container, docstring_rules, claimed, owned)

                continue

            judging = [rule for rule in enabled if rule in two_unit_rules or rule in docstring_rules]

        claimed = _read_claims(container, judging, environment, runs, silenced, is_region_marker)

        if observer is not None:
            observer(container, claimed)

        _own_gaps(container, judging, claimed, owned)

    for code, markers in marker_families:
        if edge := read_edge_blank_lines(source, markers, skip, read_head_last_line(source, skip)):
            owned.setdefault(code, []).append(OwnedGap(_FILE_EDGES, 0, blank_lines=edge))

    return owned


def _cached(
    cache: dict[_Key, tuple[Container, _Value]], key: _Key, container: Container, read: Callable[[], _Value]
) -> _Value:
    """
    Reads the value a cache keyed by the identity of a container holds for it, or reads and stores it.

    The entry holds the container, so no container made later in the same analysis can take its identity
    and read a value that belongs to another container.
    """
    entry = cache.get(key)

    if entry is None or entry[0] is not container:
        entry = cache[key] = (container, read())

    return entry[1]


def _read_marker_families(
    source: SourceFile, options: Options, *, marking: bool, suppressing: bool
) -> list[tuple[str, MarkerSet]]:
    """
    Reads the markers each enabled marker rule pads, keyed by the rule's code.

    No blank line goes between two markers whether or not the other rule is on,
    as ZA0401 writes no blank line beside a `#pragma` and ZA0403 none beside a `#region`,
    so the gap between the two stays as written.
    Only a paired suppression comment or region marker counts: one that pairs with none is an ordinary comment,
    which moves with the marker beside it.
    While the region rule is off, a region marker moves with a suppression comment as any comment does.
    """
    regions = read_regions(source)
    suppressions = read_suppressions(source)
    region_lines = regions.paired_lines if marking else frozenset[int]()
    suppression_lines = suppressions.paired_lines

    families: list[tuple[str, MarkerSet]] = []

    if marking:
        families.append((REGION_CODE, MarkerSet(regions, options.region_padding, region_lines | suppression_lines)))

    if suppressing:
        neighbors = (regions.paired_lines if marking else frozenset[int]()) | suppression_lines
        fixed = frozenset[int]() if marking else regions.paired_lines

        # Even a marker the formatter protects stays next to the boundary of a padded block.
        fixed |= frozenset(
            line for line in regions.marker_lines | suppressions.marker_lines if source.in_fmt_region(line)
        )

        markers = MarkerSet(
            suppressions, options.suppression_block_padding, neighbors, is_suppression=True, fixed=fixed
        )

        families.append((SUPPRESSION_CODE, markers))

    return families


def _cut_at_closers(
    source: SourceFile, container: Container, suppressions: Regions, held: frozenset[int], skip: frozenset[int]
) -> Container:
    """
    Reads the comments that lead a unit from below the last closing comment of a suppression block among them.

    The closing comment ends the block above, so a rule that writes a blank line above the comments writes it below
    the closing comment, outside the block, where the suppression rules leave it.
    The lines in `held` are closing region markers no blank line goes above while they stand directly below a closing
    comment, so the comments are read from below them, as ZA0016 writes no blank line above an `#endregion`.
    The lines in `skip` are the empty regions ZA3407 takes away, so the comments are read as the removal leaves them.
    """
    if container.kind not in (*UNIT_KINDS, "match"):
        return container

    openers = suppressions.opener_by_end
    gaps = list(container.gaps)

    for index, gap in enumerate(gaps):
        lines = {comment.line for comment in gap.lead_comments}
        floor = container.units[index if gap.restriction == "module-header" else index + 1].last_line

        # The file header takes its blank line directly below it, above a block that opens below it.
        lead = sorted(line for line in lines if line in openers and openers[line] <= floor)
        if gap.is_joined or not lead:
            continue

        closer = lead[-1]

        while closer + 1 in held and closer + 1 in lines:
            closer += 1

        kept = tuple(comment for comment in gap.lead_comments if comment.line > closer and comment.line not in skip)
        insert_line = kept[0].line if kept else container.units[index + 1].first_line
        between = range(closer + 1, insert_line)

        gaps[index] = replace(
            gap,
            lead_comments=kept,
            insert_line=insert_line,
            is_blank=any(source.is_whitespace_line(number) and number not in skip for number in between),
        )

    return replace(container, gaps=tuple(gaps)) if gaps != list(container.gaps) else container


def _read_removed_gaps(source: SourceFile, container: Container, empty: frozenset[int]) -> Container:
    """
    Reads a gap whose empty regions ZA3407 takes away as the gap the removal leaves.

    A rule that removes the blank lines of such a gap then owns it, and its finding settles the text in the one pass.
    A gap that keeps a comment is read from the first kept comment.
    """
    if container.kind not in (*UNIT_KINDS, "clause"):
        return container

    gaps = list(container.gaps)

    for index, gap in enumerate(gaps):
        previous = container.units[index].last_line
        following = container.units[index + 1].first_line
        lines = range(previous + 1, following)

        # A clause gap keeps the comments that are no empty region, and deletes the blank lines above the first of them.
        stop = next(
            (number for number in lines if not source.is_whitespace_line(number) and number not in empty),
            following,
        )

        removed = range(previous + 1, stop)
        blank = [number for number in removed if source.is_whitespace_line(number) and number not in empty]
        kept = stop < following
        in_clause = container.kind == "clause"

        # The comments below the file header that lead from inside a `# fmt: off` region the removal takes
        # lead from above it once the region goes, so the header gap is free.
        if gap.is_joined and gap.restriction == "module-header" and gap.insert_line in empty:
            lead, is_blank = _read_lead(source, previous, following, empty)
            insert_line = lead[0].line if lead else following

            if not source.in_fmt_region(insert_line):
                gaps[index] = replace(
                    gap, lead_comments=lead, insert_line=insert_line, is_blank=is_blank, is_joined=False
                )

            continue

        # A run that goes from below a kept comment leaves the comments above it leading the unit below.
        if (
            kept
            and not in_clause
            and not gap.is_joined
            and gap.restriction in (None, "function-docstring")
            and any(number in empty for number in range(stop, following))
        ):
            lead, is_blank = _read_lead(source, previous, following, empty)

            gaps[index] = replace(
                gap, lead_comments=lead, insert_line=lead[0].line if lead else following, is_blank=is_blank
            )

            continue

        if (
            gap.is_joined
            or gap.restriction not in (None, "function-docstring", "module-header")
            or not any(number in empty for number in removed)
            # A unit gap is read as the removal leaves it, which needs no blank line to remove.
            or not (blank or not in_clause)
            # A kept comment indented deeper than the keyword trails the block, so the clause rule reads below it.
            or (kept and in_clause and source.indent_width(stop) > source.indent_width(following))
        ):
            continue

        if kept and not in_clause:
            gaps[index] = replace(
                gap,
                lead_comments=tuple(comment for comment in gap.lead_comments if comment.line >= stop),
                insert_line=stop,
                # A blank line that survives the removal stands above the run or below it, among the kept comments.
                is_blank=bool(blank) or any(source.is_whitespace_line(number) for number in range(stop, following)),
            )

            continue

        if not blank:
            # A gap the removal empties is tight, so a rule that writes a blank line writes it above the unit below.
            gaps[index] = replace(gap, lead_comments=(), has_comment=False, is_blank=False, insert_line=following)
            continue

        gaps[index] = replace(
            gap,
            lead_comments=gap.lead_comments if kept else (),
            has_comment=kept,
            is_blank=True,
            insert_line=gap.insert_line if kept else following,
            blank_lines=removed,
        )

    return replace(container, gaps=tuple(gaps)) if gaps != list(container.gaps) else container


def _read_unpadded_gaps(
    source: SourceFile, container: Container, unpadded: frozenset[int], gone: frozenset[int]
) -> Container:
    """
    Reads a gap whose blank line ZA3404 takes from below an opening comment as the gap the removal leaves.

    The comments down to the opening comment then lead the unit below, so a rule that writes a blank line above them
    writes it in the same pass as the removal, and the text does not depend on the padding the block had.
    The set `gone` holds both the padding and the lines of empty regions ZA3407 takes away.
    A gap that only the padding of a `# fmt: off` block freezes is free once the removal takes that padding,
    so it is read as the gap beside a pylint block is.
    """
    if container.kind not in (*UNIT_KINDS, "match"):
        return container

    gaps = list(container.gaps)

    for index, gap in enumerate(gaps):
        previous = container.units[index].last_line
        following = container.units[index + 1].first_line

        # The file header takes its blank line directly below it, whatever blank line stands inside the block below it.
        if (
            (gap.is_joined and not _is_free_without(source, previous, following, gone))
            or gap.lead_comments
            or gap.restriction == "module-header"
            or following - 1 not in unpadded
        ):
            continue

        lead, is_blank = _read_lead(source, previous, following, gone)

        if lead:
            gaps[index] = replace(gap, lead_comments=lead, insert_line=lead[0].line, is_blank=is_blank, is_joined=False)

    return replace(container, gaps=tuple(gaps)) if gaps != list(container.gaps) else container


def _is_free_without(source: SourceFile, previous: int, following: int, gone: frozenset[int]) -> bool:
    """
    Tells whether the gap between two units holds only comments at the indent of the unit below or deeper,
    and none of its lines sits in a `# fmt: off` region, once the lines in `gone` are gone.
    """
    if following <= previous:
        return False

    indent = source.indent_width(following)

    for number in range(previous + 1, following):
        if number in gone or source.is_whitespace_line(number):
            continue

        comment = source.comments_by_line.get(number)
        if (
            comment is None
            or not comment.standalone
            or source.indent_width(number) < indent
            or source.in_fmt_region(number)
        ):
            return False

    return True


def _read_lead(
    source: SourceFile, previous: int, following: int, skip: frozenset[int]
) -> tuple[tuple[LeadComment, ...], bool]:
    """
    Reads the comments that lead the unit on `following` once the lines in `skip` are gone,
    and whether a blank line then stands above them.
    """
    indent = source.indent_width(following)
    above = following - 1

    lead: list[LeadComment] = []

    while above > previous:
        comment = source.comments_by_line.get(above)

        if above not in skip:
            if comment is None or not comment.standalone or source.indent_width(above) != indent:
                break

            lead.append(LeadComment(line=above, text=comment.text))

        above -= 1

    return tuple(reversed(lead)), above > previous and source.is_whitespace_line(above)


def _open_marker_gaps(
    source: SourceFile,
    container: Container,
    markers: MarkerSet,
    skip: frozenset[int],
    cut: tuple[dict[int, int], frozenset[int]],
) -> Container:
    """
    Reads each gap beside a marker as it stands once its rule has written its blank line above the comments of the gap.

    The blank line ZA3401 or ZA3403 writes there counts as written, so the rules that read stanzas see its split and no
    other rule asks for the same line.
    A blank line below a marker that ends the comments of a gap does not stand in for the one above them,
    so the text a fix writes does not depend on which finding comes first.
    `cut` holds the closing comments the comments are read from below, each with the line its block opens at,
    as `_cut_at_closers` reads them,
    and the closing region markers that stay with such a comment.
    """
    closers, held = cut

    regions = markers.blocks
    gaps = list(container.gaps)

    for index, gap in enumerate(gaps):
        if gap.is_joined:
            continue

        previous = container.units[index].last_line
        written = {blank.line for blank in read_blank_lines(source, markers, container, index, skip)}
        following = container.units[index + 1].first_line
        indent = source.indent_width(following)

        # A comment indented deeper than the unit below trails the block above, so the gap starts below it.
        start = (
            max(
                [previous]
                + [
                    number
                    for number in range(previous + 1, following)
                    if number in source.comments_by_line and source.indent_width(number) > indent
                ]
            )
            + 1
        )

        if gap.lead_comments:
            # A closing marker among the comments puts the blank line above them inside its region,
            # unless the region opens among them too.
            lead = {comment.line for comment in gap.lead_comments}
            closes = any(line in regions.opener_by_end and regions.opener_by_end[line] not in lead for line in lead)

            if not gap.is_blank and (
                gap.insert_line in written or (closes and any(start <= line <= following for line in written))
            ):
                gaps[index] = replace(gap, is_blank=True)
            elif opener := max(
                (line for line in lead if line in regions.opening_lines and line + 1 in written),
                default=None,
            ):
                # The blank line the rule writes below an opening marker sets the comments above it apart from the unit,
                # so they lead nothing, while another rule still writes its own line above them.
                kept = tuple(comment for comment in gap.lead_comments if comment.line > opener)
                gaps[index] = replace(gap, lead_comments=kept)

        if not gap.is_blank:
            continue

        # The comments below a closing comment lead the unit below, whatever blank line stands inside the block,
        # but below the file header the blank line goes above a block that opens below it.
        # A blank line between them and the comments that lead the unit is read the same way.
        floor = previous if gap.restriction == "module-header" else following

        closer = max(
            (number for number in range(start, following) if number in closers and closers[number] <= floor),
            default=None,
        )

        if closer is not None:
            while closer + 1 < following and closer + 1 in held:
                closer += 1

            start = closer + 1

        # The run of comments directly below, read past the empty regions that go.
        run: list[int] = []
        line = start

        while line < following and (line in skip or line in source.comments_by_line):
            # A blank line a marker rule writes below an opening marker in this pass cuts the run as a written one does.
            if run and line in written:
                break

            if line not in skip:
                run.append(line)

            line += 1

        if run and run[-1] in regions.paired_lines:
            # The blank line below a closing marker is the one its rule writes, so none is asked for above the comments.
            closes = run[-1] in regions.opener_by_end
            gaps[index] = replace(gaps[index], is_blank=closes or run[0] in written, insert_line=run[0])

    return replace(container, gaps=tuple(gaps)) if gaps != list(container.gaps) else container


def _own_marked_gaps(
    source: SourceFile,
    container: Container,
    code: str,
    markers: MarkerSet,
    skip: frozenset[int],
    owned: dict[str, list[OwnedGap]],
) -> None:
    """Gives ZA3401 or ZA3403 each gap of a container that it writes a blank line in."""
    for index in range(len(container.gaps)):
        blank_lines = read_blank_lines(source, markers, container, index, skip)

        if blank_lines:
            owned.setdefault(code, []).append(OwnedGap(container, index, blank_lines=blank_lines))


def _own_gaps(
    container: Container,
    judging: Sequence[Claimant],
    claimed: dict[str, list[bool]],
    owned: dict[str, list[OwnedGap]],
) -> None:
    """Gives each gap of a container to the first rule that asks for it, adding it to `owned` by the rule's code."""
    separators = [rule for rule in judging if rule.role == "separate"]
    keepers = [rule for rule in judging if rule.role != "separate"]
    removal_groups = _find_removal_groups(container, keepers, claimed)

    reported: set[int] = set()

    for index, gap in enumerate(container.gaps):
        if gap.is_joined or index in reported:
            continue

        # Blank lines are judged by the rules that remove them, and a tight gap by the rules that write one.
        if len(gap.blank_lines) > 0:
            candidates = keepers
        elif gap.is_blank:
            continue
        else:
            candidates = separators

        owner = next((rule for rule in candidates if claimed[rule.code][index]), None)

        if owner is not None:
            indices = removal_groups.get(index, ()) if _removes_components(owner) else ()
            owned.setdefault(owner.code, []).append(OwnedGap(container, index, indices))

            # A grouped keeper reports its component once; a gather rule reports every gap, each fixing the whole run.
            if owner.removes_group:
                reported.update(indices)
