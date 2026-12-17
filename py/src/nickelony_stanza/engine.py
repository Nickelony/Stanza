"""Finds the changes the enabled rules ask for, applies their fixes and checks the tree they write."""

from __future__ import annotations

import ast
import warnings

from collections.abc import Sequence
from dataclasses import dataclass, replace
from pathlib import Path

from nickelony_stanza.analysis.calls import ArgumentNames, CallCheck, NamedCall, find_named_calls
from nickelony_stanza.analysis.elements import collect_element_containers
from nickelony_stanza.analysis.lines import read_blank_runs, read_decorator_gaps
from nickelony_stanza.analysis.model import Container
from nickelony_stanza.analysis.projects import STDIN_PATH, Projects
from nickelony_stanza.analysis.regions import (
    MarkerSet,
    read_closing_name,
    read_empty_runs,
    read_padding_removals,
    read_regions,
    read_suppressions,
)
from nickelony_stanza.analysis.session import (
    MARKER_CODES,
    REGION_CODE,
    SUPPRESSION_PADDING_CODE,
    ClaimsObserver,
    OwnedGap,
    analyze,
)
from nickelony_stanza.analysis.source import SourceFile, parse
from nickelony_stanza.config import Config
from nickelony_stanza.noqa import Noqa
from nickelony_stanza.options import Options
from nickelony_stanza.rules import (
    CALL_RULES,
    ELEMENT_RULES,
    ELEMENT_TRIOS,
    KEEP_ORDER,
    OWNER_ORDER,
    PAIR_RULE,
    TWO_UNIT_RULES,
)
from nickelony_stanza.rules.base import Rule

MAX_PASSES = 10


class FixError(Exception):
    """A fix that would change what the program means, or that never settles."""


@dataclass(frozen=True)
class Edit:
    """A change of whole lines: delete some lines, then insert text before the first of them."""

    line: int
    delete: int
    insert: str


@dataclass(frozen=True)
class Insertion:
    """Text written into a line before the character at a 0-based column."""

    line: int
    column: int
    text: str


@dataclass(frozen=True)
class Replacement:
    """Text written in place of the characters of a line from a 0-based column up to another, the line ending kept."""

    line: int
    start: int
    end: int
    text: str


@dataclass(frozen=True)
class Finding:
    """A change a rule asks for, with its edits and any argument names they write."""

    line: int
    column: int
    rule: Rule
    message: str
    edits: tuple[Edit | Insertion | Replacement, ...]
    naming: ArgumentNames | None = None

    @property
    def group(self) -> tuple[str, int]:
        """Identifies a shared tuple without hashing its edits, keeping edits of different rules distinct."""
        return self.code, id(self.edits)

    @property
    def code(self) -> str:
        """The code of the rule that reports the finding."""
        return self.rule.code


@dataclass(frozen=True)
class FixResult:
    """The text after the fixes, and how many passes it took."""

    text: str
    passes: int


def _fixable(findings: Sequence[Finding], config: Config) -> list[Finding]:
    """Lists the findings a fix may write: those of the rules that no `report-only` entry keeps by hand."""
    return [finding for finding in findings if finding.code not in config.report_only]


def _call_checks(config: Config) -> list[tuple[str, CallCheck]]:
    codes = {rule.code for rule in config.rules}
    return [(rule.code, rule.check) for rule in CALL_RULES if rule.code in codes and rule.check is not None]


def _open_source(
    text: str, tree: ast.Module | None, config: Config, path: Path | None, projects: Projects
) -> SourceFile:
    """
    Reads a text, taking the tree the index holds for the same text of the same file instead of parsing it again.

    The call rules read the file through that tree, so the file keeps one tree and one scope table.
    """
    if tree is None and path is not None and _call_checks(config):
        held = projects.index_for(path).held_module(path, text)
        tree = None if held is None else held.tree

    return SourceFile(text, tree=tree)


