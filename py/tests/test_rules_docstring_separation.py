"""One case for each behavior of the rule that separates a function docstring from the body, and its pair with ZA3905."""

from __future__ import annotations

import pytest

from nickelony_stanza import Config, Options, fix, lint
from nickelony_stanza.rules.base import LEVELS, Level
from tests.helpers import Case, case, check_case, findings_with, fix_in_steps, fix_with, run_formatter

RULE = "ZA3801"
TIGHT = "ZA3905"
DOC = '"""Doc."""'

CASES = [
    # One case for each kind of function.
    case("separation: def", RULE, f"def f():\n    {DOC}\n    return 1\n", f"def f():\n    {DOC}\n\n    return 1\n"),

    case(
        "separation: async def",
        RULE,
        f"async def f():\n    {DOC}\n    return await g()\n",
        f"async def f():\n    {DOC}\n\n    return await g()\n",
    ),

    case(
        "separation: a method",
        RULE,
        f"class A:\n    def f(self):\n        {DOC}\n        return 1\n",
        f"class A:\n    def f(self):\n        {DOC}\n\n        return 1\n",
    ),

    case(
        "separation: a function nested in a function",
        RULE,
        f"def f():\n    def g():\n        {DOC}\n        return 1\n\n    return g\n",
        f"def f():\n    def g():\n        {DOC}\n\n        return 1\n\n    return g\n",
    ),

    case(
        "separation: a decorated function",
        RULE,
        f"@decorate\ndef f():\n    {DOC}\n    return 1\n",
        f"@decorate\ndef f():\n    {DOC}\n\n    return 1\n",
    ),

    case(
        "separation: a multi-line docstring",
        RULE,
        'def f():\n    """Doc.\n\n    More.\n    """\n    return 1\n',
        'def f():\n    """Doc.\n\n    More.\n    """\n\n    return 1\n',
    ),

    case(
        "separation: a trailing comment on the docstring line",
        RULE,
        f"def f():\n    {DOC}  # note\n    return 1\n",
        f"def f():\n    {DOC}  # note\n\n    return 1\n",
    ),

    case(
        "separation: CRLF",
        RULE,
        f"def f():\r\n    {DOC}\r\n    return 1\r\n",
        f"def f():\r\n    {DOC}\r\n\r\n    return 1\r\n",
    ),

    case(
        "separation: only the gap below the docstring is written",
        RULE,
        f"def f():\n    {DOC}\n    a = 1\n    b = 2\n    return a + b\n",
        f"def f():\n    {DOC}\n\n    a = 1\n    b = 2\n    return a + b\n",
    ),

    case(
        "separation: a block below",
        RULE,
        f"def f():\n    {DOC}\n    with a:\n        x = 1\n",
        f"def f():\n    {DOC}\n\n    with a:\n        x = 1\n",
    ),

    # A comment leads the statement below it, so the blank line goes above the comment.
    case(
        "separation: a comment right below",
        RULE,
        f"def f():\n    {DOC}\n    # note\n    return 1\n",
        f"def f():\n    {DOC}\n\n    # note\n    return 1\n",
    ),

    case(
        "separation: a fmt region right below",
        RULE,
        f"def f():\n    {DOC}\n    # fmt: off\n    x = [1,2]\n    # fmt: on\n    return x\n",
        f"def f():\n    {DOC}\n\n    # fmt: off\n    x = [1,2]\n    # fmt: on\n    return x\n",
    ),

    # What the rule leaves.
    case("separation: a gap already written", RULE, f"def f():\n    {DOC}\n\n    return 1\n"),
    case("separation: a comment below a blank line", RULE, f"def f():\n    {DOC}\n\n    # note\n    return 1\n"),
    case("separation: a comment above a blank line", RULE, f"def f():\n    {DOC}\n    # note\n\n    return 1\n"),
    case("separation: a docstring and nothing else", RULE, f"def f():\n    {DOC}\n"),
    case("separation: a joined statement", RULE, f"def f():\n    {DOC}; x = 1\n    return x\n"),
    case("separation: the module docstring", RULE, f"{DOC}\nx = 1\n"),
    case("separation: the class docstring", RULE, f"class A:\n    {DOC}\n    x = 1\n"),

    case(
        "separation: a nested function below the docstring",
        RULE,
        f"def f():\n    {DOC}\n    def g():\n        return 1\n\n    return g\n",
    ),

    case(
        "separation: a nested class below the docstring",
        RULE,
        f"def f():\n    {DOC}\n    class K:\n        pass\n\n    return K\n",
    ),

    case(
        "separation: a string below another statement is no docstring",
        RULE,
        'def f():\n    x = 1\n\n    """Not a doc."""\n    return x\n',
    ),

    case("separation: bytes are no docstring", RULE, 'def f():\n    b"""Doc."""\n    return 1\n'),
    case("separation: a block that is no function", RULE, 'if a:\n    """Doc."""\n    x = 1\n'),
]


