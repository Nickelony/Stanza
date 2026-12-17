"""ZA3905: removes the blank lines between a function docstring and the first statement of the body."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule
from nickelony_stanza.rules.claims import claim_function_docstring_gap

RULE = Rule(
    code="ZA3905",
    name="keep-docstring-with-body",
    level="recommended",
    message="Remove the blank line below this docstring.",
    description="Remove the blank lines between a function docstring and the first statement of its body.",
    claim=claim_function_docstring_gap,
    restrictions=frozenset({"function-docstring"}),
    role="keep",
    opposite="ZA3801",
)