def _create_gap_finding(
    source: SourceFile, rule: Rule, owned: OwnedGap, group_edits: dict[tuple[str, int, int], tuple[Edit, ...]]
) -> Finding:
    """
    Creates the finding of a gap a rule owns.

    The findings of one removal group share one tuple of edits, built once and kept in `group_edits`
    by the rule, the container and its first gap, so a run of n gaps builds n edits, not n squared.
    """
    gap = owned.gap
    column = source.indent_width(owned.following.first_line) + 1

    if rule.role != "separate":
        # A gap a comment silences was handed on, so it is no part of the group.
        indices = owned.group_indices or (owned.index,)
        key = (rule.code, id(owned.container), indices[0])
        edits = group_edits.get(key)

        if edits is None:
            edits = group_edits[key] = tuple(
                Edit(line=inner.blank_lines.start, delete=len(inner.blank_lines), insert="")
                for index in indices
                for inner in (owned.container.gaps[index],)
            )

        return Finding(gap.blank_lines.start, column, rule, rule.message, edits)

    edit = Edit(line=gap.insert_line, delete=0, insert=source.eol_before(gap.insert_line))

    # The file header reports on the unit below it, never on a comment line a directive could silence.
    line = owned.following.first_line if gap.restriction == "module-header" else gap.insert_line

    return Finding(line, column, rule, rule.message, (edit,))


def _create_region_findings(source: SourceFile, rule: Rule, owned: OwnedGap) -> list[Finding]:
    """Creates a finding for each blank line ZA3401 or ZA3403 writes in a gap, reported at its marker."""
    noun = "region marker" if rule.code == REGION_CODE else "suppression comment"

    return [
        Finding(
            blank.marker_line,
            source.indent_width(blank.marker_line) + 1,
            rule,
            f"Add a blank line {blank.side} this {noun}.",
            (Edit(line=blank.line, delete=0, insert=source.eol_before(blank.line)),),
        )
        for blank in owned.blank_lines
    ]


def _read_removed_lines(source: SourceFile, rule: Rule, noqa: Noqa) -> frozenset[int]:
    """Lists the lines of the empty regions ZA3407 takes away, leaving out the runs a noqa comment silences."""
    return frozenset(
        number
        for run in read_empty_runs(source, read_regions(source))
        if not noqa.silences(rule.code, *range(run.first_line, run.last_line + 1))
        for number in range(run.first_line, run.last_line + 1)
    )


def _read_unpadded_lines(source: SourceFile, rule: Rule, noqa: Noqa, options: Options) -> frozenset[int]:
    """Lists the blank lines ZA3404 removes inside the suppression blocks, but not in a block a noqa silences."""
    markers = MarkerSet(read_suppressions(source), options.suppression_block_padding, frozenset(), is_suppression=True)

    return frozenset(
        number
        for removal in read_padding_removals(source, markers)
        if not noqa.silences(rule.code, removal.marker_line)
        for number in range(removal.start, removal.start + removal.count)
    )


def _find_region_findings(source: SourceFile, rules: dict[str, Rule], noqa: Noqa, options: Options) -> list[Finding]:
    """
    Lists a finding for each run of empty regions ZA3407 removes and each closing marker ZA3405 names,
    and for the blank lines ZA3404 removes inside each suppression block.
    """
    regions = read_regions(source)
    findings: list[Finding] = []

    if "ZA3407" in rules:
        rule = rules["ZA3407"]

        # A run directly inside a tight block keeps no blank line, which ZA3404 would remove.
        tight = SUPPRESSION_PADDING_CODE in rules and options.suppression_block_padding == "tight"

        for run in read_empty_runs(source, regions, read_suppressions(source) if tight else None):
            if not noqa.silences(rule.code, *range(run.first_line, run.last_line + 1)):
                column = source.indent_width(run.first_line) + 1

                findings.append(
                    Finding(run.first_line, column, rule, rule.message, (Edit(run.start, run.count, run.text),))
                )

    if "ZA3405" in rules:
        rule = rules["ZA3405"]

        for region in regions.regions:
            name = read_closing_name(region)
            closing = region.end
            if name is None or noqa.silences(rule.code, closing.line):
                continue

            line = source.lines[closing.line - 1]
            end = len(line) - len(source.read_ending(line))
            edit = Replacement(closing.line, closing.keyword_end, end, f" {name}")

            findings.append(Finding(closing.line, source.indent_width(closing.line) + 1, rule, rule.message, (edit,)))

    if SUPPRESSION_PADDING_CODE in rules:
        rule = rules[SUPPRESSION_PADDING_CODE]
        padding = options.suppression_block_padding
        markers = MarkerSet(read_suppressions(source), padding, frozenset(), is_suppression=True)

        for removal in read_padding_removals(source, markers):
            if not noqa.silences(rule.code, removal.marker_line):
                column = source.indent_width(removal.marker_line) + 1
                deletion = Edit(removal.start, removal.count, "")

                findings.append(Finding(removal.marker_line, column, rule, rule.message, (deletion,)))

    return findings


