"""One case for each behavior of the rules whose gaps a formatter also writes: the lists, the imports, the decorators and the runs."""

from __future__ import annotations

import pytest

from nickelony_stanza import Config, ConfigError, fix
from nickelony_stanza.config import config_from_table
from nickelony_stanza.rules import ALL_RULES
from tests.helpers import Case, case, check_case, findings_with, fix_with

TIGHT_CALL = "f(\n    a(\n        1,\n    ),\n    b,\n)\n"
LOOSE_CALL = "f(\n    a(\n        1,\n    ),\n\n    b,\n)\n"

CASES = [
    # ZA3141, ZA3142 and ZA3143: collection elements.
    case(
        "ZA3141: a multi-line element of a list",
        "ZA3141",
        "x = [\n    a(\n        1,\n    ),\n    b,\n]\n",
        "x = [\n    a(\n        1,\n    ),\n\n    b,\n]\n",
    ),

    case(
        "ZA3141: a multi-line value of a dict",
        "ZA3141",
        "x = {\n    'a': [\n        1,\n    ],\n    'b': 2,\n}\n",
        "x = {\n    'a': [\n        1,\n    ],\n\n    'b': 2,\n}\n",
    ),

    case(
        "ZA3141: a tuple in parentheses and a set",
        "ZA3141",
        "x = (\n    a(\n        1,\n    ),\n    b,\n)\ny = {\n    c,\n    d(\n        2,\n    ),\n}\n",
        "x = (\n    a(\n        1,\n    ),\n\n    b,\n)\ny = {\n    c,\n\n    d(\n        2,\n    ),\n}\n",
    ),

    case("ZA3141: two single-line elements stay as written", "ZA3141", "x = [\n    a,\n    b,\n]\n"),
    case("ZA3141: a bare tuple is no list", "ZA3141", "x = a(\n    1,\n), b\n"),

    case(
        "ZA3141: a bare tuple whose first element is in parentheses is no list",
        "ZA3141",
        "x = (1), [\n    2,\n]\nd[(1), [\n    2,\n]]\n",
    ),

    case(
        "ZA3141: a tuple in parentheses after text that is not ASCII, whose offsets count bytes",
        "ZA3141",
        "y = 'é'; x = (\n    a(\n        1,\n    ),\n    b,\n)\n",
        "y = 'é'; x = (\n    a(\n        1,\n    ),\n\n    b,\n)\n",
    ),

    case(
        "ZA3141: a tuple in parentheses whose first element is in parentheses too",
        "ZA3141",
        "x = (\n    (1),\n    [\n        2,\n    ],\n)\n",
        "x = (\n    (1),\n\n    [\n        2,\n    ],\n)\n",
    ),

    case(
        "ZA3141: a comment above an element moves with it",
        "ZA3141",
        "x = [\n    a(\n        1,\n    ),\n    # two\n    b,\n]\n",
        "x = [\n    a(\n        1,\n    ),\n\n    # two\n    b,\n]\n",
    ),

    case(
        "ZA3141: a tool directive keeps the gap as written",
        "ZA3141",
        "x = [\n    a(\n        1,\n    ),\n    # type: ignore\n    b,\n]\n",
    ),

    case(
        "ZA3141: a fmt off region keeps the gap as written",
        "ZA3141",
        "# fmt: off\nx = [\n    a(\n        1,\n    ),\n    b,\n]\n# fmt: on\n",
    ),

    case(
        "ZA3142: a blank line beside a multi-line element",
        "ZA3142",
        "x = [\n    a(\n        1,\n    ),\n\n    b,\n]\n",
        "x = [\n    a(\n        1,\n    ),\n    b,\n]\n",
    ),

    case(
        "ZA3142: a comment keeps the blank line",
        "ZA3142",
        "x = [\n    a(\n        1,\n    ),\n\n    # two\n    b,\n]\n",
    ),

    case("ZA3142: two single-line elements are not its", "ZA3142", "x = [\n    a,\n\n    b,\n]\n"),
    case("ZA3143: two single-line elements", "ZA3143", "x = [\n    a,\n\n    b,\n]\n", "x = [\n    a,\n    b,\n]\n"),

    case(
        "ZA3143: several blank lines go at once",
        "ZA3143",
        "x = [\n    a,\n\n\n    b,\n]\n",
        "x = [\n    a,\n    b,\n]\n",
    ),

    case("ZA3143: a multi-line element is not its", "ZA3143", "x = [\n    a(\n        1,\n    ),\n\n    b,\n]\n"),
    # ZA3151, ZA3152 and ZA3153: arguments.
    case("ZA3151: a multi-line argument", "ZA3151", TIGHT_CALL, LOOSE_CALL),

    case(
        "ZA3151: a keyword argument and a double star",
        "ZA3151",
        "f(\n    a=g(\n        1,\n    ),\n    **rest,\n)\n",
        "f(\n    a=g(\n        1,\n    ),\n\n    **rest,\n)\n",
    ),

    case(
        "ZA3151: the bases of a class",
        "ZA3151",
        "class A(\n    B,\n    metaclass=make(\n        1,\n    ),\n):\n    pass\n",
        "class A(\n    B,\n\n    metaclass=make(\n        1,\n    ),\n):\n    pass\n",
    ),

    case("ZA3151: two arguments on one line share it", "ZA3151", "f(a(\n    1,\n), b)\n"),
    case("ZA3152: a blank line beside a multi-line argument", "ZA3152", LOOSE_CALL, TIGHT_CALL),
    case("ZA3153: two single-line arguments", "ZA3153", "f(\n    a,\n\n    b,\n)\n", "f(\n    a,\n    b,\n)\n"),

    # ZA3161, ZA3162 and ZA3163: parameters.
    case(
        "ZA3161: a parameter with a multi-line default",
        "ZA3161",
        "def f(\n    a=g(\n        1,\n    ),\n    b=2,\n):\n    pass\n",
        "def f(\n    a=g(\n        1,\n    ),\n\n    b=2,\n):\n    pass\n",
    ),

    case(
        "ZA3161: a star on a line of its own keeps the gap as written",
        "ZA3161",
        "def f(\n    a=g(\n        1,\n    ),\n    *,\n    b=2,\n):\n    pass\n",
    ),

    case(
        "ZA3161: the keyword-only parameters and the double star",
        "ZA3161",
        "def f(\n    *,\n    a: int,\n    b: list[\n        int\n    ],\n    **rest,\n):\n    pass\n",
        "def f(\n    *,\n    a: int,\n\n    b: list[\n        int\n    ],\n\n    **rest,\n):\n    pass\n",
    ),

    case(
        "ZA3162: a blank line beside a multi-line parameter",
        "ZA3162",
        "def f(\n    a=g(\n        1,\n    ),\n\n    b=2,\n):\n    pass\n",
        "def f(\n    a=g(\n        1,\n    ),\n    b=2,\n):\n    pass\n",
    ),

    case(
        "ZA3163: two single-line parameters",
        "ZA3163",
        "def f(\n    a,\n\n    b,\n):\n    pass\n",
        "def f(\n    a,\n    b,\n):\n    pass\n",
    ),

    case("ZA3163: a lambda", "ZA3163", "g = lambda a, \\\n    b: a\n"),

    # ZA3020: import groups.
    case(
        "ZA3020: the four kinds",
        "ZA3020",
        "from __future__ import annotations\nimport os\nfrom pathlib import Path\nfrom . import models\n",
        "from __future__ import annotations\n\nimport os\n\nfrom pathlib import Path\n\nfrom . import models\n",
    ),

    case(
        "ZA3020: two imports of one kind",
        "ZA3020",
        "import os\nimport sys\nfrom a import b\nfrom c import d\n",
        "import os\nimport sys\n\nfrom a import b\nfrom c import d\n",
    ),

    case("ZA3020: a blank line between imports of one kind stays", "ZA3020", "import os\n\nimport sys\n"),

    case(
        "ZA3020: a comment moves with the import below it",
        "ZA3020",
        "import os\n# paths\nfrom pathlib import Path\n",
        "import os\n\n# paths\nfrom pathlib import Path\n",
    ),

    case(
        "ZA3020: the imports of a function",
        "ZA3020",
        "def f():\n    import os\n    from . import a\n    return os, a\n",
        "def f():\n    import os\n\n    from . import a\n    return os, a\n",
    ),

    case("ZA3020: the gap below the imports is not its", "ZA3020", "import os\nx = 1\n"),

    # ZA3701: decorators.
    case(
        "ZA3701: the blank lines below each decorator",
        "ZA3701",
        "@a\n\n@b(\n    1,\n)\n\n\ndef f():\n    pass\n",
        "@a\n@b(\n    1,\n)\ndef f():\n    pass\n",
    ),

    case(
        "ZA3701: a method and an async function",
        "ZA3701",
        "class A:\n    @property\n\n    def x(self):\n        pass\n\n    @a\n\n    async def y(self):\n        pass\n",
        "class A:\n    @property\n    def x(self):\n        pass\n\n    @a\n    async def y(self):\n        pass\n",
    ),

    case("ZA3701: a comment keeps the gap as written", "ZA3701", "@a\n\n# why\ndef f():\n    pass\n"),

    case(
        "ZA3701: a trailing comment is no part of the gap",
        "ZA3701",
        "@a  # why\n\ndef f():\n    pass\n",
        "@a  # why\ndef f():\n    pass\n",
    ),

    case("ZA3701: a fmt off region keeps the gap", "ZA3701", "# fmt: off\n@a\n\ndef f():\n    pass\n# fmt: on\n"),

    # ZA3051: runs of blank lines.
    case(
        "ZA3051: a run in a body keeps one",
        "ZA3051",
        "def f():\n    a()\n\n\n    b()\n",
        "def f():\n    a()\n\n    b()\n",
    ),

    case("ZA3051: a top-level run beside no definition keeps one", "ZA3051", "a = 1\n\n\nb = 2\n", "a = 1\n\nb = 2\n"),

    case(
        "ZA3051: a top-level run beside a definition keeps two",
        "ZA3051",
        "a = 1\n\n\n\ndef f():\n    pass\n\n\n\nb = 2\n",
        "a = 1\n\n\ndef f():\n    pass\n\n\nb = 2\n",
    ),

    case("ZA3051: two lines beside a decorated class", "ZA3051", "a = 1\n\n\n@dataclass\nclass A:\n    pass\n"),
    case("ZA3051: a block that ends in a definition", "ZA3051", "if a:\n    def f():\n        pass\n\n\nb = 2\n"),

    case(
        "ZA3051: a nested definition keeps one",
        "ZA3051",
        "def g():\n    a = 1\n\n\n    def f():\n        pass\n",
        "def g():\n    a = 1\n\n    def f():\n        pass\n",
    ),

    case("ZA3051: a comment ends a run", "ZA3051", "a = 1\n\n\n# note\n\n\nb = 2\n", "a = 1\n\n# note\n\nb = 2\n"),
    case("ZA3051: a string keeps its blank lines", "ZA3051", 'x = """a\n\n\nb"""\n'),
    case("ZA3051: inside brackets", "ZA3051", "x = [\n    a,\n\n\n    b,\n]\n", "x = [\n    a,\n\n    b,\n]\n"),
    case("ZA3051: a fmt off region keeps its runs", "ZA3051", "# fmt: off\na = 1\n\n\nb = 2\n# fmt: on\n"),
    case("ZA3051: the end of the file", "ZA3051", "a = 1\n\n\n", "a = 1\n\n"),
]


