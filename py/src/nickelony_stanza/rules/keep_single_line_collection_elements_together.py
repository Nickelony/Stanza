"""ZA3143: removes the blank line between two collection elements that each span one line."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

RULE = Rule(
    code="ZA3143",
    name="keep-single-line-collection-elements-together",
    level="minimal",
    message="Remove the blank line between these collection elements.",
    description="Remove the blank line between two neighboring collection elements when each spans one line.",
    claim=None,
    role="keep",
    element_kind="collection",
)
