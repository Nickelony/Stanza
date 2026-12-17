"""ZA3404: removes the blank lines directly inside a tight suppression block."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

# The edit is written by `engine`, which reads the blank lines inside each block, so the rule asks no claim of its own.
RULE = Rule(
    code="ZA3404",
    name="remove-suppression-block-padding",
    level="stanza",
    message="Remove the blank lines inside this suppression block.",
    description="Remove the blank lines inside the two comments of a tight suppression block.",
    claim=None,
)