@pytest.mark.parametrize("item", CASES, ids=lambda item: item.id)
def test_rule_case(item: Case) -> None:
    check_case(item)


@pytest.mark.parametrize(("separate", "keep"), [("ZA3141", "ZA3142"), ("ZA3151", "ZA3152"), ("ZA3161", "ZA3162")])
def test_the_tight_half_owns_a_gap_both_halves_judge(separate: str, keep: str) -> None:
    text = {"ZA3141": "x = [\n    a(\n        1,\n    ),\n    b,\n]\n", "ZA3151": TIGHT_CALL}.get(
        separate, "def f(\n    a=g(\n        1,\n    ),\n    b=2,\n):\n    pass\n"
    )

    assert fix_with(text, separate, keep) == text


def test_a_noqa_over_the_tight_half_hands_the_gap_to_the_separating_half() -> None:
    text = "f(\n    a(\n        1,\n    ),\n    b,  # noqa: ZA3152\n)\n"
    assert fix_with(text, "ZA3151", "ZA3152") == "f(\n    a(\n        1,\n    ),\n\n    b,  # noqa: ZA3152\n)\n"


def test_a_noqa_silences_an_element_finding() -> None:
    assert fix_with("f(\n    a(\n        1,\n    ),\n    b,  # noqa: ZA3151\n)\n", "ZA3151").count("\n\n") == 0


