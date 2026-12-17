"""One case for each behavior of the rule that removes the blank lines below a function docstring."""

from __future__ import annotations

import pytest

from nickelony_stanza import Config, Options, fix, lint
from nickelony_stanza.rules.base import Level
from tests.helpers import Case, case, check_case, findings_with, fix_in_steps, fix_with, run_formatter

RULE = "ZA3905"
DOC = '"""Doc."""'

CASES = [
    # One case for each kind of function.
    case("docstrings: def", RULE, f"def f():\n    {DOC}\n\n    return 1\n", f"def f():\n    {DOC}\n    return 1\n"),

    case(
        "docstrings: async def",
        RULE,
        f"async def f():\n    {DOC}\n\n    return await g()\n",
        f"async def f():\n    {DOC}\n    return await g()\n",
    ),

    case(
        "docstrings: a method",
        RULE,
        f"class A:\n    def f(self):\n        {DOC}\n\n        return 1\n",
        f"class A:\n    def f(self):\n        {DOC}\n        return 1\n",
    ),

    case(
        "docstrings: an async method",
        RULE,
        f"class A:\n    async def f(self):\n        {DOC}\n\n        return 1\n",
        f"class A:\n    async def f(self):\n        {DOC}\n        return 1\n",
    ),

    case(
        "docstrings: a function nested in a function",
        RULE,
        f"def f():\n    def g():\n        {DOC}\n\n        return 1\n\n    return g\n",
        f"def f():\n    def g():\n        {DOC}\n        return 1\n\n    return g\n",
    ),

    case(
        "docstrings: a function in a block",
        RULE,
        f"if a:\n    def f():\n        {DOC}\n\n        return 1\n",
        f"if a:\n    def f():\n        {DOC}\n        return 1\n",
    ),

    case(
        "docstrings: a decorated function",
        RULE,
        f"@decorate\ndef f():\n    {DOC}\n\n    return 1\n",
        f"@decorate\ndef f():\n    {DOC}\n    return 1\n",
    ),

    case(
        "docstrings: a header of several lines",
        RULE,
        f"def f(\n    a,\n    b,\n) -> int:\n    {DOC}\n\n    return a\n",
        f"def f(\n    a,\n    b,\n) -> int:\n    {DOC}\n    return a\n",
    ),

    # The size of the docstring and of the gap.
    case(
        "docstrings: a multi-line docstring",
        RULE,
        'def f():\n    """Doc.\n\n    More.\n    """\n\n    return 1\n',
        'def f():\n    """Doc.\n\n    More.\n    """\n    return 1\n',
    ),

    case(
        "docstrings: a docstring that ends with a quote",
        RULE,
        "def f():\n    '''Say \"hi\"'''\n\n    return 1\n",
        "def f():\n    '''Say \"hi\"'''\n    return 1\n",
    ),

    case(
        "docstrings: a raw docstring",
        RULE,
        'def f():\n    r"""Doc \\d."""\n\n    return 1\n',
        'def f():\n    r"""Doc \\d."""\n    return 1\n',
    ),

    case(
        "docstrings: several blank lines",
        RULE,
        f"def f():\n    {DOC}\n\n\n\n    return 1\n",
        f"def f():\n    {DOC}\n    return 1\n",
    ),

    case(
        "docstrings: a line of spaces is a blank line",
        RULE,
        f"def f():\n    {DOC}\n   \n    return 1\n",
        f"def f():\n    {DOC}\n    return 1\n",
    ),

    case("docstrings: a body that already touches the docstring", RULE, f"def f():\n    {DOC}\n    return 1\n"),
    case("docstrings: a docstring and nothing else", RULE, f"def f():\n    {DOC}\n"),

    case(
        "docstrings: a trailing comment on the docstring line",
        RULE,
        f"def f():\n    {DOC}  # note\n\n    return 1\n",
        f"def f():\n    {DOC}  # note\n    return 1\n",
    ),

    case("docstrings: tabs", RULE, f"def f():\n\t{DOC}\n\n\treturn 1\n", f"def f():\n\t{DOC}\n\treturn 1\n"),

    case(
        "docstrings: CRLF",
        RULE,
        f"def f():\r\n    {DOC}\r\n\r\n    return 1\r\n",
        f"def f():\r\n    {DOC}\r\n    return 1\r\n",
    ),

    case(
        "docstrings: CRLF and several blank lines",
        RULE,
        f"def f():\r\n    {DOC}\r\n\r\n\r\n    return 1\r\n",
        f"def f():\r\n    {DOC}\r\n    return 1\r\n",
    ),

    case(
        "docstrings: CRLF and a multi-line docstring",
        RULE,
        'def f():\r\n    """Doc.\r\n\r\n    More.\r\n    """\r\n\r\n    return 1\r\n',
        'def f():\r\n    """Doc.\r\n\r\n    More.\r\n    """\r\n    return 1\r\n',
    ),

    case(
        "docstrings: CR",
        RULE,
        f"def f():\r    {DOC}\r\r    return 1\r",
        f"def f():\r    {DOC}\r    return 1\r",
    ),

    case(
        "docstrings: the docstring at the end of the file",
        RULE,
        f"x = 1\n\n\ndef f():\n    {DOC}\n\n    return 1",
        f"x = 1\n\n\ndef f():\n    {DOC}\n    return 1",
    ),

    # The first statement of the body.
    case(
        "docstrings: a loop below",
        RULE,
        f"def f():\n    {DOC}\n\n    for i in y:\n        x = i\n",
        f"def f():\n    {DOC}\n    for i in y:\n        x = i\n",
    ),

    case(
        "docstrings: a with block below",
        RULE,
        f"def f():\n    {DOC}\n\n    with a:\n        x = 1\n",
        f"def f():\n    {DOC}\n    with a:\n        x = 1\n",
    ),

    case(
        "docstrings: a multi-line statement below",
        RULE,
        f"def f():\n    {DOC}\n\n    return g(\n        1,\n    )\n",
        f"def f():\n    {DOC}\n    return g(\n        1,\n    )\n",
    ),

    case(
        "docstrings: an import below",
        RULE,
        f"def f():\n    {DOC}\n\n    import os\n\n    return os\n",
        f"def f():\n    {DOC}\n    import os\n\n    return os\n",
    ),

    case(
        "docstrings: a guard below",
        RULE,
        f"def f(a):\n    {DOC}\n\n    if a is None:\n        return 0\n\n    return a\n",
        f"def f(a):\n    {DOC}\n    if a is None:\n        return 0\n\n    return a\n",
    ),

    case(
        "docstrings: only the gap below the docstring goes",
        RULE,
        f"def f():\n    {DOC}\n\n    a = 1\n\n    b = 2\n\n    return a + b\n",
        f"def f():\n    {DOC}\n    a = 1\n\n    b = 2\n\n    return a + b\n",
    ),

    case(
        "docstrings: the blank line above the docstring is the gap of the header",
        RULE,
        f"def f():\n\n    {DOC}\n\n    return 1\n",
        f"def f():\n\n    {DOC}\n    return 1\n",
    ),

    # A comment in the gap keeps it, as it does in C#.
    case("docstrings: a comment in the gap", RULE, f"def f():\n    {DOC}\n\n    # note\n    return 1\n"),
    case("docstrings: a comment right below", RULE, f"def f():\n    {DOC}\n    # note\n\n    return 1\n"),

    case(
        "docstrings: a comment with a blank line on each side",
        RULE,
        f"def f():\n    {DOC}\n\n    # note\n\n    return 1\n",
    ),

    case("docstrings: a tool directive in the gap", RULE, f"def f():\n    {DOC}\n\n    # type: ignore\n    return 1\n"),

    case(
        "docstrings: a fmt region keeps the gap",
        RULE,
        f"def f():\n    {DOC}\n    # fmt: off\n\n    x = [1,2]\n    # fmt: on\n    return x\n",
    ),

    # What the rule leaves.
    case("docstrings: the module docstring", RULE, f"{DOC}\n\nx = 1\n"),
    case("docstrings: the module docstring above a function", RULE, f"{DOC}\n\n\ndef f():\n    return 1\n"),
    case("docstrings: the class docstring", RULE, f"class A:\n    {DOC}\n\n    x = 1\n"),

    case(
        "docstrings: the class docstring above a method",
        RULE,
        f"class A:\n    {DOC}\n\n    def f(self):\n        return 1\n",
    ),

    case(
        "docstrings: a nested function below the docstring",
        RULE,
        f"def f():\n    {DOC}\n\n    def g():\n        return 1\n\n    return g\n",
    ),

    case(
        "docstrings: an async nested function below the docstring",
        RULE,
        f"def f():\n    {DOC}\n\n    async def g():\n        return 1\n\n    return g\n",
    ),

    case(
        "docstrings: a decorated nested function below the docstring",
        RULE,
        f"def f():\n    {DOC}\n\n    @decorate\n    def g():\n        return 1\n\n    return g\n",
    ),

    case(
        "docstrings: a nested class below the docstring",
        RULE,
        f"def f():\n    {DOC}\n\n    class K:\n        pass\n\n    return K\n",
    ),

    case(
        "docstrings: a second string is no docstring",
        RULE,
        f'def f():\n    {DOC}\n    """Not a doc."""\n\n    return 1\n',
    ),

    case(
        "docstrings: a string below another statement is no docstring",
        RULE,
        'def f():\n    x = 1\n\n    """Not a doc."""\n    return x\n',
    ),

    case("docstrings: bytes are no docstring", RULE, 'def f():\n    b"""Doc."""\n\n    return 1\n'),
    case("docstrings: an f-string is no docstring", RULE, 'def f(a):\n    f"""Doc {a}."""\n\n    return 1\n'),
    case("docstrings: a sum of strings is no docstring", RULE, 'def f():\n    "a" + "b"\n\n    return 1\n'),
    case("docstrings: a string that is assigned", RULE, 'def f():\n    doc = """Doc."""\n\n    return doc\n'),
    case("docstrings: a block that is no function", RULE, 'if a:\n    """Doc."""\n\n    x = 1\n'),
    case("docstrings: a joined statement", RULE, 'def f():\n    """Doc."""; x = 1\n\n    return x\n'),
]


