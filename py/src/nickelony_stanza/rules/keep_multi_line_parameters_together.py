"""ZA3162: removes the blank line between two parameters when either spans several lines."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

RULE = Rule(
    code="ZA3162",
    name="keep-multi-line-parameters-together",
    level="opt-in",
    message="Remove the blank line between these parameters.",
    description="Remove the blank line between two neighboring parameters when either spans several lines.",
    claim=None,
    role="keep",
    opposite="ZA3161",
    element_kind="parameters",
)
