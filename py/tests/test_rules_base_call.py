"""One case for each behavior of the rule that separates the call to the base class from its neighbors."""

from __future__ import annotations

import pytest

from nickelony_stanza.config import ConfigError, config_from_table
from nickelony_stanza.options import BaseCallGaps
from tests.helpers import Case, case, check_case, findings_with, fix_with, function_of

CASES = [
    # ZA3014 separate-base-call
    case(
        "base call: the call that opens a body",
        "ZA3014",
        "class A(B):\n    def f(self):\n        super().f()\n        x = 1\n        y = 2\n",
        "class A(B):\n    def f(self):\n        super().f()\n\n        x = 1\n        y = 2\n",
    ),

    case(
        "base call: the call that closes a body",
        "ZA3014",
        "class A(B):\n    def f(self):\n        x = 1\n        y = 2\n        super().f()\n",
        "class A(B):\n    def f(self):\n        x = 1\n        y = 2\n\n        super().f()\n",
    ),

    case(
        "base call: an opening and a closing call",
        "ZA3014",
        "class A(B):\n    def f(self):\n        super().a()\n        x = 1\n        y = 2\n        super().b()\n",
        "class A(B):\n    def f(self):\n        super().a()\n\n        x = 1\n        y = 2\n\n        super().b()\n",
    ),

    case(
        "base call: two base calls in a row",
        "ZA3014",
        "class A(B):\n    def f(self):\n        super().a()\n        super().b()\n        x = 1\n",
        "class A(B):\n    def f(self):\n        super().a()\n\n        super().b()\n        x = 1\n",
    ),

    case(
        "base call: the opening call below the docstring and the guards",
        "ZA3014",
        'class A(B):\n    def f(self, a):\n        """Doc."""\n        if a is None:\n            return\n        super().f(a)\n        x = 1\n        y = 2\n',
        'class A(B):\n    def f(self, a):\n        """Doc."""\n        if a is None:\n            return\n        super().f(a)\n\n        x = 1\n        y = 2\n',
    ),

    case(
        "base call: an awaited base call",
        "ZA3014",
        "class A(B):\n    async def f(self):\n        await super().f()\n        x = 1\n        y = 2\n",
        "class A(B):\n    async def f(self):\n        await super().f()\n\n        x = 1\n        y = 2\n",
    ),

    case(
        "base call: a chain that starts at super",
        "ZA3014",
        "class A(B):\n    def f(self):\n        super().items.clear()\n        x = 1\n        y = 2\n",
        "class A(B):\n    def f(self):\n        super().items.clear()\n\n        x = 1\n        y = 2\n",
    ),

    case(
        "base call: a function docstring keeps the line below it",
        "ZA3014",
        'class A(B):\n    def f(self):\n        """Doc."""\n        super().f()\n        x = 1\n        y = 2\n',
        'class A(B):\n    def f(self):\n        """Doc."""\n        super().f()\n\n        x = 1\n        y = 2\n',
    ),

    case(
        "base call: a base call in the middle",
        "ZA3014",
        "class A(B):\n    def f(self):\n        x = 1\n        super().f()\n        y = 2\n        z = 3\n",
    ),

    case(
        "base call: a returned base call is a jump",
        "ZA3014",
        "class A(B):\n    def f(self):\n        x = 1\n        y = 2\n        return super().f()\n",
    ),

    case(
        "base call: a call that passes super as an argument",
        "ZA3014",
        "class A(B):\n    def f(self):\n        use(super())\n        x = 1\n        y = 2\n",
    ),

    case(
        "base call: an explicit parent call is no base call",
        "ZA3014",
        "class A(B):\n    def f(self):\n        B.f(self)\n        x = 1\n        y = 2\n",
    ),

    case(
        "base call: the body of a block is left alone",
        "ZA3014",
        "class A(B):\n    def f(self, a):\n        if a:\n            super().f()\n            x = 1\n            y = 2\n",
    ),

    case(
        "base call: a body of two statements belongs to the pair rule",
        "ZA3014",
        "class A(B):\n    def f(self):\n        super().f()\n        x = 1\n",
    ),
]


@pytest.mark.parametrize("item", CASES, ids=lambda item: item.id)
def test_rule_case(item: Case) -> None:
    check_case(item)


@pytest.mark.parametrize(
    ("gaps", "expected"),

    [
        ("both", "super().a()\n\nwork()\n\nsuper().b()"),
        ("opening", "super().a()\n\nwork()\nsuper().b()"),
        ("closing", "super().a()\nwork()\n\nsuper().b()"),
    ],
)
def test_only_the_selected_base_calls_are_set_apart(gaps: BaseCallGaps, expected: str) -> None:
    options = config_from_table({"base-call-gaps": gaps}).options
    prefix = '"""Run."""\nif not ok: return\n'
    source = function_of(prefix + "super().a()\nwork()\nsuper().b()")
    fixed = function_of(prefix + expected)

    assert fix_with(source, "ZA3014", options=options) == fixed
    assert not findings_with(fixed, "ZA3014", options=options)

    adjacent = function_of(prefix + "super().a()\nsuper().b()")

    assert len(findings_with(adjacent, "ZA3014", options=options)) == 1
    assert fix_with(adjacent, "ZA3014", options=options) == function_of(prefix + "super().a()\n\nsuper().b()")


def test_an_unselected_closing_call_leaves_the_gap_to_the_guards() -> None:
    options = config_from_table({"base-call-gaps": "opening"}).options
    source = function_of("if not a: return\nif not b: return\nsuper().f()")
    findings = findings_with(source, "ZA3014", "ZA3012", options=options)

    assert [finding.code for finding in findings] == ["ZA3012"]


def test_a_silenced_opening_gap_does_not_move_to_the_closing_call() -> None:
    options = config_from_table({"base-call-gaps": "opening"}).options
    source = function_of("super().a()\nwork()  # noqa: ZA3014\nsuper().b()")

    assert not findings_with(source, "ZA3014", options=options)


def test_an_unknown_base_call_choice_is_rejected() -> None:
    with pytest.raises(ConfigError, match="base-call-gaps"):
        config_from_table({"base-call-gaps": "neither"})
