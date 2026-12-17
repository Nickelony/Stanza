"""Reads the `# region` and `# endregion` comments of a file, which the region rules and the sibling rule share."""

from __future__ import annotations

import ast
import re

from dataclasses import dataclass
from functools import cached_property
from typing import Literal
from weakref import WeakKeyDictionary

from nickelony_stanza.analysis.model import UNIT_KINDS, Container
from nickelony_stanza.analysis.source import FMT_CODES, SourceFile, is_tool_directive, read_suppression
from nickelony_stanza.analysis.syntax import ends_with_definition, is_definition, is_import
from nickelony_stanza.options import RegionPadding

# The folding markers of VS Code for Python, `^\s*#\s*region\b` and `^\s*#\s*endregion\b`, read from the comment alone.
_MARKER = re.compile(r"#\s*(end)?region\b")

# A note after the name of a marker: a hash that stands apart from the name.
_NOTE = re.compile(r"(?:^|\s)#")

# The label of a `# fmt: off` or `# fmt: on` marker among the suppression comments.
_FMT_LABEL = ",".join(sorted(FMT_CODES))

# The restrictions of a gap where the rule that owns the gap writes the same blank line above the marker.
_PADDED_RESTRICTIONS = (None, "module-header", "class-docstring")


@dataclass(frozen=True)
class Marker:
    """A `# region` or `# endregion` comment that stands alone on its line, as the folding of an editor reads it."""

    line: int
    kind: Literal["start", "end"]

    # The text after the keyword with the space around it trimmed, which is the name of the region.
    label: str

    # The 0-based column right after the keyword, where the text of the name starts.
    keyword_end: int


@dataclass(frozen=True)
class Region:
    """A pair of markers: an opening marker and the closing marker that takes the nearest open region."""

    start: Marker
    end: Marker

    # True when nothing but other markers and blank lines stands between the two.
    is_empty: bool


@dataclass(frozen=True)
class Regions:
    """The markers of a file, read once so the rules that judge regions agree on which ones pair."""

    markers: tuple[Marker, ...]
    regions: tuple[Region, ...]

    # The line of every marker, which tells a marker from any other comment.
    marker_lines: frozenset[int]

    # The lines of the markers of each region; an opening marker with no closing one,
    # and a closing marker with no opening one, are left out.
    paired_lines: frozenset[int]

    # The lines of the empty regions, markers and blank lines inside, which ZA3407 takes away.
    empty_lines: frozenset[int]

    @cached_property
    def opener_by_end(self) -> dict[int, int]:
        return {block.end.line: block.start.line for block in self.regions}

    @cached_property
    def opening_lines(self) -> frozenset[int]:
        return frozenset(self.opener_by_end.values())

    @cached_property
    def paired_fmt_lines(self) -> frozenset[int]:
        """Only a paired formatter comment frees the gap at its boundary."""
        return frozenset(
            marker.line for marker in self.markers if marker.label == _FMT_LABEL and marker.line in self.paired_lines
        )


@dataclass(frozen=True)
class MarkerSet:
    """The pairs one rule pads, region markers or suppression comments, with what the rule reads around them."""

    blocks: Regions
    padding: RegionPadding

    # The lines a blank line never goes beside: the markers of both kinds that the enabled rules read.
    neighbors: frozenset[int]

    # True for the suppression blocks, whose own `# fmt: off` and `# fmt: on` lines are no text a formatter keeps.
    is_suppression: bool = False

    # The lines a blank line never goes beside that still move with an opening marker as other comments do:
    # the region markers, for the suppression rule while the region rule is off.
    fixed: frozenset[int] = frozenset()

    @cached_property
    def beside(self) -> frozenset[int]:
        return self.neighbors | self.fixed


@dataclass(frozen=True)
class BlankLine:
    """A blank line the region rule or the suppression rule writes above a line, and the marker it is written for."""

    line: int
    marker_line: int
    side: Literal["above", "below"]


@dataclass(frozen=True)
class EmptyRun:
    """The lines a run of empty regions takes, and the text that stays in their place."""

    first_line: int
    last_line: int

    # The 1-based line the removal starts at, how many lines it deletes and the line ending it writes, or an empty text.
    start: int
    count: int
    text: str


_cache: WeakKeyDictionary[SourceFile, Regions] = WeakKeyDictionary()


def _read_marker(source: SourceFile, line: int) -> Marker | None:
    comment = source.comments_by_line.get(line)
    if comment is None or not comment.standalone or line in source.string_lines:
        return None

    match = _MARKER.match(comment.text)
    if match is None:
        return None

    text = source.lines[line - 1]
    column = len(text) - len(text.lstrip(" \t\f"))

    return Marker(
        line=line,
        kind="start" if match.group(1) is None else "end",
        label=comment.text[match.end() :].strip(),
        keyword_end=column + match.end(),
    )


