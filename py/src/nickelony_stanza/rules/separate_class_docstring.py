"""ZA3802: separates a class docstring from the first statement below it."""

from __future__ import annotations

from nickelony_stanza.analysis.model import Container
from nickelony_stanza.analysis.session import ClaimContext
from nickelony_stanza.rules.base import Rule


def _claim(container: Container, index: int, context: ClaimContext) -> bool:
    return container.gaps[index].restriction == "class-docstring"


RULE = Rule(
    code="ZA3802",
    name="separate-class-docstring",
    level="minimal",
    message="Add a blank line below this class docstring.",
    description="Separate a class docstring from the first statement below it.",
    claim=_claim,
    restrictions=frozenset({"class-docstring"}),
)
