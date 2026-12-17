"""Reads a Python file once: its lines, its syntax tree and its comments."""

from __future__ import annotations

import ast
import re
import tokenize
import warnings

from bisect import bisect_left
from collections.abc import Iterator, Sequence
from dataclasses import dataclass
from functools import cached_property
from typing import Literal

_LINE = re.compile(r"[^\r\n]*(?:\r\n|\r|\n)|[^\r\n]+")
_COOKIE = re.compile(r"^[ \t\f]*#.*?coding[:=][ \t]*[-\w.]+")

# The one definition of a tool directive: a comment that addresses a type checker, a linter or a formatter.
_TOOL_DIRECTIVE = re.compile(
    r"#\s*(?:type:|noqa\b|pragma\b|fmt:|yapf:|pylint:|pyright:|pyre-|mypy:|isort:|flake8:|ruff:|nosec\b|noinspection\b|pytype:)",
    re.IGNORECASE,
)

# The spellings Black reads, which its `contains_fmt_directive` matches as a whole segment of a comment.
_FMT_OFF = frozenset({"# fmt: off", "# fmt:off", "# yapf: disable"})
_FMT_ON = frozenset({"# fmt: on", "# fmt:on", "# yapf: enable"})
_FMT_SKIP = frozenset({"# fmt: skip", "# fmt:skip"})
_FMT_CANCEL = _FMT_ON | _FMT_SKIP

# Pylint takes its pragma anywhere after a `#`, and reads the spelling as written, case included.
_PYLINT_NEXT_LINE = re.compile(r"pylint:\s*disable-next\b")

# Pyre reads `pyre-fixme` and `pyre-ignore` as the suppression of the line below them.
_PYRE_NEXT_LINE = re.compile(r"#\s*pyre-(?:fixme|ignore)(?![\w-])")

# A pylint pragma that turns messages off or on for the lines below it, alone in its comment but for a note after it.
_PYLINT_BLOCK = re.compile(r"#\s*pylint:\s*(disable|enable)\s*=\s*([\w-]+(?:\s*,\s*[\w-]+)*)\s*(?:#.*)?$")

# The directives that judge the whole file when they open it, above its first statement.
_FILE_DIRECTIVE = re.compile(
    r"#\s*(?:type:\s*ignore\b|mypy:|pyright:(?!\s*ignore\b)|pyre-(?:strict|unsafe|ignore-all-errors)\b|pytype:\s*skip-file\b|isort:\s*skip_file\b"
    r"|ruff:\s*(?:noqa|isort:\s*skip_file)\b|flake8:\s*noqa\b|pylint:\s*(?:skip-file\b|(?:disable|enable)\s*=))"
)

# The codes a `# fmt: off` and a `# fmt: on` pair by, which no pylint message name can spell.
FMT_CODES = frozenset({"fmt:"})

# Whether a suppression comment opens a block or closes one.
SuppressionKind = Literal["start", "end"]


def has_directive(comment: str, directives: frozenset[str]) -> bool:
    """
    Tells whether a comment holds one of the directives alone in a segment, as Black reads them.

    A segment is the whole comment, a part that a later `# ` starts, or a part between `;`.
    A spelling must match exactly.
    """
    text = comment if comment[1:2] in ("", " ", "!", ":", "#", "'") else "# " + comment[1:]

    segments = [
        text,
        *("# " + part.strip() for part in text.split("# ")[1:]),
        *("# " + part.strip() for part in text.strip("# ").split(";")),
    ]

    return any(segment in directives for segment in segments)


def parse(text: str) -> ast.Module:
    """Parses a text, without the warnings the compiler prints for an escape sequence or a literal."""
    with warnings.catch_warnings():
        warnings.simplefilter("ignore")
        return ast.parse(text)


def is_tool_directive(comment: str) -> bool:
    """Tells whether a comment is a tool directive, such as `# type: ignore`, `# noqa` or `# fmt: off`."""
    return _TOOL_DIRECTIVE.match(comment) is not None


def opens_fmt_region(comment: str) -> bool:
    """Tells whether a comment turns the formatter off, unless the same comment turns it on or skips a line."""
    return has_directive(comment, _FMT_OFF) and not has_directive(comment, _FMT_CANCEL)


def is_next_line_directive(comment: str) -> bool:
    """Tells whether a comment is a tool directive that looks forward, such as `# fmt: off` or `# pyre-fixme`."""
    return (
        opens_fmt_region(comment)
        or comment.strip() == "# isort: off"
        or _PYLINT_NEXT_LINE.search(comment) is not None
        or _PYRE_NEXT_LINE.match(comment) is not None
    )