def read_regions(source: SourceFile) -> Regions:
    """Reads the markers of a file and pairs each closing marker with the innermost region still open."""
    known = _cache.get(source)
    if known is not None:
        return known

    markers = tuple(marker for comment in source.comments if (marker := _read_marker(source, comment.line)) is not None)
    marker_lines = frozenset(marker.line for marker in markers)
    protected = {number for number in marker_lines if source.in_fmt_region(number)}

    protected.update(start for start, _ in source.fmt_regions if start in marker_lines)

    open_starts: list[Marker] = []
    regions: list[Region] = []

    for marker in markers:
        if marker.kind == "start":
            open_starts.append(marker)
            continue

        if open_starts:
            start = open_starts.pop()
            if start.line in protected or marker.line in protected:
                continue

            is_empty = all(
                (number in marker_lines and number not in protected) or source.is_whitespace_line(number)
                for number in range(start.line + 1, marker.line)
            )

            regions.append(Region(start, marker, is_empty))

    regions.sort(key=lambda region: region.start.line)

    read = Regions(
        markers=markers,
        regions=tuple(regions),
        marker_lines=marker_lines,
        paired_lines=frozenset(line for region in regions for line in (region.start.line, region.end.line)),

        empty_lines=frozenset(
            line for region in regions if region.is_empty for line in range(region.start.line, region.end.line + 1)
        ),
    )

    _cache[source] = read

    return read


_suppression_cache: WeakKeyDictionary[SourceFile, Regions] = WeakKeyDictionary()


def _shares_block(source: SourceFile, start: Marker, end: Marker) -> bool:
    """
    Tells whether two comments stand at one indent with no code of an outer block between, so one body holds both.

    Only a line a statement or a clause keyword starts on counts:
    a continuation line or the inside of a string that spans lines may stand at any indent.
    """
    width = source.indent_width(start.line)
    if source.indent_width(end.line) != width:
        return False

    return all(
        number not in source.logical_line_starts
        or number in source.comments_by_line
        or source.indent_width(number) >= width
        for number in range(start.line + 1, end.line)
    )


def read_suppressions(source: SourceFile) -> Regions:
    """
    Reads the suppression comments of a file and pairs each closing one with the latest open one of the same codes.

    A pair is a suppression block: `# fmt: off` and `# fmt: on`, or `# pylint: disable=...` and `# pylint: enable=...`.
    Both stand alone on their lines, at one indent of one body.
    The label of a marker is its codes, sorted and joined by commas.
    """
    known = _suppression_cache.get(source)
    if known is not None:
        return known

    markers: list[Marker] = []

    for comment in source.comments:
        if comment.line in source.string_lines:
            continue

        suppression = read_suppression(comment.text) if comment.standalone else None

        if suppression is not None:
            kind, codes = suppression
            markers.append(Marker(line=comment.line, kind=kind, label=",".join(sorted(codes)), keyword_end=0))

    open_starts: list[Marker] = []
    blocks: list[Region] = []
    fmt_ends = dict(source.fmt_regions)

    for marker in markers:
        if marker.kind == "start":
            if marker.label != _FMT_LABEL or marker.line in fmt_ends:
                open_starts.append(marker)

            continue

        match = next(
            (
                start
                for start in reversed(open_starts)
                if start.label == marker.label and _shares_block(source, start, marker)
            ),

            None,
        )

        if match is not None:
            open_starts.remove(match)

            # Only the actual formatter boundaries may take padding inside protected text.
            # Pair pylint comments before checking them so a nested disable still takes its own enable.
            if marker.label == _FMT_LABEL:
                if fmt_ends[match.line] != marker.line:
                    continue
            elif source.in_fmt_region(match.line) or source.in_fmt_region(marker.line):
                continue

            blocks.append(Region(match, marker, is_empty=False))

    blocks.sort(key=lambda block: block.start.line)

    read = Regions(
        markers=tuple(markers),
        regions=tuple(blocks),
        marker_lines=frozenset(marker.line for marker in markers),
        paired_lines=frozenset(line for block in blocks for line in (block.start.line, block.end.line)),
        empty_lines=frozenset(),
    )

    _suppression_cache[source] = read

    return read


_Mode = Literal["free", "inside", "docstring"]