@pytest.mark.parametrize("item", CASES, ids=lambda item: item.id)
def test_rule_case(item: Case) -> None:
    check_case(item)


def test_a_finding_points_at_the_first_statement() -> None:
    finding = findings_with(f"def f():\n    {DOC}\n    return 1\n", RULE)[0]
    assert (finding.code, finding.line) == (RULE, 3)


def test_the_rule_is_in_no_level_and_naming_it_replaces_the_tight_half() -> None:
    for level in LEVELS:
        assert RULE not in {rule.code for rule in Config.create(level).rules}

    codes = {rule.code for rule in Config.create("recommended", enable=[RULE]).rules}

    assert RULE in codes
    assert TIGHT not in codes


def test_a_noqa_on_the_first_statement_keeps_the_gap() -> None:
    text = f"def f():\n    {DOC}\n    return 1  # noqa: {RULE}\n"
    assert fix_with(text, RULE) == text


# A text for each layout of the gap below a docstring: tight, blank, several blank lines, a comment.
PAIR_TEXTS = [
    f"def f():\n    {DOC}\n    return 1\n",
    f"def f():\n    {DOC}\n\n    return 1\n",
    f"def f():\n    {DOC}\n\n\n    return 1\n",
    f"def f():\n    {DOC}\n    # note\n    return 1\n",
    f"def f():\n    {DOC}\n\n    x = 1\n\n    return x\n",
    f"class A:\n    {DOC}\n\n    def f(self):\n        {DOC}\n\n        return 1\n",
]


@pytest.mark.parametrize("text", PAIR_TEXTS)
def test_both_halves_on_never_both_fire_and_the_tight_half_owns_the_gap(text: str) -> None:
    for rules in ((RULE, TIGHT), (TIGHT, RULE)):
        assert RULE not in {finding.code for finding in findings_with(text, *rules)}
        assert fix_with(text, *rules) == fix_with(text, TIGHT)


def test_a_noqa_on_the_tight_half_hands_the_gap_to_this_rule() -> None:
    text = f"def f():\n    {DOC}\n    return 1  # noqa: {TIGHT}\n"
    assert fix_with(text, RULE, TIGHT) == f"def f():\n    {DOC}\n\n    return 1  # noqa: {TIGHT}\n"


# A body of each shape below a docstring, each written for the indent of a function body.
BODIES = {
    "one statement": "return 1",
    "two statements": "x = 1\n    return x",
    "two statements, the second a guard": "x = 1\n    assert x",
    "three statements": "x = 1\n    y = 2\n    return x + y",
    "a call, then a jump": "start()\n    return 1",
    "a guard": "if a:\n        return 0\n    return 1",
    "a multi-line statement": "x = g(\n        1,\n    )\n    return x",
    "a loop": "for i in y:\n        use(i)",
    "a base call": "super().f()\n    return 1",
    "a declaration run": "a = 1\n    b = 2\n    c = 3\n    return a",
    "a comment above the first statement": "# note\n    x = 1\n    return x",
    "a binding and its jump": "value = read(a)\n    return value",
    "an accumulator and its loop": "out = []\n    for i in a:\n        out.append(i)\n    return out",
}

OPENING = f"def f(a):\n    {DOC}\n\n    "

OPT_IN_RULES = [
    "ZA3010",
    "ZA3023",
    "ZA3024",
    "ZA3055",
    "ZA3057",
    "ZA3058",
    "ZA3059",
    "ZA3060",
    "ZA3061",
    "ZA3062",
    "ZA3063",
]


def _function(body: str, gap: str) -> str:
    return f"def f(a):\n    {DOC}\n{gap}    {body}\n"