@pytest.mark.parametrize("item", CASES, ids=lambda item: item.id)
def test_rule_case(item: Case) -> None:
    check_case(item)


def test_a_finding_points_at_the_first_blank_line() -> None:
    finding = findings_with(f"def f():\n    {DOC}\n\n\n    return 1\n", RULE)[0]
    assert (finding.code, finding.line) == (RULE, 3)


def test_the_rule_is_in_the_recommended_level() -> None:
    assert RULE in {rule.code for rule in Config.create("recommended").rules}


def test_a_noqa_on_the_first_statement_keeps_the_gap() -> None:
    text = f"def f():\n    {DOC}\n\n    return 1  # noqa: {RULE}\n"
    assert fix_with(text, RULE) == text


def test_a_noqa_for_another_rule_keeps_the_rule_on() -> None:
    text = f"def f():\n    {DOC}\n\n    return 1  # noqa: ZA3054\n"
    assert fix_with(text, RULE) == f"def f():\n    {DOC}\n    return 1  # noqa: ZA3054\n"


# A body of each shape below a docstring, each written for the indent of a function body.
BODIES = {
    "one statement": "return 1",
    "two statements": "x = 1\n\n    return x",
    "two statements, the second a guard": "x = 1\n\n    assert x",
    "three statements": "x = 1\n\n    y = 2\n\n    return x + y",
    "a call, then a jump": "start()\n\n    return 1",
    "a guard": "if a:\n        return 0\n\n    return 1",
    "a multi-line statement": "x = g(\n        1,\n    )\n\n    return x",
    "a loop": "for i in y:\n        use(i)",
    "a base call": "super().f()\n\n    return 1",
    "a declaration run": "a = 1\n\n    b = 2\n\n    c = 3\n\n    return a",
    "a comment above the second statement": "x = 1\n\n    # note\n    return x",
}