def read_blank_lines(
    source: SourceFile, markers: MarkerSet, container: Container, index: int, skip: frozenset[int]
) -> tuple[BlankLine, ...]:
    """
    Reads the blank lines the region rule or the suppression rule writes in the gap between two units.

    A blank line goes above the comments directly above an opening marker, and above a padded closing marker,
    and below a padded opening marker and below a closing marker.
    Nothing goes beside another marker, below the header of a block, below the marker that ends a block
    or where a formatter writes the blank lines.
    """
    gap = container.gaps[index]

    if container.kind not in UNIT_KINDS and container.kind not in ("header", "match", "clause"):
        return ()

    # A tool directive keeps a clause gap as written for the other rules,
    # and a suppression comment is one, so the suppression rule reads the gap on its own.
    # The region rule reads any other gap on its own too: it writes no line above the first marker below a header,
    # so the directive keeps its place there, and the `# fmt: off` and `# fmt: on` of a block leave the gap free.
    if (
        _is_joined(source, markers, container, index)
        if markers.is_suppression or container.kind != "clause"
        else gap.is_joined
    ):
        return ()

    # A formatter writes the blank lines beside a function or a class, so only a marker inside the body above is judged.
    # Pydocstyle forbids a blank line below the docstring of a function, so the marker right below it gets none above.
    # The gap before a clause keyword belongs to the clause rules, so only a marker inside the body above is judged.
    mode: _Mode = "free"

    if gap.restriction == "definition" or container.kind == "clause":
        mode = "inside"
    elif gap.restriction == "function-docstring":
        mode = "docstring"
    elif gap.restriction not in _PADDED_RESTRICTIONS:
        return ()

    following = container.units[index + 1]

    return _read_range(
        source,
        markers,
        container.units[index].last_line + 1,
        following.first_line - 1,
        source.indent_width(following.first_line),
        skip,
        mode,
        skip_above=container.kind == "header",
        unit_below=True,
    )


def _is_joined(source: SourceFile, markers: MarkerSet, container: Container, index: int) -> bool:
    """Tells whether no blank line can stand in a gap: the units share a line, code stands in it, or it is frozen."""
    previous, following = container.units[index], container.units[index + 1]
    if following.first_line <= previous.last_line:
        return True

    indent = source.indent_width(following.first_line)

    for number in range(previous.last_line + 1, following.first_line):
        if source.is_whitespace_line(number):
            continue

        comment = source.comments_by_line.get(number)
        if comment is None or not comment.standalone or source.indent_width(number) < indent:
            return True

    return _is_frozen(source, markers, previous.last_line + 1, following.first_line - 1)


def _is_frozen(
    source: SourceFile, markers: MarkerSet, first: int, last: int, skip: frozenset[int] = frozenset()
) -> bool:
    """
    Tells whether a line from `first` to `last` sits in text a formatter is told to leave alone.

    The `# fmt: off` and `# fmt: on` of a suppression block mark its own edges, so a range that holds one is free
    for both rules, and the lines in `skip`, an empty region that is about to go, are read as gone.
    """
    lines = [number for number in range(first, last + 1) if number not in skip]
    fmt_lines = read_suppressions(source).paired_fmt_lines
    if any(number in fmt_lines for number in lines):
        return False

    return any(source.in_fmt_region(number) for number in lines)


def read_edge_blank_lines(
    source: SourceFile, markers: MarkerSet, skip: frozenset[int], head_last_line: int
) -> tuple[BlankLine, ...]:
    """
    Reads the blank lines the region rule or the suppression rule writes at the two ends of a file, where no gap stands.

    The markers above the first statement take a blank line below them,
    and the markers after the last one take a blank line above them.
    `head_last_line` is the last line of the preamble or the header comments, 0 without them.
    """
    body = source.tree.body
    if not body or not markers.blocks.paired_lines:
        return ()

    found: list[BlankLine] = []
    first, last = body[0], body[-1]

    # A shebang, an encoding line or the header comments are a unit of their own,
    # so the gap below them holds the markers that follow.
    if head_last_line == 0 and not is_definition(first):
        found.extend(
            _read_range(
                source,
                markers,
                1,
                _first_line_of(first) - 1,
                source.indent_width(_first_line_of(first)),
                skip,
                "free",
                skip_above=True,
                unit_below=True,
            )
        )

    found.extend(
        _read_range(
            source,
            markers,
            (last.end_lineno or last.lineno) + 1,
            len(source.lines),
            0,
            skip,
            "inside" if ends_with_definition(last) else "free",
            skip_above=False,
            unit_below=False,
        )
    )

    return tuple(found)


