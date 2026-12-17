"""ZA3151: separates two arguments when either spans several lines."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

RULE = Rule(
    code="ZA3151",
    name="separate-multi-line-arguments",
    level="stanza",
    message="Add a blank line between these arguments.",
    description="Separate two neighboring arguments when either spans several lines.",
    claim=None,
    opposite="ZA3152",
    formatter_undoes=True,
    element_kind="arguments",
)
