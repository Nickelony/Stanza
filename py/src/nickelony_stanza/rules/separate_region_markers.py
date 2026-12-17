"""ZA3401: separates a `# region` or `# endregion` comment from the code and the comments beside it."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

# The gaps beside a marker are read by `analysis.session`, which gives ZA3401 each gap it writes a blank line in
# before any other rule, so the rule asks no claim of its own.
RULE = Rule(
    code="ZA3401",
    name="separate-region-markers",
    level="stanza",
    message="Add a blank line beside this region marker.",
    description="Separate a `# region` or `# endregion` comment from the code and the comments beside it.",
    claim=None,
)