def is_file_directive(comment: str) -> bool:
    """
    Tells whether a comment judges the whole file when it opens the file, such as `# type: ignore` or `# mypy: strict`.

    A pylint `disable` or `enable` above the first statement reaches to the end of the module, so it counts too,
    unless an `enable` closes it into a suppression block, which the caller tells apart.
    """
    return _FILE_DIRECTIVE.match(comment) is not None


def read_suppression(comment: str) -> tuple[SuppressionKind, frozenset[str]] | None:
    """
    Reads a comment as the opening or the closing comment of a suppression block, with the codes it pairs by.

    A block opens at `# fmt: off` and closes at `# fmt: on`, as Black reads them,
    or opens at `# pylint: disable=...` and closes at the `# pylint: enable=...` of the same messages.
    """
    if opens_fmt_region(comment):
        return "start", FMT_CODES

    if has_directive(comment, _FMT_ON):
        return "end", FMT_CODES

    match = _PYLINT_BLOCK.match(comment)
    if match is None:
        return None

    codes = frozenset(code.strip() for code in match.group(2).split(","))

    return ("start" if match.group(1) == "disable" else "end"), codes


def split_lines(text: str) -> list[str]:
    """Splits text at the line breaks the Python tokenizer knows, keeping each line ending."""
    return _LINE.findall(text)


def read_segment(lines: Sequence[str], node: ast.expr, *, prefix: bytes = b"") -> str | None:
    """Reads the text of a node from the lines of its file, as `ast.get_source_segment` does but without a split."""
    if node.end_lineno is None or node.end_col_offset is None:
        return None

    first, last = node.lineno - 1, node.end_lineno - 1
    encoded = lines[first].encode()
    if not encoded.startswith(prefix, node.col_offset):
        return None

    if first == last:
        return encoded[node.col_offset : node.end_col_offset].decode()

    head = encoded[node.col_offset :].decode()
    tail = lines[last].encode()[: node.end_col_offset].decode()

    return "".join([head, *lines[first + 1 : last], tail])


def generate_tokens(lines: Sequence[str]) -> Iterator[tokenize.TokenInfo]:
    """
    Tokenizes the lines of a file, a line that ends in a lone carriage return included.

    Before Python 3.12, `tokenize` ends a line only at a line feed and reads a lone carriage return as an error token,
    so each such line reaches it ending in a line feed. Both are one character, so every position stays.
    """
    feed = iter([f"{line[:-1]}\n" if line.endswith("\r") else line for line in lines])
    return tokenize.generate_tokens(lambda: next(feed, ""))


@dataclass(frozen=True)
class Comment:
    """A comment token, with the line it stands on."""

    line: int
    text: str
    standalone: bool


