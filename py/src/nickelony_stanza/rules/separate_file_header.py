"""ZA3022: separates the shebang, the encoding line, the header comments and the module docstring from the code."""

from __future__ import annotations

from nickelony_stanza.analysis.model import Container
from nickelony_stanza.analysis.session import ClaimContext
from nickelony_stanza.rules.base import Rule


def _claim(container: Container, index: int, context: ClaimContext) -> bool:
    return container.kind == "module" and container.gaps[index].restriction == "module-header"


RULE = Rule(
    code="ZA3022",
    name="separate-file-header",
    level="stanza",
    message="Add a blank line below the file header.",
    description="Separate the shebang, the encoding line, the header comments and the docstring from the code below.",
    claim=_claim,
    restrictions=frozenset({"module-header"}),
)
