"""ZA3024: separates a stanza of narrowing assertions from the statement above it."""

from __future__ import annotations

from nickelony_stanza.analysis.model import BODY_KINDS, Container
from nickelony_stanza.analysis.session import ClaimContext
from nickelony_stanza.rules.base import Rule
from nickelony_stanza.rules.claims import find_checked_stanza_gaps


def _claim(container: Container, index: int, context: ClaimContext) -> bool:
    return container.kind in BODY_KINDS and index in find_checked_stanza_gaps(container, context).assertion_borders


RULE = Rule(
    code="ZA3024",
    name="separate-narrowing-assertion-stanzas",
    level="opt-in",
    message="Add a blank line above this narrowing assertion stanza.",
    description="Separate a chain of narrowing assertions and the bindings it checks from the statement above.",
    claim=_claim,
)
