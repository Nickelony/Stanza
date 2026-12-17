"""ZA3153: removes the blank line between two arguments that each span one line."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

RULE = Rule(
    code="ZA3153",
    name="keep-single-line-arguments-together",
    level="minimal",
    message="Remove the blank line between these arguments.",
    description="Remove the blank line between two neighboring arguments when each spans one line.",
    claim=None,
    role="keep",
    element_kind="arguments",
)