def test_the_collapse_leaves_a_run_another_rule_removes_to_that_rule() -> None:
    text = "x = [\n    a,\n\n\n    b,\n]\n"
    codes = {finding.code for finding in findings_with(text, "ZA3051", "ZA3143")}

    assert codes == {"ZA3143"}
    assert fix_with(text, "ZA3051", "ZA3143") == "x = [\n    a,\n    b,\n]\n"


def test_the_formatter_last_word_swaps_each_rule_a_formatter_undoes_for_its_tight_half() -> None:
    stanza = {rule.code for rule in Config.create("stanza").rules}
    formatter = {rule.code for rule in Config.create("stanza", last_word="formatter").rules}
    undone = {rule.code for rule in ALL_RULES if rule.formatter_undoes}

    assert undone == {"ZA3020", "ZA3141", "ZA3151", "ZA3161"}
    assert undone <= stanza
    assert stanza - formatter == undone
    assert formatter - stanza == {"ZA3142", "ZA3152", "ZA3162"}


def test_the_last_word_changes_no_level_below_stanza() -> None:
    for level in ("none", "minimal", "recommended"):
        assert Config.create(level).rules == Config.create(level, last_word="formatter").rules


def test_a_rule_the_project_names_wins_over_the_last_word() -> None:
    config = Config.create("stanza", enable=["ZA3141"], disable=["ZA3152"], last_word="formatter")
    codes = {rule.code for rule in config.rules}

    assert "ZA3141" in codes
    assert "ZA3142" not in codes
    assert "ZA3152" not in codes


def test_the_last_word_is_read_from_the_table_and_checked() -> None:
    assert config_from_table({"last-word": "formatter"}).last_word == "formatter"
    assert config_from_table({}).last_word == "stanza"

    with pytest.raises(ConfigError):
        config_from_table({"last-word": "black"})


def test_the_stanza_level_settles_a_file_where_every_new_rule_meets_the_others() -> None:
    text = (
        "import os\nfrom . import a\n@dec\n\ndef f(\n    x=g(\n        1,\n    ),\n\n\n    y=2,\n):\n"
        "    if x:\n        return [\n            a,\n\n            b(\n                1,\n            ),\n        ]\n\n\n\n    return y\n"
    )

    config = Config.create("stanza")
    fixed = fix(text, config).text

    assert fix(fixed, config).text == fixed
    assert fix(fixed, Config.create("stanza", last_word="formatter")).text != fixed
