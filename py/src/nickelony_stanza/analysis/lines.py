"""Reads the runs of blank lines of a file and the blank lines below its decorators, which no gap of a body holds."""

from __future__ import annotations

import ast
import tokenize

from collections.abc import Iterator
from dataclasses import dataclass

from nickelony_stanza.analysis.source import SourceFile, generate_tokens
from nickelony_stanza.analysis.syntax import ends_with_definition, is_definition

# The blank lines a run keeps, and the blank lines a run keeps beside a top-level definition, where Black and
# `ruff format` write two.
RUN_CAP = 1
DEFINITION_RUN_CAP = 2


@dataclass(frozen=True)
class BlankRun:
    """A run of blank lines between two lines of code or comments, and the number of them it keeps."""

    first_line: int
    last_line: int
    cap: int

    @property
    def extra(self) -> int:
        """The number of blank lines past the cap, which go from the top of the run."""
        return self.last_line - self.first_line + 1 - self.cap


def read_layout_blank_lines(source: SourceFile) -> list[int]:
    """
    Lists the blank lines that are layout, not text: those the tokenizer reads as an empty line.

    The tokenizer can expose a blank line inside an interpolated string, where it can be part of the value.
    A last line that has no line break is no blank line, and a file that does not tokenize has none.
    """
    blank: set[int] = set()

    try:
        for token in generate_tokens(source.lines):
            if token.type == tokenize.NL and source.is_whitespace_line(token.start[0]):
                blank.add(token.start[0])
    except (tokenize.TokenError, IndentationError):
        return []

    if source.lines and source.read_ending(source.lines[-1]) == "":
        blank.discard(len(source.lines))

    return sorted(blank - source.string_lines)


def _read_definition_lines(source: SourceFile) -> frozenset[int]:
    """Reads the lines of each gap of the module beside a definition, where a formatter writes two blank lines."""
    lines: set[int] = set()
    previous: ast.stmt | None = None

    for statement in source.tree.body:
        decorators: list[ast.expr] = getattr(statement, "decorator_list", [])
        first = min([statement.lineno, *(decorator.lineno for decorator in decorators)])

        if is_definition(statement) or (previous is not None and ends_with_definition(previous)):
            start = 0 if previous is None else previous.end_lineno or previous.lineno
            lines.update(range(start + 1, first))

        previous = statement

    return frozenset(lines)


def read_blank_runs(source: SourceFile) -> list[BlankRun]:
    """Reads each run of blank lines that holds more than its cap, outside the regions a formatter leaves alone."""
    definition_lines = _read_definition_lines(source)
    runs: list[BlankRun] = []
    run: list[int] = []

    def close() -> None:
        if not run or any(source.in_fmt_region(number) for number in run):
            return

        cap = DEFINITION_RUN_CAP if all(number in definition_lines for number in run) else RUN_CAP

        if len(run) > cap:
            runs.append(BlankRun(run[0], run[-1], cap))

    for number in read_layout_blank_lines(source):
        if run and number != run[-1] + 1:
            close()
            run = []

        run.append(number)

    close()

    return runs


def _read_at_line(source: SourceFile, decorator: ast.expr, floor: int) -> int:
    """Reads the line of the `@` that opens a decorator, which a line continuation can set above its expression."""
    line = decorator.lineno

    while line > floor and not source.lines[line - 1].lstrip().startswith("@"):
        line -= 1

    return line


def read_decorator_gaps(source: SourceFile) -> Iterator[range]:
    """
    Reads the blank lines below each decorator, down to the next decorator or the definition.

    A gap that holds a comment, or that a `# fmt: off` region reaches, stays as written.
    """
    for node in ast.walk(source.tree):
        if not isinstance(node, ast.FunctionDef | ast.AsyncFunctionDef | ast.ClassDef) or not node.decorator_list:
            continue

        decorators = node.decorator_list

        for index, decorator in enumerate(decorators):
            start = (decorator.end_lineno or decorator.lineno) + 1
            stop = _read_at_line(source, decorators[index + 1], start) if index + 1 < len(decorators) else node.lineno
            lines = range(start, stop)

            if lines and all(source.is_whitespace_line(n) and not source.in_fmt_region(n) for n in lines):
                yield lines