def _first_line_of(node: ast.stmt) -> int:
    """Reads the first line of a statement, which for a decorated definition is its first decorator."""
    decorators: list[ast.expr] = getattr(node, "decorator_list", [])
    return min([node.lineno, *(decorator.lineno for decorator in decorators)])


def _read_range(
    source: SourceFile,
    markers: MarkerSet,
    first: int,
    last: int,
    indent: int,
    skip: frozenset[int],
    mode: _Mode,
    *,
    skip_above: bool,
    unit_below: bool,
) -> tuple[BlankLine, ...]:
    """
    Reads the blank lines beside the paired markers of the lines from `first` to `last`, which hold only comments.

    The lines in `skip` are an empty region that is about to go, so a marker looks past them for its neighbor.
    """
    regions = markers.blocks
    neighbors = markers.neighbors
    beside = markers.beside
    lines = [number for number in range(first, last + 1) if number in regions.paired_lines and number not in skip]
    if not lines or _is_frozen(source, markers, first, last, skip):
        return ()

    # A comment indented deeper than the unit below trails the unit above, as the end of a block does.
    trailing_end = max(
        (
            number
            for number in range(first, last + 1)
            if not source.is_whitespace_line(number) and source.indent_width(number) > indent
        ),

        default=0,
    )

    padded = markers.padding == "padded"

    found: dict[int, BlankLine] = {}

    for number in lines:
        width = source.indent_width(number)
        if mode == "inside" and not (number <= trailing_end and width > indent):
            continue

        opening = number in regions.opening_lines

        # The comments above that move with a marker: the trailing ones for a trailing marker, else the leading ones.
        floor = first if number <= trailing_end else trailing_end + 1

        if not skip_above and (padded or opening):
            # A fixed marker moves with an opening comment below it, but stays beside a closing comment.
            stops = neighbors if opening else beside
            top = number
            above = number - 1

            while True:
                while above in skip:
                    above -= 1

                if not (
                    above >= floor
                    and above in source.comments_by_line
                    and source.comments_by_line[above].standalone
                    and above not in stops
                    and source.indent_width(above) == width
                ):
                    break

                top = above
                above -= 1

            if (
                above >= first - 1
                and above >= 1
                and not (above >= first and (source.is_whitespace_line(above) or above in beside))
                and not (mode == "docstring" and above == first - 1)
            ):
                found.setdefault(top, BlankLine(top, number, "above"))

        if padded or not opening:
            below = number + 1

            while below in skip:
                below += 1

            if below > last:
                # The unit below stands at the indent of the range, so a marker that trails a block has none below it.
                writes = unit_below and width == indent
            else:
                writes = (
                    not (source.is_whitespace_line(below) or below in beside) and source.indent_width(below) >= width
                )

            if writes:
                found.setdefault(below, BlankLine(below, number, "below"))

    # The region rule writes no line inside a block a formatter leaves alone; only the suppression rule pads its edges.
    return tuple(found[line] for line in sorted(found) if markers.is_suppression or not source.in_fmt_region(line))


def _cut_directive(label: str) -> str:
    """Cuts the label of a marker at its first tool directive, which a closing marker does not repeat."""
    for hash_ in re.finditer("#", label):
        if is_tool_directive(label[hash_.start() :]):
            return label[: hash_.start()].strip()

    return label


def read_closing_name(region: Region) -> str | None:
    """Reads the name the closing marker of a region should carry, or None when the marker stays as written."""
    label = _cut_directive(region.start.label)
    closing = region.end.label

    # The text after the keyword is the name, so a closing marker keeps only a separate note: a space, then a hash.
    # A tool directive on the opening marker, such as a noqa comment, is not copied; other text is.
    if label == "" or closing == label or _NOTE.search(closing) is not None:
        return None

    return label


def read_empty_runs(source: SourceFile, regions: Regions, tight: Regions | None = None) -> list[EmptyRun]:
    """
    Groups the empty regions that only blank lines separate into runs, with the lines each run takes away.

    `tight` holds the suppression blocks whose inside ZA3404 keeps free of blank lines,
    so a run directly inside one leaves no blank line in its place.
    """
    runs: list[list[int]] = []

    for region in regions.regions:
        if not region.is_empty:
            continue

        first, last = region.start.line, region.end.line
        if runs and first <= runs[-1][1]:
            continue

        if runs and all(source.is_whitespace_line(number) for number in range(runs[-1][1] + 1, first)):
            runs[-1][1] = last
            continue

        runs.append([first, last])

    openers = tight.opening_lines if tight is not None else frozenset[int]()
    closers = frozenset(tight.opener_by_end) if tight is not None else frozenset[int]()

    return [_read_removal(source, first, last, openers, closers) for first, last in runs]


