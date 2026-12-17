"""ZA3051: removes the blank lines of a run past one, or past two beside a top-level definition."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

RULE = Rule(
    code="ZA3051",
    name="collapse-extra-blank-lines",
    level="minimal",
    message="Remove the extra blank lines of this run.",

    description=(
        "Remove the blank lines of a run past one, or past the two a formatter writes beside a top-level definition."
    ),

    claim=None,
    role="keep",
)
