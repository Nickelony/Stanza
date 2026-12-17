"""ZA3142: removes the blank line between two collection elements when either spans several lines."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

RULE = Rule(
    code="ZA3142",
    name="keep-multi-line-collection-elements-together",
    level="opt-in",
    message="Remove the blank line between these collection elements.",
    description="Remove the blank line between two neighboring collection elements when either spans several lines.",
    claim=None,
    role="keep",
    opposite="ZA3141",
    element_kind="collection",
)
