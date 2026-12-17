"""The blank-line reset of `format --reset`: every blank line goes, but one beside a comment or between two imports."""

from __future__ import annotations

import ast

from itertools import pairwise

from nickelony_stanza.analysis.lines import read_layout_blank_lines
from nickelony_stanza.analysis.source import SourceFile
from nickelony_stanza.engine import check_tree

_IMPORTS = (ast.Import, ast.ImportFrom)


def _read_import_gaps(tree: ast.Module) -> set[tuple[int, int]]:
    """Reads the last line of each import that another import follows in its body, and the first line of that one."""
    gaps: set[tuple[int, int]] = set()

    for node in ast.walk(tree):
        for field in ("body", "orelse", "finalbody"):
            statements = getattr(node, field, None)
            if not isinstance(statements, list):
                continue

            for previous, following in pairwise(statements):
                if isinstance(previous, _IMPORTS) and isinstance(following, _IMPORTS):
                    gaps.add((previous.end_lineno or previous.lineno, following.lineno))

    return gaps


def reset_blank_lines(text: str) -> str:
    """
    Removes every blank line outside a string but one beside a line that holds only a comment, or between two imports.

    A run at the start or the end of the text keeps nothing, and a run a `# fmt: off` region reaches stays as written.
    """
    source = SourceFile(text)
    comments = {comment.line for comment in source.comments if comment.standalone}
    import_gaps = _read_import_gaps(source.tree)

    removed: set[int] = set()
    run: list[int] = []

    def close() -> None:
        if not run or any(source.in_fmt_region(number) for number in run):
            return

        above, below = run[0] - 1, run[-1] + 1

        inside = above >= 1 and below <= len(source.lines)
        keeps = inside and (above in comments or below in comments or (above, below) in import_gaps)

        # A run keeps its last line, so the line that touches the code below stays where it was.
        removed.update(run[:-1] if keeps else run)

    for number in read_layout_blank_lines(source):
        if run and number != run[-1] + 1:
            close()
            run = []

        run.append(number)

    close()

    if not removed:
        return text

    result = "".join(line for number, line in enumerate(source.lines, start=1) if number not in removed)
    check_tree(source, (), result)

    return result


__all__ = ["reset_blank_lines"]
