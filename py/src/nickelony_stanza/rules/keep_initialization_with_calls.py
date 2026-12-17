"""ZA3062: keeps an initialization with the call or call chain on that name directly below it."""

from __future__ import annotations

import ast
import fnmatch

from typing import cast

from nickelony_stanza.analysis.model import STATEMENT_KINDS, Container, opens_body
from nickelony_stanza.analysis.session import ClaimContext
from nickelony_stanza.analysis.syntax import chain_root, read_name_binding, unwrap_await
from nickelony_stanza.options import Options
from nickelony_stanza.rules.base import Rule
from nickelony_stanza.rules.claims import is_stanza_anchor_stable


def _is_candidate(container: Container, index: int, context: ClaimContext) -> bool:
    previous, following = container.units[index], container.units[index + 1]
    if container.kind not in STATEMENT_KINDS or container.gaps[index].has_comment:
        return False

    if previous.is_multi_line or following.is_multi_line:
        return False

    if not opens_body(container, index):
        upper = container.gaps[index - 1]
        opens_stanza = upper.is_blank or context.is_claimed_by_others(index - 1)
        if not opens_stanza or upper.has_comment or upper.is_joined or upper.restriction:
            return False

    binding = read_name_binding(previous.node)
    if binding is None:
        return False

    name, value = binding
    if not isinstance(unwrap_await(value), ast.Call):
        return False

    chain = chain_root(following.node.value) if isinstance(following.node, ast.Expr) else None
    if chain is None or chain[0] != name:
        return False

    called = chain[1]

    # A direct call joins even when it asserts or guards, and a longer chain that calls either keeps its gap.
    return len(called) == 1 or not _calls_a_root(name, called, context.environment.options)


def _calls_a_root(name: str, called: list[str], options: Options) -> bool:
    """Tells whether a link of the chain calls an assertion or a guard root.

    A dotted pattern matches the path up to a link, such as `item.a.that`, and any other pattern matches a called name,
    so the bound name never counts on its own.
    """
    names = [name, *reversed(called)]
    paths = [".".join(names[: index + 1]) for index in range(1, len(names))]

    return any(
        any(fnmatch.fnmatchcase(path, pattern) for path in paths)
        if "." in pattern
        else any(fnmatch.fnmatchcase(link, pattern) for link in called)
        for pattern in (*options.assertion_roots, *options.guard_roots)
    )


def _claim(container: Container, index: int, context: ClaimContext) -> bool:
    if "initialization-gaps" not in context.memo:
        context.memo["initialization-gaps"] = frozenset(
            gap_index for gap_index in range(len(container.gaps)) if _is_candidate(container, gap_index, context)
        )

    candidates = cast("frozenset[int]", context.memo["initialization-gaps"])
    if index not in candidates:
        return False

    return is_stanza_anchor_stable(container, index, context, candidates, "initialization-upper-runs")


RULE = Rule(
    code="ZA3062",
    name="keep-initialization-with-calls",
    level="opt-in",
    message="Remove the blank line between this initialization and its call.",
    description="Keep a standalone initialization with the single-line call or call chain on that name below it.",
    claim=_claim,
    role="keep",
    reads_others=True,
    transfers_separation=True,
)
