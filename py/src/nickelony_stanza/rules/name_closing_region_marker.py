"""ZA3405: copies the name of a `# region` comment to its `# endregion` comment."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

# The edit is written by `engine`, which reads the pairs of markers, so the rule asks no claim of its own.
RULE = Rule(
    code="ZA3405",
    name="name-closing-region-marker",
    level="stanza",
    message="Write the name of the region after this closing marker.",
    description="Copy the name of a `# region` comment to its `# endregion` comment.",
    claim=None,
)