def _opens_block(source: SourceFile, number: int) -> bool:
    """Tells whether the code on a line ends with the colon that opens a block."""
    text = source.lines[number - 1]
    comment = source.comments_by_line.get(number)

    if comment is not None and not comment.standalone:
        text = text[: text.rfind(comment.text)]

    return text.rstrip().endswith(":")


def _read_removal(
    source: SourceFile, first_line: int, last_line: int, openers: frozenset[int], closers: frozenset[int]
) -> EmptyRun:
    """Reads the lines a run takes: its own, and the blank lines on both sides, one of which may stay."""
    count = len(source.lines)
    first, last = first_line - 1, last_line - 1
    above = first

    while above > 0 and source.is_whitespace_line(above):
        above -= 1

    below = last + 1

    while below < count and source.is_whitespace_line(below + 1):
        below += 1

    has_above = above > 0
    has_below = below < count

    # A line above that opens a block does not keep the blank line, which would stand right below the header.
    opens_block = has_above and _opens_block(source, above)
    hugs_block = above in openers or below + 1 in closers

    keeps_blank = (
        has_above and has_below and not opens_block and not hugs_block and (first - above) + (below - last - 1) > 0
    )

    return EmptyRun(
        first_line=first_line,
        last_line=last_line,
        start=above + 1,
        count=below - above,
        text=source.eol_before(first + 1) if keeps_blank else "",
    )


@dataclass(frozen=True)
class PaddingRemoval:
    """The blank lines directly inside a tight suppression block, below its opening comment or above its closing one."""

    marker_line: int

    # The 1-based first blank line and how many lines the removal deletes.
    start: int
    count: int


def _read_statement_edges(tree: ast.Module) -> tuple[dict[int, list[ast.stmt]], dict[int, list[ast.stmt]]]:
    """Reads every statement by its first line, a decorator included, and by its last line."""
    by_first: dict[int, list[ast.stmt]] = {}
    by_last: dict[int, list[ast.stmt]] = {}

    for node in ast.walk(tree):
        if isinstance(node, ast.stmt):
            by_first.setdefault(_first_line_of(node), []).append(node)
            by_last.setdefault(node.end_lineno or node.lineno, []).append(node)

    return by_first, by_last


def _outermost(source: SourceFile, nodes: list[ast.stmt], width: int) -> ast.stmt | None:
    """
    Picks the outermost statement of those that end on one line, if it starts at the indent of the comments.

    A statement that opens left of the comments holds them, as a function holds the block that ends its body,
    so it is left out.
    """
    inner = [node for node in nodes if source.indent_width(_first_line_of(node)) >= width]
    if not inner:
        return None

    outer = min(inner, key=lambda node: node.col_offset)

    return outer if source.indent_width(_first_line_of(outer)) == width else None


def read_padding_removals(source: SourceFile, markers: MarkerSet) -> list[PaddingRemoval]:
    """
    Reads the blank lines ZA3404 removes inside the tight suppression blocks.

    The blank lines go below an opening comment and above a closing one where a statement of the same body stands
    on their far side. A comment there, another directive or a function or class keeps them,
    as does text a formatter is told to leave alone.
    An import above a closing comment keeps them too, because Black writes a blank line below the last import.
    """
    if markers.padding != "tight" or not markers.blocks.regions:
        return []

    by_first, by_last = _read_statement_edges(source.tree)
    removals: list[PaddingRemoval] = []

    def is_code(number: int) -> bool:
        comment = source.comments_by_line.get(number)
        return comment is None or not comment.standalone

    for block in markers.blocks.regions:
        start, end = block.start.line, block.end.line

        width = source.indent_width(start)
        below = start + 1

        while below < end and source.is_whitespace_line(below):
            below += 1

        if (
            below > start + 1
            and below < end
            and is_code(below)
            and source.indent_width(below) == width
            and below in by_first
            and not is_definition(min(by_first[below], key=lambda node: node.col_offset))
            and not _is_frozen(source, markers, start, below - 1)
        ):
            removals.append(PaddingRemoval(start, start + 1, below - start - 1))

        above = end - 1

        while above > start and source.is_whitespace_line(above):
            above -= 1

        if (
            above < end - 1
            and above > start
            and is_code(above)
            and (outer := _outermost(source, by_last.get(above, []), width)) is not None
            and not ends_with_definition(outer)
            and not is_import(outer)
            and not _is_frozen(source, markers, above + 1, end)
        ):
            removals.append(PaddingRemoval(end, above + 1, end - above - 1))

    return removals
