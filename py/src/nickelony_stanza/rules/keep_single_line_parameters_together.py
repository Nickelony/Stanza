"""ZA3163: removes the blank line between two parameters that each span one line."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

RULE = Rule(
    code="ZA3163",
    name="keep-single-line-parameters-together",
    level="minimal",
    message="Remove the blank line between these parameters.",
    description="Remove the blank line between two neighboring parameters when each spans one line.",
    claim=None,
    role="keep",
    element_kind="parameters",
)
