"""ZA3141: separates two collection elements when either spans several lines."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

RULE = Rule(
    code="ZA3141",
    name="separate-multi-line-collection-elements",
    level="stanza",
    message="Add a blank line between these collection elements.",
    description="Separate two neighboring collection elements when either spans several lines.",
    claim=None,
    opposite="ZA3142",
    formatter_undoes=True,
    element_kind="collection",
)
