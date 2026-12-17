"""ZA3701: removes the blank lines between two decorators, and between the last decorator and its definition."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule

RULE = Rule(
    code="ZA3701",
    name="keep-decorator-with-definition",
    level="minimal",
    message="Remove the blank line below this decorator.",
    description="Remove the blank lines between two decorators, and between the last decorator and its definition.",
    claim=None,
    role="keep",
)
