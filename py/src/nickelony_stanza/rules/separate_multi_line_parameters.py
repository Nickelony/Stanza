"""ZA3161: separates two parameters when either spans several lines."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

RULE = Rule(
    code="ZA3161",
    name="separate-multi-line-parameters",
    level="stanza",
    message="Add a blank line between these parameters.",
    description="Separate two neighboring parameters when either spans several lines.",
    claim=None,
    opposite="ZA3162",
    formatter_undoes=True,
    element_kind="parameters",
)
