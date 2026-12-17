"""ZA3020: separates two neighboring imports of different kinds."""

from __future__ import annotations

import ast

from typing import Literal

from nickelony_stanza.analysis.model import UNIT_KINDS, Container
from nickelony_stanza.analysis.session import ClaimContext
from nickelony_stanza.rules.base import Rule

# The kind of an import comes from its syntax, not from the module it names, as the kind of a C# `using` does.
ImportKind = Literal["future", "import", "from", "relative"]


def read_import_kind(node: ast.AST | None) -> ImportKind | None:
    """Reads the kind of an import statement: `from __future__`, `import`, an absolute `from` or a relative `from`."""
    if isinstance(node, ast.Import):
        return "import"

    if not isinstance(node, ast.ImportFrom):
        return None

    if node.level:
        return "relative"

    return "future" if node.module == "__future__" else "from"


def _claim(container: Container, index: int, context: ClaimContext) -> bool:
    if container.kind not in UNIT_KINDS:
        return False

    previous = read_import_kind(container.units[index].node)
    following = read_import_kind(container.units[index + 1].node)

    return previous is not None and following is not None and previous != following


RULE = Rule(
    code="ZA3020",
    name="separate-import-groups",
    level="stanza",
    message="Add a blank line between these imports of different kinds.",
    description="Separate two neighboring imports of different kinds: from __future__, import, from and relative from.",
    claim=_claim,
    formatter_undoes=True,
)