LEVELS: tuple[Level, ...] = ("minimal", "recommended", "stanza")
OPENING = f"def f(a):\n    {DOC}\n    "


def _function(body: str, *, padded: bool) -> str:
    return f"def f(a):\n    {DOC}\n{chr(10) if padded else ''}    {body}\n"


@pytest.mark.parametrize("level", LEVELS)
@pytest.mark.parametrize("body", BODIES.values(), ids=BODIES)
def test_no_rule_writes_a_blank_line_below_the_docstring_and_the_rule_removes_it(level: Level, body: str) -> None:
    config = Config.create(level)
    padded = fix(_function(body, padded=True), config).text
    tight = fix(_function(body, padded=False), config).text

    assert padded.startswith(OPENING) == (level != "minimal")
    assert tight.startswith(OPENING)
    assert fix(padded, config).text == padded
    assert fix(tight, config).text == tight


@pytest.mark.parametrize("body", BODIES.values(), ids=BODIES)
def test_the_opt_in_rules_write_none_either(body: str) -> None:
    everything = Config.create(
        "stanza", enable=["ZA3010", "ZA3023", "ZA3024", "ZA3055", "ZA3057", "ZA3060", "ZA3061", "ZA3063"]
    )

    for padded in (True, False):
        assert fix(_function(body, padded=padded), everything).text.startswith(OPENING)


