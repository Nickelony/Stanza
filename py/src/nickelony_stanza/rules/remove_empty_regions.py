"""ZA3407: removes a region that holds nothing, with its two markers."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

# The edit is written by `engine`, which reads the runs of empty regions, so the rule asks no claim of its own.
RULE = Rule(
    code="ZA3407",
    name="remove-empty-regions",
    level="stanza",
    message="Remove this empty region.",
    description="Remove a region that holds nothing but whitespace or further empty regions, with its two markers.",
    claim=None,
)
