"""Reads the lists between brackets: the elements of a collection, the arguments of a call, the parameters of a def."""

from __future__ import annotations

import ast
import io
import tokenize

from collections.abc import Iterator
from dataclasses import replace

from nickelony_stanza.analysis.containers import create_gaps
from nickelony_stanza.analysis.model import Container, ContainerKind, Unit
from nickelony_stanza.analysis.regions import read_regions, read_suppressions
from nickelony_stanza.analysis.source import SourceFile, read_segment

# A parameter is the name with its annotation, which `ast.arg` spans, and the default that follows it.
_Parameter = tuple[ast.arg, ast.expr | None]


def _is_parenthesized(source: SourceFile, node: ast.Tuple) -> bool:
    """
    Tells whether a tuple is written in parentheses of its own, which a bare tuple such as `a, b = b, a` is not.

    A bare tuple starts where its first element does, so `(1), [2]` starts with the parenthesis of `(1)`,
    and the tuple owns the parenthesis only when the one that matches it ends the tuple.
    """
    # A bare tuple can span many lines, so test the opening byte before reading them all.
    segment = read_segment(source.lines, node, prefix=b"(")
    if segment is None:
        return False

    depth = 0
    closed = False

    try:
        for token in tokenize.generate_tokens(io.StringIO(segment).readline):
            if token.type in _TRIVIA:
                continue

            if closed:
                return False

            if token.type == tokenize.OP and token.string in "([{":
                depth += 1
            elif token.type == tokenize.OP and token.string in ")]}":
                depth -= 1
                closed = depth == 0
    except (tokenize.TokenError, SyntaxError):
        return False

    return closed


# The tokens that end a line or the text, or hold a comment, which stand after the closing parenthesis of any tuple.
_TRIVIA = frozenset(
    {tokenize.NEWLINE, tokenize.NL, tokenize.ENDMARKER, tokenize.COMMENT, tokenize.INDENT, tokenize.DEDENT}
)

# A node that opens or closes an element of a list.
_Element = ast.expr | ast.arg | ast.keyword


def _span(first: _Element, last: _Element | None = None) -> Unit:
    end = last or first
    return Unit(node=first, first_line=first.lineno, last_line=end.end_lineno or end.lineno)


def _read_parameters(arguments: ast.arguments) -> list[_Parameter]:
    """Pairs each parameter with its default, in the order the signature writes them."""
    positional = [*arguments.posonlyargs, *arguments.args]
    defaults: list[ast.expr | None] = [None] * (len(positional) - len(arguments.defaults)) + list(arguments.defaults)
    parameters: list[_Parameter] = list(zip(positional, defaults, strict=True))

    if arguments.vararg is not None:
        parameters.append((arguments.vararg, None))

    parameters.extend(zip(arguments.kwonlyargs, arguments.kw_defaults, strict=True))

    if arguments.kwarg is not None:
        parameters.append((arguments.kwarg, None))

    return parameters


def _read_lists(source: SourceFile, node: ast.AST) -> Iterator[tuple[ContainerKind, list[Unit]]]:
    """Reads the lists a node writes between brackets, each with the kind of its elements."""
    if isinstance(node, ast.List | ast.Set) or (isinstance(node, ast.Tuple) and _is_parenthesized(source, node)):
        yield "collection", [_span(element) for element in node.elts]
    elif isinstance(node, ast.Dict):
        # A `**mapping` entry has no key, so it spans its value.
        yield "collection", [_span(key or value, value) for key, value in zip(node.keys, node.values, strict=True)]
    elif isinstance(node, ast.Call):
        yield "arguments", [_span(item) for item in _sorted([*node.args, *node.keywords])]
    elif isinstance(node, ast.ClassDef):
        yield "arguments", [_span(item) for item in _sorted([*node.bases, *node.keywords])]
    elif isinstance(node, ast.FunctionDef | ast.AsyncFunctionDef | ast.Lambda):
        yield "parameters", [_span(name, default) for name, default in _read_parameters(node.args)]


def _sorted(nodes: list[ast.expr | ast.keyword]) -> list[ast.expr | ast.keyword]:
    """Orders the positional and keyword items as the source writes them, as `f(*a, b=1, *c)` interleaves them."""
    return sorted(nodes, key=lambda node: (node.lineno, node.col_offset))


def collect_element_containers(source: SourceFile) -> list[Container]:
    """
    Reads every list of two or more elements, with the gaps between them.

    A gap that holds a tool directive, a region marker or a suppression comment stays as written,
    because the rules that read those comments own the lines beside them.
    """
    markers = read_regions(source).paired_lines | read_suppressions(source).paired_lines
    containers: list[Container] = []

    for node in ast.walk(source.tree):
        for kind, units in _read_lists(source, node):
            if len(units) < 2:
                continue

            gaps = list(create_gaps(source, kind, units))

            for index, gap in enumerate(gaps):
                first, last = units[index].last_line + 1, units[index + 1].first_line - 1

                if not gap.is_joined and (
                    first in source.string_lines
                    or source.holds_tool_directive(first, last)
                    or not markers.isdisjoint(range(first, last + 1))
                ):
                    gaps[index] = replace(gap, is_joined=True, blank_lines=range(0))

            containers.append(Container(kind=kind, node=node, units=tuple(units), gaps=tuple(gaps)))

    return containers
