"""ZA3017: separates the runs of fields and attributes of a class body."""

from __future__ import annotations

from nickelony_stanza.analysis.classify import read_boundary_families
from nickelony_stanza.analysis.model import Container
from nickelony_stanza.analysis.session import ClaimContext
from nickelony_stanza.rules.base import Rule


def _claim(container: Container, index: int, context: ClaimContext) -> bool:
    if container.kind != "class":
        return False

    return "member" in read_boundary_families(context.runs_of(container), index)


RULE = Rule(
    code="ZA3017",
    name="separate-member-groups",
    level="stanza",
    message="Add a blank line between this member group and its neighbor.",
    description="Separate the runs of fields and attributes of a class body.",
    claim=_claim,
    family="member",
)