@pytest.mark.parametrize("mode", ["first", "last", "code", "all"])
@pytest.mark.parametrize("body", BODIES.values(), ids=BODIES)
def test_the_fixes_settle_in_every_order(mode: str, body: str) -> None:
    config = Config.create("stanza")
    text = f"def f(a):\n\n    {DOC}\n\n    {body}\n"
    settled = fix(text, config).text

    assert settled.startswith(OPENING)
    assert fix_in_steps(text, config, mode, rounds=12) == settled


# A body that a relationship rule reads from its first statement, which opens the body right below the docstring.
RELATED_BODIES = {
    "a binding and its jump": "value = read(x)\n\n    return value",
    "a binding and its guard": "value = read(x)\n\n    if value is None:\n        return 0\n\n    return value",
    "a binding and its assertion": "value = read(x)\n\n    assert value is not None\n    use(value)",
    "dependent bindings": "a = read(x)\n\n    b = f(a)\n\n    c = g(b)\n\n    return c",
    "an initialization and its calls": "item = Item()\n\n    item.start()\n    item.stop()\n\n    return item",
    "a receiver group": "db.first()\n\n    db.second()\n\n    return db",
    "an accumulator and its loop": "out = []\n\n    for i in x:\n        out.append(i)\n\n    return out",
}

RELATED_RULES = [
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
    "ZA3064",
]


# At none the relationship rules meet the docstring rule without ZA3054, which owns a two-unit body at Stanza.
@pytest.mark.parametrize("level", ["stanza", "none"])
@pytest.mark.parametrize("mode", ["first", "last", "code", "all"])
@pytest.mark.parametrize("body", RELATED_BODIES.values(), ids=RELATED_BODIES)
def test_a_body_a_relationship_rule_reads_settles_the_same_below_the_docstring_in_every_order(
    level: Level, mode: str, body: str
) -> None:
    config = Config.create(level, enable=[RULE, *RELATED_RULES], options=Options(receiver_roots=("*",)))
    settled = fix(f"def f(x):\n    {DOC}\n\n    {body}\n", config).text

    assert settled.startswith(f"def f(x):\n    {DOC}\n    ")

    for gap in ("", "\n", "\n\n\n"):
        assert fix_in_steps(f"def f(x):\n    {DOC}\n{gap}    {body}\n", config, mode, rounds=14) == settled


def test_the_jump_rule_and_the_docstring_rule_settle_alike_in_every_order() -> None:
    config = Config.create("none", enable=[RULE, "ZA3059"])
    text = f"def f(x):\n    {DOC}\n\n    value = read(x)\n\n    return value\n"
    settled = f"def f(x):\n    {DOC}\n    value = read(x)\n    return value\n"

    for mode in ("first", "last", "code", "all"):
        assert fix_in_steps(text, config, mode) == settled
        assert fix_in_steps(settled, config, mode) == settled


# A body that a rule reads at the start of the body, with the options that make the rule judge it.
OPENING_BODIES = {
    "ZA3052": ("a = 1\n\n    b = 2\n\n    c = 3", Options(max_loose_run_size=2)),
    "ZA3059": ("value = read(x)\n\n    return value", Options()),
    "ZA3062": ("item = Item()\n\n    item.start()\n    item.stop()", Options()),
}

# What stands between a function docstring and the first statement of its body.
OPENING_GAPS = {
    "directly": "\n    ",
    "a comment": "\n    # note\n    ",
    "a join": "; ",
    "several blank lines": "\n\n\n    ",
}