class SourceFile:
    """
    A parsed file: the text split into lines, the syntax tree and the comments.

    A caller that has already parsed the text, as the flake8 plugin has, passes its tree instead of parsing again.
    """

    def __init__(self, text: str, *, tree: ast.Module | None = None) -> None:
        self.text = text
        self.lines = split_lines(text)
        self.tree = parse(text) if tree is None else tree
        self._before_closing_bracket: set[int] = set()

        # A line that starts inside a string cannot take a layout edit, even when it ends the string.
        self.string_lines: set[int] = set()
        self.comments = self._read_comments()
        self.comments_by_line = {comment.line: comment for comment in self.comments}

    @cached_property
    def default_eol(self) -> str:
        """The line ending of the first line that has one, or a line feed."""
        for line in self.lines:
            ending = self.read_ending(line)
            if ending:
                return ending

        return "\n"

    @cached_property
    def preamble_last_line(self) -> int:
        """The last line of the shebang and encoding cookie that open the file, or 0 when there are none."""
        last = 0

        if self.lines and self.lines[0].startswith("#!"):
            last = 1

        for number in (1, 2):
            if number > len(self.lines) or not _COOKIE.match(self.lines[number - 1]):
                continue

            if number == 1 or self.lines[0].strip(" \t\f\r\n") == "" or self.lines[0].lstrip().startswith("#"):
                last = max(last, number)

        return last

    @cached_property
    def fmt_regions(self) -> list[tuple[int, int]]:
        """The line ranges between a `# fmt: off` comment and the `# fmt: on` that ends it, the off line excluded."""
        regions: list[tuple[int, int]] = []
        start: int | None = None

        for comment in self.comments:
            if (
                start is None
                and comment.standalone
                and comment.line not in self._before_closing_bracket
                and opens_fmt_region(comment.text)
            ):
                start = comment.line
            elif start is not None and has_directive(comment.text, _FMT_ON):
                regions.append((start, comment.line))
                start = None

        if start is not None:
            regions.append((start, len(self.lines) + 1))

        return regions

    @cached_property
    def fmt_skip_lines(self) -> frozenset[int]:
        """The lines a trailing `# fmt: skip` comment, alone or after another directive, tells a formatter to keep."""
        return frozenset(
            comment.line
            for comment in self.comments
            if not comment.standalone and has_directive(comment.text, _FMT_SKIP)
        )

    @cached_property
    def logical_line_starts(self) -> frozenset[int]:
        """
        The lines a logical line of code starts on.

        A line that continues a statement inside brackets or after a backslash, and a line inside a string that spans
        lines, starts none, so its indent says nothing about the block that holds it.
        A file that does not tokenize counts each line that holds text.
        """
        starts: set[int] = set()

        follows_end = True
        skipped = (tokenize.NL, tokenize.COMMENT, tokenize.INDENT, tokenize.DEDENT, tokenize.ENDMARKER)

        try:
            for token in generate_tokens(self.lines):
                if token.type in skipped:
                    continue

                if follows_end:
                    starts.add(token.start[0])

                follows_end = token.type == tokenize.NEWLINE
        except (tokenize.TokenError, IndentationError):
            return frozenset(number for number in range(1, len(self.lines) + 1) if not self.is_whitespace_line(number))

        return frozenset(starts)

    def holds_tool_directive(self, first: int, last: int) -> bool:
        """Tells whether a tool directive comment stands on a line from `first` to `last`."""
        return any(
            (comment := self.comments_by_line.get(number)) is not None and is_tool_directive(comment.text)
            for number in range(first, last + 1)
        )

    @staticmethod
    def read_ending(line: str) -> str:
        """Reads the line ending a line carries."""
        if line.endswith("\r\n"):
            return "\r\n"

        return line[-1] if line[-1:] in {"\n", "\r"} else ""

    def eol_before(self, number: int) -> str:
        """Reads the line ending the file uses directly above a line, so an inserted line matches its neighbors."""
        for index in range(min(number, len(self.lines)) - 2, -1, -1):
            ending = self.read_ending(self.lines[index])
            if ending:
                return ending

        return self.default_eol

    def is_whitespace_line(self, number: int) -> bool:
        """Tells whether a line holds only whitespace."""
        return self.lines[number - 1].strip(" \t\f\r\n") == ""

    def indent_width(self, number: int) -> int:
        """Reads the width of the whitespace that opens a line, counting a tab as up to eight columns."""
        line = self.lines[number - 1]
        return len(line[: len(line) - len(line.lstrip(" \t\f"))].expandtabs(8))

    def in_fmt_region(self, number: int) -> bool:
        """Tells whether a line sits inside a region a formatter is told to leave alone."""
        index = bisect_left(self.fmt_regions, (number,)) - 1
        return index >= 0 and number <= self.fmt_regions[index][1]

    def _read_comments(self) -> list[Comment]:
        comments: list[Comment] = []
        pending = 0
        strings: list[int] = []

        try:
            for token in generate_tokens(self.lines):
                # A debug f-string prints the field's source, and a template string stores it.
                # From Python 3.12 the tokenizer exposes blank lines and comments inside nested fields.
                kind = tokenize.tok_name[token.type]

                if kind in ("FSTRING_START", "TSTRING_START"):
                    strings.append(token.start[0])
                elif kind in ("FSTRING_END", "TSTRING_END") and strings:
                    first = strings.pop()

                    if not strings:
                        self.string_lines.update(range(first + 1, token.end[0] + 1))
                elif token.type == tokenize.STRING and token.end[0] > token.start[0]:
                    self.string_lines.update(range(token.start[0] + 1, token.end[0] + 1))

                if token.type == tokenize.NL:
                    continue

                if token.type != tokenize.COMMENT:
                    # Black ignores an off whose next token closes a bracket, even across blank lines and comments.
                    if pending < len(comments) and token.string in (")", "]", "}"):
                        self._before_closing_bracket.update(comment.line for comment in comments[pending:])

                    pending = len(comments)
                    continue

                line, col = token.start
                standalone = token.line[:col].strip(" \t\f") == ""

                comments.append(Comment(line=line, text=token.string, standalone=standalone))
        except (tokenize.TokenError, IndentationError):
            return self._read_comments_by_line()

        return comments

    def _read_comments_by_line(self) -> list[Comment]:
        comments: list[Comment] = []

        for number, line in enumerate(self.lines, start=1):
            stripped = line.lstrip(" \t\f")

            if stripped.startswith("#"):
                comments.append(Comment(line=number, text=stripped.rstrip("\r\n"), standalone=True))

        return comments