def _find_element_findings(source: SourceFile, rules: dict[str, Rule], noqa: Noqa) -> list[Finding]:
    """
    Lists a finding for each gap between two elements of a list that an element rule owns.

    A gap with a multi-line element beside it belongs to the tight half of its pair while that half is on,
    and to the separating half otherwise; a gap between two single-line elements belongs to the single-line rule.
    A `# noqa` that silences the tight half at a gap hands the gap to the separating half.
    """
    if not any(rule.code in rules for rule in ELEMENT_RULES):
        return []

    findings: list[Finding] = []

    for container in collect_element_containers(source):
        separate, keep_multi, keep_single = ELEMENT_TRIOS[container.kind]

        for index, gap in enumerate(container.gaps):
            following = container.units[index + 1]
            is_multi_line = container.units[index].is_multi_line or following.is_multi_line
            column = source.indent_width(following.first_line) + 1

            if gap.is_joined:
                continue

            if gap.blank_lines:
                keeper = keep_multi if is_multi_line else keep_single
                line = gap.blank_lines.start

                if keeper.code in rules and not noqa.silences(keeper.code, line, following.first_line):
                    edit = Edit(line=line, delete=len(gap.blank_lines), insert="")
                    findings.append(Finding(line, column, keeper, keeper.message, (edit,)))
            elif not gap.is_blank and is_multi_line and separate.code in rules:
                line = gap.insert_line
                held = keep_multi.code in rules and not noqa.silences(keep_multi.code, line, following.first_line)

                if not held and not noqa.silences(separate.code, line, following.first_line):
                    edit = Edit(line=line, delete=0, insert=source.eol_before(line))
                    findings.append(Finding(line, column, separate, separate.message, (edit,)))

    return findings


def _find_decorator_findings(source: SourceFile, rule: Rule, noqa: Noqa) -> list[Finding]:
    """Lists a finding for each run of blank lines below a decorator, reported at its first blank line."""
    return [
        Finding(
            lines.start,
            source.indent_width(lines.stop) + 1,
            rule,
            rule.message,
            (Edit(line=lines.start, delete=len(lines), insert=""),),
        )
        for lines in read_decorator_gaps(source)
        if not noqa.silences(rule.code, lines.start, lines.stop)
    ]


def _edit_groups(findings: Sequence[Finding]) -> dict[tuple[str, int], tuple[Edit | Insertion | Replacement, ...]]:
    """Visits the edits of a loose run once, however many of its findings survive suppression."""
    return {finding.group: finding.edits for finding in findings}


def _find_collapse_findings(source: SourceFile, rule: Rule, noqa: Noqa, others: Sequence[Finding]) -> list[Finding]:
    """
    Lists a finding for each run of blank lines past its cap, which loses its first lines and keeps the last ones.

    A run that another finding writes into or removes is left to that finding, so no two edits take one line,
    and the next pass judges the run again.
    """
    touched: set[int] = set()

    for edits in _edit_groups(others).values():
        for edit in edits:
            if isinstance(edit, Edit):
                touched.update(range(edit.line - 1, edit.line + max(edit.delete, 1)))

    return [
        Finding(
            run.first_line,
            1,
            rule,
            rule.message,
            (Edit(line=run.first_line, delete=run.extra, insert=""),),
        )
        for run in read_blank_runs(source)
        if touched.isdisjoint(range(run.first_line, run.last_line + 1))
        and not noqa.silences(rule.code, run.first_line, run.last_line + 1)
    ]