def _without_docstring(text: str) -> str:
    """Reads a function the way it reads with no docstring: the docstring goes, and the blank lines it left go too."""
    return (
        text.replace(f"{DOC}; ", "")
        .replace(f"    {DOC}\n", "", 1)
        .replace("\n\n\n", "\n")
        .replace("\n\n    # note", "\n    # note")
    )


@pytest.mark.parametrize("mode", ["first", "last", "code", "all"])
@pytest.mark.parametrize("with_docstring_rule", [False, True], ids=["alone", "with the docstring rule"])
@pytest.mark.parametrize("gap", OPENING_GAPS.values(), ids=OPENING_GAPS)
@pytest.mark.parametrize("code", OPENING_BODIES)
def test_a_pair_below_the_docstring_reads_as_the_pair_at_the_start_of_the_body(
    code: str, gap: str, with_docstring_rule: bool, mode: str
) -> None:
    body, options = OPENING_BODIES[code]

    config = Config.create("none", enable=[code, RULE] if with_docstring_rule else [code], options=options)
    comment = "    # note\n" if "#" in gap else ""
    reference = f"def f(x):\n{comment}    {body}\n"
    text = f"def f(x):\n    {DOC}{gap}{body}\n"
    reported = sorted(finding.code for finding in lint(text, config) if finding.code != RULE)

    assert reported == sorted(finding.code for finding in lint(reference, config))
    assert set(reported) == {code}

    fixed = fix_in_steps(text, config, mode, rounds=8)

    assert _without_docstring(fixed) == fix_in_steps(reference, config, mode, rounds=8)


# A jump that follows a single-line statement stays tight, and a docstring above that statement is no line of its stanza.
@pytest.mark.parametrize("gap", OPENING_GAPS.values(), ids=OPENING_GAPS)
@pytest.mark.parametrize("enable", [[], ["ZA3059"]], ids=["alone", "with the jump rule"])
def test_a_one_line_stanza_below_the_docstring_keeps_its_jump_tight(gap: str, enable: list[str]) -> None:
    config = Config.create("stanza", enable=enable)
    comment = "    # note\n" if "#" in gap else ""
    text = f"def f(x):\n    {DOC}{gap}a = read(x)\n    return a\n    dead()\n"
    reference = f"def f(x):\n{comment}    a = read(x)\n    return a\n    dead()\n"

    assert lint(reference, config) == []
    assert "ZA3013" not in {finding.code for finding in lint(text, config)}


UNITS = ["x = 1", "return 1", "assert a", "use(a)", "a.b = 1", "await g()", "yield a"]


@pytest.mark.parametrize("first", UNITS)
@pytest.mark.parametrize("second", UNITS)
def test_a_docstring_above_two_single_line_units_loses_both_gaps(first: str, second: str) -> None:
    spaced = f'async def f(a):\n    """Doc."""\n\n    {first}\n\n    {second}\n'
    tight = f'async def f(a):\n    """Doc."""\n    {first}\n    {second}\n'

    assert fix(spaced, Config.create("stanza")).text == tight
    assert fix_with(spaced, RULE, "ZA3054") == tight
    assert fix_with(spaced, "ZA3054", RULE) == tight


@pytest.mark.parametrize("first", UNITS)
def test_a_docstring_above_one_single_line_unit_loses_the_gap(first: str) -> None:
    spaced = f'async def f(a):\n    """Doc."""\n\n    {first}\n'
    tight = f'async def f(a):\n    """Doc."""\n    {first}\n'

    for rules in ((RULE,), (RULE, "ZA3054"), ("ZA3054", RULE)):
        assert fix_with(spaced, *rules) == tight


def test_the_pair_rule_alone_leaves_the_gap_below_a_docstring() -> None:
    one = 'def f():\n    """Doc."""\n\n    return 1\n'
    two = 'def f():\n    """Doc."""\n\n    x = 1\n\n    return x\n'

    assert fix_with(one, "ZA3054") == one
    assert fix_with(two, "ZA3054") == 'def f():\n    """Doc."""\n\n    x = 1\n    return x\n'
    assert fix_with(two, RULE) == 'def f():\n    """Doc."""\n    x = 1\n\n    return x\n'
    assert fix_with(two, RULE, "ZA3054") == 'def f():\n    """Doc."""\n    x = 1\n    return x\n'


