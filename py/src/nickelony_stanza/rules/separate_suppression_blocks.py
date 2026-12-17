"""ZA3403: separates a suppression block, from `# fmt: off` to `# fmt: on` or a pylint `disable` to its `enable`."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

# The gaps beside a suppression comment are read by `analysis.session`, which gives ZA3403 each gap it writes a blank
# line in before any other rule, so the rule asks no claim of its own.
RULE = Rule(
    code="ZA3403",
    name="separate-suppression-blocks",
    level="stanza",
    message="Add a blank line beside this suppression block.",
    description="Separate a `# fmt: off` or `# pylint: disable` block from the code and the comments around it.",
    claim=None,
)