def _is_kept(edit: Edit | Insertion | Replacement, deleted: set[tuple[int, int]]) -> bool:
    """Tells whether a removal writes a blank line that another rule deletes in the same range."""
    return isinstance(edit, Edit) and edit.insert != "" and (edit.line, edit.delete) in deleted


def _drop_overlaps(findings: list[Finding]) -> list[Finding]:
    """
    Drops the findings that touch a line ZA3407 removes, which the next pass judges again once the lines are gone.

    A removal also takes the blank lines beside its markers, so no other edit may write into those lines.
    """
    written = {edit.line for f in findings if f.code in MARKER_CODES for edit in f.edits if isinstance(edit, Edit)}

    removed = [
        (edit.line, edit.line + edit.delete)
        for f in findings
        if f.code == "ZA3407"
        for edit in f.edits
        if isinstance(edit, Edit)
    ]

    # A blank line ZA3401 or ZA3403 writes stands, and another rule that writes at the same line leaves it to that rule;
    # where both write one line, ZA3401's stands.
    by_region = {edit.line for f in findings if f.code == REGION_CODE for edit in f.edits if isinstance(edit, Edit)}
    groups = _edit_groups(findings)

    blocked = {
        key
        for key, edits in groups.items()
        if key[0] != REGION_CODE
        and any(
            isinstance(edit, Edit)
            and edit.delete == 0
            and (edit.line in by_region or (key[0] not in MARKER_CODES and edit.line in written))
            for edit in edits
        )
    }

    if not removed:
        return [f for f in findings if f.group not in blocked]

    # A rule that owns the gap a removal leaves deletes its blank line too, so the removal keeps none.
    deleted = {
        (edit.line, edit.delete)
        for key, edits in groups.items()
        if key not in blocked and key[0] != "ZA3407"
        for edit in edits
        if isinstance(edit, Edit) and edit.delete > 0 and edit.insert == ""
    }

    findings = [
        replace(
            f,

            edits=tuple(
                Edit(edit.line, edit.delete, "") if isinstance(edit, Edit) and _is_kept(edit, deleted) else edit
                for edit in f.edits
            ),
        )
        if f.code == "ZA3407"
        else f
        for f in findings
    ]

    def touches(edit: Edit | Insertion | Replacement) -> bool:
        low = edit.line
        high = edit.line + (max(edit.delete, 1) if isinstance(edit, Edit) else 1)

        return any(low < stop and high > start for start, stop in removed)

    blocked.update(key for key, edits in groups.items() if key[0] != "ZA3407" and any(touches(edit) for edit in edits))

    return [f for f in findings if f.group not in blocked]


def _create_call_finding(rule: Rule, named: NamedCall) -> Finding:
    line, column = named.opening

    names = named.naming.names

    edits = tuple(
        Insertion(anchor_line, anchor_column, f"{name}=")
        for (anchor_line, anchor_column), name in zip(named.anchors, names, strict=True)
    )

    return Finding(line, column + 1, rule, rule.message, edits, named.naming)


def _find_call_findings(
    source: SourceFile, config: Config, noqa: Noqa, path: Path | None, projects: Projects | None
) -> list[Finding]:
    checks = _call_checks(config)
    if not checks:
        return []

    rules = {rule.code: rule for rule in config.rules}
    index = (projects or Projects(config.options.source_roots)).index_for(path)

    findings: list[Finding] = []

    for named in find_named_calls(source, checks, config.options, path or STDIN_PATH, index):
        call = named.naming.call

        if not noqa.silences(named.code, named.opening[0], call.lineno, named.statement_line):
            findings.append(_create_call_finding(rules[named.code], named))

    return findings


