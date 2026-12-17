"""ZA3801: separates a function docstring from the first statement of the body."""

from __future__ import annotations

from nickelony_stanza.rules.base import Rule
from nickelony_stanza.rules.claims import claim_function_docstring_gap

RULE = Rule(
    code="ZA3801",
    name="separate-docstring-from-body",
    level="opt-in",
    message="Add a blank line below this docstring.",
    description="Separate a function docstring from the first statement of its body.",
    claim=claim_function_docstring_gap,
    restrictions=frozenset({"function-docstring"}),
    opposite="ZA3905",
)