def test_the_rule_and_the_pair_rule_each_report_their_own_gap_once() -> None:
    text = 'def f():\n    """Doc."""\n\n    x = 1\n\n    return x\n'
    findings = findings_with(text, RULE, "ZA3054")

    assert sorted((finding.code, finding.line) for finding in findings) == [("ZA3054", 5), (RULE, 3)]


def test_a_relationship_rule_in_place_of_the_pair_rule_leaves_the_docstring_gap_to_this_rule() -> None:
    text = 'def f():\n    """Doc."""\n\n    x = get()\n\n    return x\n'
    config = Config.create("none", enable=[RULE, "ZA3059"])

    assert fix(text, config).text == 'def f():\n    """Doc."""\n    x = get()\n    return x\n'


def test_a_noqa_on_the_pair_leaves_the_pair_gap_and_not_the_docstring_gap() -> None:
    text = 'def f():\n    """Doc."""\n\n    x = 1\n\n    return x  # noqa: ZA3054\n'
    assert fix_with(text, RULE, "ZA3054") == 'def f():\n    """Doc."""\n    x = 1\n\n    return x  # noqa: ZA3054\n'


def test_the_header_gap_the_docstring_gap_and_the_pair_gap_settle_together() -> None:
    text = 'def f():\n\n    """Doc."""\n\n    a = 1\n\n    return a\n'

    assert fix_with(text, RULE, "ZA3054", "ZA3203") == 'def f():\n    """Doc."""\n    a = 1\n    return a\n'
    assert fix_with(text, RULE, "ZA3203") == 'def f():\n    """Doc."""\n    a = 1\n\n    return a\n'


def test_the_class_and_module_docstrings_keep_the_gap_the_other_rules_ask_for() -> None:
    config = Config.create("stanza")
    fixed_class = fix('class A:\n    """Doc."""\n    x = 1\n    y = 2\n', config).text

    assert fixed_class == 'class A:\n    """Doc."""\n\n    x = 1\n    y = 2\n'
    assert fix('"""Doc."""\nx = 1\ny = 2\n', config).text == '"""Doc."""\n\nx = 1\ny = 2\n'


FORMATTED = [
    'def f():\n    """Doc."""\n    return 1\n',
    'def f():\n    """Doc."""\n    x = g(\n        1,\n    )\n\n    return x\n',
    'class A:\n    def f(self):\n        """Doc."""\n        return 1\n',
    'def f():\n    """Doc."""\n    # note\n    return 1\n',
    'def f():\n    """Doc."""\n\n    def g():\n        return 1\n\n    return g\n',
    'async def f():\n    """Doc.\n\n    More.\n    """\n    await g()\n',
]


@pytest.mark.parametrize("text", FORMATTED)
@pytest.mark.parametrize("tool", ["black", "ruff"])
def test_a_formatter_keeps_the_texts_the_rule_leaves(tool: str, text: str) -> None:
    assert run_formatter(tool, text) == text
    assert fix(text, Config.create("stanza")).text == text


@pytest.mark.parametrize("tool", ["black", "ruff"])
@pytest.mark.parametrize("body", BODIES.values(), ids=BODIES)
def test_a_formatter_keeps_what_the_rule_writes_below_a_docstring(tool: str, body: str) -> None:
    config = Config.create("stanza")
    fixed = fix(_function(body, padded=True), config).text
    formatted = run_formatter(tool, fixed)

    assert formatted is not None
    assert formatted.startswith(OPENING)
    assert fix(formatted, config).text == formatted


@pytest.mark.parametrize("tool", ["black", "ruff"])
def test_a_formatter_writes_a_blank_line_below_a_docstring_only_above_a_definition(tool: str) -> None:
    plain = f"def f():\n    {DOC}\n    return 1\n"
    nested = f"def f():\n    {DOC}\n    def g():\n        return 1\n\n    return g\n"

    assert run_formatter(tool, plain) == plain
    assert run_formatter(tool, nested) == f"def f():\n    {DOC}\n\n    def g():\n        return 1\n\n    return g\n"