def find_findings(
    source: SourceFile,
    config: Config,
    *,
    path: Path | None = None,
    projects: Projects | None = None,
    observer: ClaimsObserver | None = None,
) -> list[Finding]:
    """
    Reads the file once and lists a finding for each gap and call an enabled rule owns, silenced ones left out.

    The call rules resolve against `projects`, else against indexes made for this call alone.
    The `observer` sees the gaps each rule asks for in each container before an owner is chosen.
    """
    noqa = Noqa.read(source)

    # A keeper a comment silences hands its gap on, as a C# pragma does, so the other rules judge the gap.
    keepers = frozenset(rule.code for rule in (*OWNER_ORDER, *KEEP_ORDER) if rule.role != "separate")

    # A keeper silenced for the whole file is off, so the other rules judge the file as they do without it;
    # a separating rule silenced so only loses its findings.
    config = replace(
        config,
        rules=tuple(rule for rule in config.rules if rule.code not in keepers or not noqa.silences_file(rule.code)),
    )

    rules = {rule.code: rule for rule in config.rules}
    enabled = [rule for rule in (*OWNER_ORDER, *KEEP_ORDER) if rule.code in rules]

    findings: list[Finding] = []

    # A keeper that a noqa comment silences at a gap leaves that gap to the other rules, blank or tight.
    def silences(code: str, container: Container, index: int) -> bool:
        if code not in keepers:
            return False

        blank = container.gaps[index].blank_lines
        lines = (blank.start,) if blank else ()

        return noqa.silences(code, *lines, container.units[index + 1].first_line)

    gaps_by_code = analyze(
        source,
        enabled,
        config.options,
        pair=PAIR_RULE if PAIR_RULE.code in rules else None,
        two_unit_rules=[rule for rule in enabled if rule in TWO_UNIT_RULES],
        silenced=silences,
        observer=observer,
        removed_lines=_read_removed_lines(source, rules["ZA3407"], noqa) if "ZA3407" in rules else None,

        unpadded_lines=(
            _read_unpadded_lines(source, rules[SUPPRESSION_PADDING_CODE], noqa, config.options)
            if SUPPRESSION_PADDING_CODE in rules
            else None
        ),
    )

    # The edits of each removal group, which its findings share.
    group_edits: dict[tuple[str, int, int], tuple[Edit, ...]] = {}

    for code, gaps in gaps_by_code.items():
        for owned in gaps:
            if code in MARKER_CODES:
                findings.extend(
                    finding
                    for finding in _create_region_findings(source, rules[code], owned)
                    if not noqa.silences(code, finding.line)
                )

                continue

            finding = _create_gap_finding(source, rules[code], owned, group_edits)

            if not noqa.silences(code, finding.line, owned.following.first_line):
                findings.append(finding)

    findings.extend(_find_call_findings(source, config, noqa, path, projects))
    findings.extend(_find_region_findings(source, rules, noqa, config.options))
    findings.extend(_find_element_findings(source, rules, noqa))

    if "ZA3701" in rules:
        findings.extend(_find_decorator_findings(source, rules["ZA3701"], noqa))

    if "ZA3051" in rules:
        findings.extend(_find_collapse_findings(source, rules["ZA3051"], noqa, findings))

    return sorted(_drop_overlaps(findings), key=lambda finding: (finding.line, finding.code))


def lint(
    text: str,
    config: Config,
    *,
    tree: ast.Module | None = None,
    path: Path | None = None,
    projects: Projects | None = None,
) -> list[Finding]:
    """
    Lists the findings of a text, which must parse, and takes the tree of a caller that has already parsed it.

    The call rules use configured roots or detect them from `path` when given.
    A call is one run: without `projects`, it reads the project afresh, so it sees the files as they stand.
    A caller that checks several files passes one `Projects`, which reads each module once for all of them.
    """
    projects = projects or Projects(config.options.source_roots)
    return find_findings(_open_source(text, tree, config, path, projects), config, path=path, projects=projects)


def _position(edit: Edit | Insertion | Replacement) -> tuple[int, int]:
    """Orders the edits of a line so a change inside a line goes in before a line edit shifts the lines below it."""
    if isinstance(edit, Insertion):
        return (edit.line, edit.column)

    return (edit.line, edit.start) if isinstance(edit, Replacement) else (edit.line, -1)