@pytest.mark.parametrize("level", ["minimal", "recommended", "stanza"])
@pytest.mark.parametrize("body", BODIES.values(), ids=BODIES)
def test_every_level_keeps_the_blank_line_this_rule_writes(level: Level, body: str) -> None:
    config = Config.create(level, enable=[RULE])

    for gap in ("", "\n", "\n\n\n"):
        fixed = fix(_function(body, gap), config).text

        assert fixed.startswith(OPENING)
        assert fix(fixed, config).text == fixed


@pytest.mark.parametrize("mode", ["first", "last", "code", "all"])
@pytest.mark.parametrize("body", BODIES.values(), ids=BODIES)
def test_the_fixes_settle_in_every_order(mode: str, body: str) -> None:
    config = Config.create("stanza", enable=[RULE, *OPT_IN_RULES], options=Options(receiver_roots=("*",)))

    for gap in ("", "\n", "\n\n\n"):
        text = f"def f(a):\n\n    {DOC}\n{gap}    {body}\n"
        settled = fix(text, config).text

        assert settled.startswith(OPENING)
        assert fix_in_steps(text, config, mode, rounds=14) == settled


@pytest.mark.parametrize("body", BODIES.values(), ids=BODIES)
def test_the_rule_and_the_pair_rule_settle_alike_in_either_order(body: str) -> None:
    text = _function(body, "")

    assert fix_with(text, RULE, "ZA3054") == fix_with(text, "ZA3054", RULE)
    assert fix_with(text, RULE, "ZA3054").startswith(OPENING)


def test_the_rule_and_the_pair_rule_each_report_their_own_gap_once() -> None:
    text = 'def f():\n    """Doc."""\n    x = 1\n\n    return x\n'
    findings = findings_with(text, RULE, "ZA3054")

    assert sorted((finding.code, finding.line) for finding in findings) == [("ZA3054", 4), (RULE, 3)]
    assert fix_with(text, RULE, "ZA3054") == 'def f():\n    """Doc."""\n\n    x = 1\n    return x\n'


def test_a_class_docstring_and_a_method_docstring_each_take_their_own_rule() -> None:
    text = f"class A:\n    {DOC}\n    x = 1\n\n    def f(self):\n        {DOC}\n        return self.x\n"
    expected = f"class A:\n    {DOC}\n\n    x = 1\n\n    def f(self):\n        {DOC}\n\n        return self.x\n"

    assert fix_with(text, RULE, "ZA3802") == expected
    assert fix_with(text, "ZA3802", RULE) == expected
    assert sorted(finding.code for finding in findings_with(text, RULE, "ZA3802")) == [RULE, "ZA3802"]


def test_a_region_marker_below_the_docstring_takes_the_blank_line_of_this_rule() -> None:
    text = f"def f():\n    {DOC}\n    # region A\n    x = 1\n    # endregion A\n    return x\n"
    expected = f"def f():\n    {DOC}\n\n    # region A\n\n    x = 1\n\n    # endregion A\n\n    return x\n"

    assert fix_with(text, RULE, "ZA3401") == expected

    for mode in ("first", "last", "code", "all"):
        assert fix_in_steps(text, Config.create("none", enable=[RULE, "ZA3401"]), mode) == expected


@pytest.mark.parametrize("tool", ["black", "ruff"])
@pytest.mark.parametrize("body", BODIES.values(), ids=BODIES)
def test_a_formatter_keeps_what_the_rule_writes_below_a_docstring(tool: str, body: str) -> None:
    config = Config.create("stanza", enable=[RULE])
    fixed = fix(_function(body, ""), config).text
    formatted = run_formatter(tool, fixed)

    assert formatted is not None
    assert formatted.startswith(OPENING)
    assert fix(formatted, config).text == formatted


def test_the_findings_of_a_file_name_one_half_only() -> None:
    text = f"def f():\n    {DOC}\n    return 1\n\n\ndef g():\n    {DOC}\n\n    return 2\n"

    assert [finding.code for finding in lint(text, Config.create("none", enable=[RULE]))] == [RULE]
    assert [finding.code for finding in lint(text, Config.create("none", enable=[TIGHT]))] == [TIGHT]
    assert [finding.code for finding in lint(text, Config.create("none", enable=[RULE, TIGHT]))] == [TIGHT]
