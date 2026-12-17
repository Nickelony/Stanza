"""ZA3152: removes the blank line between two arguments when either spans several lines."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

RULE = Rule(
    code="ZA3152",
    name="keep-multi-line-arguments-together",
    level="opt-in",
    message="Remove the blank line between these arguments.",
    description="Remove the blank line between two neighboring arguments when either spans several lines.",
    claim=None,
    role="keep",
    opposite="ZA3151",
    element_kind="arguments",
)
