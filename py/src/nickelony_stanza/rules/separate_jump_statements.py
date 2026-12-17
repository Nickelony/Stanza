"""ZA3013: separates a jump statement from the stanza above it."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule
from nickelony_stanza.rules.claims import claim_jump_gap

RULE = Rule(
    code="ZA3013",
    name="separate-jump-statements",
    level="stanza",
    message="Add a blank line above this jump.",
    description="Separate a return, raise, break or continue from the stanza above it.",
    claim=claim_jump_gap,
    reads_others=True,
)
