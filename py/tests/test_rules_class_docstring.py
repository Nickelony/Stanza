"""The blank line below a class docstring belongs to ZA3802 alone."""

from __future__ import annotations

import pytest

from nickelony_stanza import Config, fix, lint
from tests.helpers import findings_with, fix_with, run_formatter

RULE = "ZA3802"
DOC = '"""Doc."""'


@pytest.mark.parametrize("doc", [DOC, '"""First.\n\n    Last."""', '("A" "B")'])
@pytest.mark.parametrize("following", ["x = 1", "# Count.\n    count: int", "pass"])
def test_the_blank_line_goes_above_the_first_statement_and_its_comments(doc: str, following: str) -> None:
    head = f"@register\nclass A:\n    {doc}\n"
    tail = f"    {following}\n"
    expected = head + "\n" + tail

    assert fix_with(head + tail, RULE) == expected
    assert findings_with(expected, RULE) == []


UNCHANGED = [
    f"{DOC}\nx = 1\n",
    f"def f():\n    {DOC}\n    return 1\n",
    f"class A: {DOC}; x = 1\n",
    f"class A:\n    {DOC}\n",
    f"class A:\n    {DOC}\n    # End.\n",
    f"class A:\n    {DOC}\n    # Count.\n\n    count: int\n",
    f"class A:\n    {DOC}\n    def f(self): ...\n",
    f"class A:\n    {DOC}\n    @register\n    class B: ...\n",
    f"class A:\n    x = 1\n    {DOC}\n    y = 2\n",
    f"class A:\n    f{DOC}\n    x = 1\n",
    f"class A:\n    b{DOC}\n    x = 1\n",
]


@pytest.mark.parametrize("text", UNCHANGED)
def test_other_strings_and_gaps_need_no_blank_line(text: str) -> None:
    assert findings_with(text, RULE) == []


def test_a_nested_class_has_its_own_docstring() -> None:
    text = f"class A:\n    {DOC}\n    class B:\n        {DOC}\n        x = 1\n"
    assert fix_with(text, RULE) == f"class A:\n    {DOC}\n    class B:\n        {DOC}\n\n        x = 1\n"


@pytest.mark.parametrize("following", ["x = 1  # noqa: ZA3802", "# noqa: ZA3802\n    x = 1"])
def test_silencing_the_rule_leaves_the_gap_to_no_other_rule(following: str) -> None:
    text = f"class A:\n    {DOC}\n    {following}\n"
    assert lint(text, Config.create("stanza")) == []


def test_member_runs_and_the_docstring_can_be_separated_independently() -> None:
    head = f"class A:\n    {DOC}\n"
    fields = "    x: int\n    y: int\n"
    attributes = "    Z = 1\n    W = 2\n"
    text = head + fields + attributes

    assert fix(text, Config.create("minimal")).text == head + "\n" + fields + attributes
    assert fix(text, Config.create("stanza", disable=[RULE])).text == head + fields + "\n" + attributes
    assert fix(text, Config.create("stanza")).text == head + "\n" + fields + "\n" + attributes
    assert [finding.code for finding in lint(text, Config.create("stanza"))] == [RULE, "ZA3017"]


@pytest.mark.parametrize("tool", ["black", "ruff"])
def test_the_formatter_and_the_rule_write_the_same_blank_line(tool: str) -> None:
    text = f"class A:\n    {DOC}\n    x = 1\n"
    expected = f"class A:\n    {DOC}\n\n    x = 1\n"

    assert fix_with(text, RULE) == expected
    assert run_formatter(tool, text) == expected
    assert run_formatter(tool, expected) == expected