def apply_edits(source: SourceFile, findings: Sequence[Finding]) -> str:
    """Applies the edits of the findings, last place first so the line numbers and the columns stay true."""
    lines = list(source.lines)
    edits = [edit for group in _edit_groups(findings).values() for edit in group]

    deleted = {
        number for edit in edits if isinstance(edit, Edit) for number in range(edit.line, edit.line + edit.delete)
    }

    for edit in sorted(edits, key=_position, reverse=True):
        if isinstance(edit, Insertion | Replacement):
            if edit.line in deleted:
                raise FixError(f"An insertion on line {edit.line} overlaps a line another fix deletes.")

            line = lines[edit.line - 1]

            if isinstance(edit, Replacement):
                lines[edit.line - 1] = line[: edit.start] + edit.text + line[edit.end :]
            else:
                lines[edit.line - 1] = line[: edit.column] + edit.text + line[edit.column :]
        else:
            lines[edit.line - 1 : edit.line - 1 + edit.delete] = [edit.insert] if edit.insert else []

    return "".join(lines)


def dump_expected_tree(tree: ast.Module, namings: Sequence[ArgumentNames]) -> str:
    """
    Dumps the tree a fix must write: the tree it read, with each named argument moved into a keyword of its call.

    The calls are changed in place for the dump and restored after it, because the index may hold the same tree.
    """
    saved = [(naming.call, naming.call.args, naming.call.keywords) for naming in namings]

    try:
        for naming in namings:
            call = naming.call
            moved = call.args[naming.start :]
            named = [ast.keyword(arg=name, value=value) for name, value in zip(naming.names, moved, strict=True)]

            call.args, call.keywords = call.args[: naming.start], [*named, *call.keywords]

        return ast.dump(tree)
    finally:
        for call, args, keywords in saved:
            call.args, call.keywords = args, keywords


def _compiles(text: str) -> bool:
    """Tells whether the compiler accepts a text, which it never runs."""
    with warnings.catch_warnings():
        warnings.simplefilter("ignore")

        try:
            compile(text, "<fixed>", "exec", dont_inherit=True)
        except SyntaxError:
            return False
        except RecursionError:
            return True

    return True


def check_tree(source: SourceFile, findings: Sequence[Finding], text: str) -> ast.Module:
    """
    Parses the fixed text, and refuses it unless its tree is the one the findings promise.

    The parser accepts what the compiler refuses, such as a keyword written twice, so a text that the compiler refuses
    is refused too, unless the file was beyond the compiler already, as a file with a `return` outside a function is.
    """
    try:
        tree = parse(text)
    except SyntaxError as error:
        raise FixError(f"A fix would write text that does not parse: {error}") from error

    namings = [finding.naming for finding in findings if finding.naming is not None]

    try:
        same = dump_expected_tree(source.tree, namings) == ast.dump(tree)
    except RecursionError as error:
        raise FixError("A fix wrote a tree too deeply nested to check, so the file is left as it was.") from error

    if not same:
        raise FixError("A fix would change the syntax tree.")

    if not _compiles(text) and _compiles(source.text):
        raise FixError("A fix would write text that does not compile.")

    return tree


def fix(
    text: str,
    config: Config,
    *,
    verify: bool = True,
    path: Path | None = None,
    projects: Projects | None = None,
) -> FixResult:
    """
    Applies fixes until no fixable finding remains, leaving the findings of report-only rules in place.

    Unless the caller passes verify=False, each pass checks the tree against the changes the fixes promise.

    Only a named argument changes the tree, moving into a keyword of the same call.
    A call is one run, whose passes share `projects`, else indexes that read the project afresh for this call.
    """
    projects = projects or Projects(config.options.source_roots)
    current = text

    tree: ast.Module | None = None
    passes = 0

    while passes < MAX_PASSES:
        source = _open_source(current, tree, config, path, projects)
        findings = _fixable(find_findings(source, config, path=path, projects=projects), config)
        if not findings:
            break

        current = apply_edits(source, findings)
        tree = check_tree(source, findings, current) if verify else None

        passes += 1

    # The loop ends on its limit, not on a clean pass, so the last pass may have been the one that settled the text.
    if passes == MAX_PASSES and _fixable(
        find_findings(SourceFile(current, tree=tree), config, path=path, projects=projects), config
    ):
        raise FixError(f"The fixes did not settle in {MAX_PASSES} passes.")

    return FixResult(current, passes)
