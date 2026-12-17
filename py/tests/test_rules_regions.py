"""One case for each behavior of the three region rules, and for how they settle with the rules around them."""

from __future__ import annotations

from typing import Literal

import pytest

from nickelony_stanza import Config, Options, fix, lint
from nickelony_stanza.analysis.source import SourceFile
from nickelony_stanza.config import ConfigError, config_from_table
from nickelony_stanza.engine import apply_edits
from nickelony_stanza.options import RegionPadding
from nickelony_stanza.rules.base import Level
from tests.helpers import (
    Case,
    apply_each_finding,
    case,
    check_case,
    config_for,
    findings_with,
    fix_in_steps,
    fix_with,
    run_formatter,
)

PAD = "ZA3401"
NAME = "ZA3405"
EMPTY = "ZA3407"
TIGHT = Options(region_padding="tight")

PADDING_CASES = [
    # What the rule writes.
    case(
        "padding: a region between statements gets a blank line on each side of both markers",
        PAD,
        "a = 1\n# region X\nb = 2\n# endregion X\nc = 3\n",
        "a = 1\n\n# region X\n\nb = 2\n\n# endregion X\n\nc = 3\n",
    ),

    case(
        "padding: a marker without a space after the hash",
        PAD,
        "a = 1\n#region X\nb = 2\n#endregion X\nc = 3\n",
        "a = 1\n\n#region X\n\nb = 2\n\n#endregion X\n\nc = 3\n",
    ),

    case(
        "padding: a marker with a space and a name of several words",
        PAD,
        "a = 1\n#  region Fields (mutable) and more\nb = 2\n# endregion\nc = 3\n",
        "a = 1\n\n#  region Fields (mutable) and more\n\nb = 2\n\n# endregion\n\nc = 3\n",
    ),

    case(
        "padding: the blank lines that stand are kept",
        PAD,
        "a = 1\n\n# region X\n\nb = 2\n\n# endregion X\n\nc = 3\n",
    ),

    case(
        "padding: only the missing side is written",
        PAD,
        "a = 1\n\n# region X\nb = 2\n# endregion X\n\nc = 3\n",
        "a = 1\n\n# region X\n\nb = 2\n\n# endregion X\n\nc = 3\n",
    ),

    case(
        "padding: nested regions pair the closing marker with the innermost open region",
        PAD,
        "a = 1\n# region One\nb = 2\n# region Two\nc = 3\n# endregion Two\nd = 4\n# endregion One\ne = 5\n",
        "a = 1\n\n# region One\n\nb = 2\n\n# region Two\n\nc = 3\n\n# endregion Two\n\nd = 4\n\n# endregion One\n\ne = 5\n",
    ),

    case(
        "padding: a comment directly above a marker moves with it",
        PAD,
        "a = 1\n# The fields.\n# region X\nb = 2\n# endregion X\nc = 3\n",
        "a = 1\n\n# The fields.\n# region X\n\nb = 2\n\n# endregion X\n\nc = 3\n",
    ),

    case(
        "padding: a comment below a marker stays below the blank line",
        PAD,
        "a = 1\n# region X\n# The fields.\nb = 2\n# endregion X\nc = 3\n",
        "a = 1\n\n# region X\n\n# The fields.\nb = 2\n\n# endregion X\n\nc = 3\n",
    ),

    case(
        "padding: a marker in a function body",
        PAD,
        "def f():\n    a = 1\n    # region X\n    b = 2\n    # endregion X\n    return b\n",
        "def f():\n    a = 1\n\n    # region X\n\n    b = 2\n\n    # endregion X\n\n    return b\n",
    ),

    case(
        "padding: a marker in a class body",
        PAD,
        "class K:\n    a = 1\n    # region X\n    b = 2\n    # endregion X\n    c = 3\n",
        "class K:\n    a = 1\n\n    # region X\n\n    b = 2\n\n    # endregion X\n\n    c = 3\n",
    ),

    case(
        "padding: a marker below the module docstring",
        PAD,
        '"""Doc."""\n\n# region X\nb = 2\n# endregion X\nc = 3\n',
        '"""Doc."""\n\n# region X\n\nb = 2\n\n# endregion X\n\nc = 3\n',
    ),

    case(
        "padding: the marker that ends a block takes a blank line above it and none below it",
        PAD,
        "def f(x):\n    if x:\n        a = 1\n        # region X\n        b = 2\n        # endregion X\n    return x\n",
        "def f(x):\n    if x:\n        a = 1\n\n        # region X\n\n        b = 2\n\n        # endregion X\n    return x\n",
    ),

    # What the rule leaves alone.
    case(
        "padding: a marker that opens a body gets no blank line above it",
        PAD,
        "def f():\n    # region X\n    a = 1\n    # endregion X\n    return a\n",
        "def f():\n    # region X\n\n    a = 1\n\n    # endregion X\n\n    return a\n",
    ),

    case(
        "padding: two markers beside each other stay tight",
        PAD,
        "a = 1\n# region X\n# endregion X\nb = 2\n",
        "a = 1\n\n# region X\n# endregion X\n\nb = 2\n",
    ),

    case(
        "padding: a marker at the start of the file gets no blank line above it",
        PAD,
        "# region X\na = 1\n# endregion X\nb = 2\n",
        "# region X\n\na = 1\n\n# endregion X\n\nb = 2\n",
    ),

    case("padding: a marker in a string is no marker", PAD, 'a = 1\ntext = """\n# region X\n"""\nb = 2\n'),

    case(
        "padding: a marker after code on its line is no marker", PAD, "a = 1  # region X\nb = 2  # endregion X\nc = 3\n"
    ),

    case(
        "padding: a marker that stands in a call is left alone",
        PAD,
        "call(\n    a,\n    # region X\n    b,\n    # endregion X\n)\n",
    ),

    case("padding: an opening marker with no closing one is left alone", PAD, "a = 1\n# region X\nb = 2\nc = 3\n"),
    case("padding: a closing marker with no opening one is left alone", PAD, "a = 1\n# endregion X\nb = 2\nc = 3\n"),

    case(
        "padding: a word that only starts with region is no marker",
        PAD,
        "a = 1\n# regional note\n# region_names = 1\nb = 2\n",
    ),

    case(
        "padding: a gap a formatter owns is left alone",
        PAD,
        "a = 1\n\n\n# region X\ndef f():\n    pass\n\n\n# endregion X\nb = 2\n",
    ),

    case(
        "padding: under the docstring of a function only the side beside the docstring is left alone",
        PAD,
        'def f():\n    """Doc."""\n    # region X\n    a = 1\n    # endregion X\n    return a\n',
        'def f():\n    """Doc."""\n    # region X\n\n    a = 1\n\n    # endregion X\n\n    return a\n',
    ),

    case(
        "padding: a closing marker that ends a function body gets the blank line above it",
        PAD,
        "def f():\n    # region X\n    a = 1\n    # endregion X\n\n\nb = 2\n",
        "def f():\n    # region X\n\n    a = 1\n\n    # endregion X\n\n\nb = 2\n",
    ),

    case(
        "padding: a marker between the cases of a match is judged as one between the cases of a switch",
        PAD,
        "match x:\n    case 1:\n        a()\n    # region X\n    case 2:\n        b()\n    # endregion X\n    case 3:\n        c()\n",
        "match x:\n    case 1:\n        a()\n\n    # region X\n\n    case 2:\n        b()\n\n    # endregion X\n\n    case 3:\n        c()\n",
    ),

    case(
        "padding: a gap inside a region a formatter is told to leave is left alone",
        PAD,
        "# fmt: off\na = 1\n# region X\nb = 2\n# fmt: on\nc = 3\n",
    ),

    # The setting.
    case(
        "tight: the blank lines go outside the region only",
        PAD,
        "a = 1\n# region X\nb = 2\n# endregion X\nc = 3\n",
        "a = 1\n\n# region X\nb = 2\n# endregion X\n\nc = 3\n",
        TIGHT,
    ),

    case(
        "tight: a blank line inside a region stays",
        PAD,
        "a = 1\n\n# region X\n\nb = 2\n\n# endregion X\n\nc = 3\n",
        None,
        TIGHT,
    ),

    case(
        "tight: nested regions keep each other tight",
        PAD,
        "a = 1\n# region One\nb = 2\n# region Two\nc = 3\n# endregion Two\nd = 4\n# endregion One\ne = 5\n",
        "a = 1\n\n# region One\nb = 2\n\n# region Two\nc = 3\n# endregion Two\n\nd = 4\n# endregion One\n\ne = 5\n",
        TIGHT,
    ),
]


@pytest.mark.parametrize("item", PADDING_CASES, ids=lambda item: item.id)
def test_the_region_rule_writes_the_blank_lines_beside_a_marker(item: Case) -> None:
    check_case(item)


def test_the_region_rule_reports_each_blank_line_at_its_marker() -> None:
    findings = findings_with("a = 1\n# region X\nb = 2\n# endregion X\nc = 3\n", PAD)

    assert [(finding.line, finding.column, finding.message) for finding in findings] == [
        (2, 1, "Add a blank line above this region marker."),
        (2, 1, "Add a blank line below this region marker."),
        (4, 1, "Add a blank line above this region marker."),
        (4, 1, "Add a blank line below this region marker."),
    ]


def test_the_region_rule_keeps_the_line_ending_of_the_file() -> None:
    text = "a = 1\r\n# region X\r\nb = 2\r\n# endregion X\r\nc = 3\r\n"
    assert fix_with(text, PAD) == "a = 1\r\n\r\n# region X\r\n\r\nb = 2\r\n\r\n# endregion X\r\n\r\nc = 3\r\n"


def test_the_region_rule_reads_a_marker_with_a_name_of_a_nested_comment() -> None:
    text = "a = 1\n# region X # note\nb = 2\n# endregion X\nc = 3\n"
    assert fix_with(text, PAD) == "a = 1\n\n# region X # note\n\nb = 2\n\n# endregion X\n\nc = 3\n"


NAMING_CASES = [
    case(
        "naming: the closing marker copies the name",
        NAME,
        "# region X\na = 1\n# endregion\n",
        "# region X\na = 1\n# endregion X\n",
    ),

    case(
        "naming: the whole name with its spaces and brackets",
        NAME,
        "# region Fields (mutable) and more\na = 1\n# endregion\n",
        "# region Fields (mutable) and more\na = 1\n# endregion Fields (mutable) and more\n",
    ),

    case(
        "naming: a different name is replaced",
        NAME,
        "# region X\na = 1\n# endregion Y\n",
        "# region X\na = 1\n# endregion X\n",
    ),

    case("naming: the name that stands is kept", NAME, "# region X\na = 1\n# endregion X\n"),
    case("naming: an unnamed region has no name to copy", NAME, "# region\na = 1\n# endregion\n"),

    case(
        "naming: a plain note on the opening marker is copied with the name",
        NAME,
        "# region X # note\na = 1\n# endregion\n",
        "# region X # note\na = 1\n# endregion X # note\n",
    ),

    case(
        "naming: a hash inside the name is copied",
        NAME,
        "# region Issue #42\na = 1\n# endregion\n",
        "# region Issue #42\na = 1\n# endregion Issue #42\n",
    ),

    case(
        "naming: a quoted hash is copied",
        NAME,
        '# region "a # b"\na = 1\n# endregion\n',
        '# region "a # b"\na = 1\n# endregion "a # b"\n',
    ),

    *[
        case(
            f"naming: the tool directive {directive} on the opening marker is not copied",
            NAME,
            f"# region X  {directive}\na = 1\n# endregion\n",
            f"# region X  {directive}\na = 1\n# endregion X\n",
        )
        for directive in (
            "# noqa",
            "# noqa: ZA3401",
            "# type: ignore",
            "# pyright: ignore",
            "# mypy: ignore",
            "# pylint: disable=x",
            "# ruff: disable[E501]",
            "# pragma: no cover",
            "# nosec",
            "# fmt: skip",
        )
    ],

    *[
        case(
            f"naming: the tool directive {directive} glued to the name is not copied",
            NAME,
            f"# region X{directive}\na = 1\n# endregion\n",
            f"# region X{directive}\na = 1\n# endregion X\n",
        )
        for directive in ("#noqa", "#type: ignore", "#pyright: ignore")
    ],

    case(
        "naming: a note before a directive is copied and the directive is not",
        NAME,
        "# region X # note  # noqa\na = 1\n# endregion\n",
        "# region X # note  # noqa\na = 1\n# endregion X # note\n",
    ),

    case("naming: a closing marker with a note is left alone", NAME, "# region X\na = 1\n# endregion # note\n"),

    case(
        "naming: markers without a space after the hash",
        NAME,
        "#region X\na = 1\n#endregion\n",
        "#region X\na = 1\n#endregion X\n",
    ),

    case(
        "naming: nested regions pair with the innermost open one",
        NAME,
        "# region One\n# region Two\na = 1\n# endregion\n# endregion\n",
        "# region One\n# region Two\na = 1\n# endregion Two\n# endregion One\n",
    ),

    case(
        "naming: the indent of the marker stays",
        NAME,
        "def f():\n    # region X\n    a = 1\n    # endregion\n    return a\n",
        "def f():\n    # region X\n    a = 1\n    # endregion X\n    return a\n",
    ),

    case("naming: an unmatched closing marker is left alone", NAME, "a = 1\n# endregion\n"),
    case("naming: an unmatched opening marker is left alone", NAME, "# region X\na = 1\n"),
    case("naming: a marker in a string is left alone", NAME, 'text = """\n# region X\n# endregion\n"""\n'),

    case(
        "naming: a closing marker with trailing spaces",
        NAME,
        "# region X\na = 1\n# endregion   \n",
        "# region X\na = 1\n# endregion X\n",
    ),
]


@pytest.mark.parametrize("item", NAMING_CASES, ids=lambda item: item.id)
def test_the_naming_rule_copies_the_name_of_a_region_to_its_closing_marker(item: Case) -> None:
    check_case(item)


def test_the_naming_rule_keeps_the_line_ending_of_the_file() -> None:
    assert fix_with("# region X\r\na = 1\r\n# endregion\r\n", NAME) == "# region X\r\na = 1\r\n# endregion X\r\n"


def test_the_naming_rule_writes_a_closing_marker_at_the_end_of_a_file_without_a_line_ending() -> None:
    assert fix_with("# region X\na = 1\n# endregion", NAME) == "# region X\na = 1\n# endregion X"


REMOVAL_CASES = [
    case(
        "removal: an empty region goes with its markers",
        EMPTY,
        "a = 1\n# region X\n# endregion X\nb = 2\n",
        "a = 1\nb = 2\n",
    ),

    case(
        "removal: the blank lines around the region go, and one stays between two kept lines",
        EMPTY,
        "a = 1\n\n# region X\n# endregion X\n\nb = 2\n",
        "a = 1\n\nb = 2\n",
    ),

    case(
        "removal: a blank line inside the region goes with it",
        EMPTY,
        "a = 1\n# region X\n\n# endregion X\nb = 2\n",
        "a = 1\nb = 2\n",
    ),

    case(
        "removal: a blank line on one side stays as one",
        EMPTY,
        "a = 1\n\n\n# region X\n# endregion X\nb = 2\n",
        "a = 1\n\nb = 2\n",
    ),

    case(
        "removal: a region at the start of a file",
        EMPTY,
        "# region X\n# endregion X\n\na = 1\n",
        "a = 1\n",
    ),

    case(
        "removal: a region at the end of a file",
        EMPTY,
        "a = 1\n\n# region X\n# endregion X\n",
        "a = 1\n",
    ),

    case(
        "removal: nested empty regions form one run",
        EMPTY,
        "a = 1\n# region One\n# region Two\n# endregion Two\n# endregion One\nb = 2\n",
        "a = 1\nb = 2\n",
    ),

    case(
        "removal: empty regions that only blank lines separate form one run",
        EMPTY,
        "a = 1\n\n# region One\n# endregion One\n\n# region Two\n# endregion Two\n\nb = 2\n",
        "a = 1\n\nb = 2\n",
    ),

    case(
        "removal: a name with spaces and no name at all",
        EMPTY,
        "a = 1\n# region The names of X\n# endregion\nb = 2\n",
        "a = 1\nb = 2\n",
    ),

    case(
        "removal: an empty region in a body keeps the indent of the lines around it",
        EMPTY,
        "def f():\n    a = 1\n\n    # region X\n    # endregion X\n\n    return a\n",
        "def f():\n    a = 1\n\n    return a\n",
    ),

    case("removal: a region that holds code stays", EMPTY, "# region X\na = 1\n# endregion X\n"),
    case("removal: a region that holds a comment stays", EMPTY, "# region X\n# Nothing yet.\n# endregion X\n"),

    case(
        "removal: a region whose nested region holds code stays",
        EMPTY,
        "# region One\n# region Two\na = 1\n# endregion Two\n# endregion One\n",
    ),

    case(
        "removal: an empty region inside a region that holds code goes alone",
        EMPTY,
        "# region One\na = 1\n# region Two\n# endregion Two\nb = 2\n# endregion One\n",
        "# region One\na = 1\nb = 2\n# endregion One\n",
    ),

    case(
        "removal: an unmatched marker stays",
        EMPTY,
        "a = 1\n# region X\n# endregion Y\n# endregion Z\nb = 2\n",
        "a = 1\n# endregion Z\nb = 2\n",
    ),

    case("removal: a lone marker stays", EMPTY, "a = 1\n# region X\nb = 2\n"),
    case("removal: markers in a string stay", EMPTY, 'text = """\n# region X\n# endregion X\n"""\n'),
]


@pytest.mark.parametrize("item", REMOVAL_CASES, ids=lambda item: item.id)
def test_the_removal_rule_takes_away_a_region_that_holds_nothing(item: Case) -> None:
    check_case(item)


def test_the_removal_rule_keeps_the_line_ending_of_the_file() -> None:
    assert fix_with("a = 1\r\n\r\n# region X\r\n# endregion X\r\n\r\nb = 2\r\n", EMPTY) == "a = 1\r\n\r\nb = 2\r\n"


def test_the_removal_rule_reports_a_run_once_at_its_first_marker() -> None:
    findings = findings_with("a = 1\n# region One\n# region Two\n# endregion Two\n# endregion One\nb = 2\n", EMPTY)
    assert [(finding.line, finding.message) for finding in findings] == [(2, "Remove this empty region.")]


def test_a_noqa_comment_silences_a_region_rule_for_its_marker() -> None:
    text = "a = 1\n# region X\n# endregion X  # noqa: ZA3407\nb = 2\n"

    assert fix_with(text, EMPTY) == text

    assert (
        fix_with("# ruff: noqa: ZA3407\na = 1\n# region X\n# endregion X\nb = 2\n", EMPTY)
        == "# ruff: noqa: ZA3407\na = 1\n# region X\n# endregion X\nb = 2\n"
    )

    assert (
        fix_with("# ruff: noqa: ZA3405\n# region X\na = 1\n# endregion\n", NAME)
        == "# ruff: noqa: ZA3405\n# region X\na = 1\n# endregion\n"
    )


def test_the_padding_setting_reads_padded_and_tight_and_refuses_anything_else() -> None:
    assert config_from_table({}).options.region_padding == "padded"
    assert config_from_table({"region-padding": "tight"}).options.region_padding == "tight"
    assert config_from_table({"region-padding": "padded"}).options.region_padding == "padded"

    with pytest.raises(ConfigError, match="region-padding"):
        config_from_table({"region-padding": "wide"})


# The commented sibling rule reads a marker as a heading until the region rule takes the gap.
SIBLING_TEXT = "a = 1\n# region X\nb = 2\n# endregion X\nc = 3\n"


def test_the_sibling_rule_judges_the_gaps_of_a_marker_as_before_while_the_region_rule_is_off() -> None:
    assert fix_with(SIBLING_TEXT, "ZA3016") == "a = 1\n\n# region X\nb = 2\n\n# endregion X\nc = 3\n"
    assert fix_with(SIBLING_TEXT, "ZA3016", NAME) == "a = 1\n\n# region X\nb = 2\n\n# endregion X\nc = 3\n"


def test_only_the_region_rule_reports_the_gaps_of_a_marker_while_it_is_on() -> None:
    codes = {finding.code for finding in findings_with(SIBLING_TEXT, PAD, "ZA3016")}

    assert codes == {PAD}
    assert fix_with(SIBLING_TEXT, PAD, "ZA3016") == "a = 1\n\n# region X\n\nb = 2\n\n# endregion X\n\nc = 3\n"


def test_the_sibling_rule_leaves_the_inside_of_a_tight_region_as_written() -> None:
    text = "a = 1\n# region X\nb = 2\n# endregion X\nc = 3\n"
    assert fix_with(text, PAD, "ZA3016", options=TIGHT) == "a = 1\n\n# region X\nb = 2\n# endregion X\n\nc = 3\n"


def test_the_sibling_rule_still_reads_an_unmatched_marker_as_a_heading() -> None:
    text = "a = 1\n# endregion Stray\nb = 2\n"

    assert {finding.code for finding in findings_with(text, PAD, "ZA3016")} == {"ZA3016"}
    assert fix_with(text, PAD, "ZA3016") == "a = 1\n\n# endregion Stray\nb = 2\n"


def test_the_sibling_rule_asks_for_a_note_beside_a_marker_in_the_gap_the_region_rule_owns() -> None:
    text = "a = 1\n# A note.\n# region X\nb = 2\n# endregion X\nc = 3\n"
    assert fix_with(text, PAD, "ZA3016") == "a = 1\n\n# A note.\n# region X\n\nb = 2\n\n# endregion X\n\nc = 3\n"


# Texts with a marker beside each rule that writes or removes a blank line near one.
INTERPLAY_TEXTS = [
    "a = 1\n# region X\nb = 2\n# endregion X\nc = 3\n",
    "def f(a):\n    x = 1\n    # region X\n    y = 2\n    z = 3\n    # endregion\n    run(\n        a,\n    )\n    # The note.\n    # region Empty\n    # endregion Empty\n    go(a)\n    # region Result\n    total = x + y\n    # endregion\n    return total\n",
    "def f():\n\n    # region X\n\n    a = 1\n    # endregion X\n    return a\n",
    "import os\n# region X\nimport sys\n# endregion X\nvalue = os.sep\n",
    "class K:\n    a = 1\n    # region Methods\n    def m(self):\n        return 1\n    # endregion Methods\n    b = 2\n",
    "p = 1\n\n# region Loose\n\nq = 2\n\nr = 3\n\ns = 4\n\nt = 5\n\n# endregion Loose\n\nu = 6\n",
    "if a:\n    x = 1\n    # region Inner\n    y = 2\n    # endregion Inner\nelse:\n    z = 3\n",
    "# Copyright\n\n# region Imports\nimport os\n# endregion Imports\n\nx = 1\n",
    "#!/usr/bin/env python\n# region Imports\nimport os\n# endregion Imports\n\nx = 1\n",
    "# region Imports\nimport os\nimport sys\n# endregion Imports\n\nx = 1\n",
    'def f():\n    """Doc."""\n\n    # region Empty\n    # endregion\n    x = 1\n',
    "# Copyright\n# region Imports\n# Header 2\nimport os\n# endregion Imports\n\nx = 1\n",
]

# The rules that write or remove a blank line near a marker, besides the three region rules.
NEIGHBORS = ["ZA3016", "ZA3001", "ZA3203", "ZA3013", "ZA3052", "ZA3054", "ZA3019", "ZA3022", "ZA3905"]

PADDINGS: tuple[RegionPadding, ...] = ("padded", "tight")


def _subsets() -> list[tuple[str, ...]]:
    """Lists the rule sets a marker meets.

    The padding rule and the empty-region rule each meet every neighbor in turn.
    The region rules together meet every neighbor in turn, no neighbor, and all the neighbors at once.
    """
    regions = (PAD, NAME, EMPTY)

    return [
        *((rule, neighbor) for rule in (PAD, EMPTY) for neighbor in NEIGHBORS),
        *((*regions, neighbor) for neighbor in NEIGHBORS),
        regions,
        (*regions, *NEIGHBORS),
    ]


@pytest.mark.parametrize("text", INTERPLAY_TEXTS, ids=range(len(INTERPLAY_TEXTS)))
def test_any_order_of_the_fixes_settles_on_the_text_of_a_batch_fix(text: str) -> None:
    for subset in _subsets():
        for padding in PADDINGS:
            config = Config.create("none", enable=subset, options=Options(region_padding=padding))
            batch = fix(text, config).text

            assert fix(batch, config).passes == 0, f"{subset} {padding}: a second fix changes the text"
            assert lint(batch, config) == [], f"{subset} {padding}: the fixed text is reported"

            for mode in ("first", "last", "code", "all"):
                assert fix_in_steps(text, config, mode, rounds=60) == batch, f"{subset} {padding}: {mode}"

            for each in apply_each_finding(text, config):
                assert fix(each, config).text == batch, f"{subset} {padding}: one finding of the text, then a fix"


def test_the_levels_settle_a_marker_in_one_pass_and_keep_the_tree() -> None:
    text = INTERPLAY_TEXTS[1]

    levels: tuple[Level, ...] = ("minimal", "recommended", "stanza")

    for level in levels:
        config = Config.create(level)
        result = fix(text, config)

        assert result.passes <= 2
        assert lint(result.text, config) == []
        assert fix(result.text, config).text == result.text


def test_the_text_of_the_stanza_level_has_each_marker_apart_with_the_note_kept_and_the_empty_region_gone() -> None:
    text = INTERPLAY_TEXTS[1]
    fixed = fix(text, Config.create("stanza")).text

    assert "# The note.\n    go(a)" in fixed
    assert "Empty" not in fixed
    assert "# endregion Setup" not in fixed
    assert "    # endregion X\n\n    run(" in fixed

    assert fix(text, Config.create("minimal")).text.count("Empty") == 2
    assert "Empty" in fix(text, Config.create("stanza", disable=[EMPTY])).text


def test_the_rules_off_give_the_text_the_other_rules_write() -> None:
    text = INTERPLAY_TEXTS[1]
    config = Config.create("stanza", disable=[PAD, NAME, EMPTY])
    fixed = fix(text, config).text

    assert "# region Empty" in fixed
    assert "# endregion\n" in fixed
    assert fix(fixed, config).passes == 0


def test_a_finding_of_another_rule_waits_while_the_removal_rule_takes_the_lines_it_would_write_into() -> None:
    text = "def f():\n\n    # region X\n    # endregion X\n    a = 1\n"
    config = Config.create("none", enable=["ZA3203", EMPTY])

    assert {finding.code for finding in lint(text, config)} == {EMPTY}
    assert fix(text, config).text == "def f():\n    a = 1\n"


@pytest.mark.parametrize("tool", ["black", "ruff"])
@pytest.mark.parametrize("padding", PADDINGS)
def test_a_formatter_keeps_the_blank_lines_the_region_rule_writes(tool: str, padding: RegionPadding) -> None:
    text = INTERPLAY_TEXTS[1] + "\n\n" + INTERPLAY_TEXTS[0] + "\n\n" + INTERPLAY_TEXTS[4]
    config = Config.create("none", enable=[PAD, NAME, EMPTY], options=Options(region_padding=padding))
    formatted = run_formatter(tool, text)

    assert formatted is not None

    fixed = fix(formatted, config).text

    assert run_formatter(tool, fixed) == fixed
    assert apply_edits(SourceFile(fixed), lint(fixed, config)) == fixed


ONE_PASS_SHAPES = [
    ("for c in d:\n    a()\n    # region X\n    b()\n    # endregion\nx = 1\n", ["ZA3401", "ZA3001"]),
    ("for c in d:\n    a()\n    # region X\n    b()\n    # endregion\nx = 1\n", ["ZA3401", "ZA3405", "ZA3001"]),

    (
        "if TYPE_CHECKING:\n    # region X\n    import typing\n    # endregion X\nif y:\n    pass\n",
        ["ZA3401", "ZA3001"],
    ),

    (
        "def f():\n    if a:\n        # region X\n        b()\n        # endregion X\n    if c:\n        d()\n",
        ["ZA3401", "ZA3001"],
    ),

    ("a()\n# region A\n# region E\n# endregion E\nb()\n# endregion A\nc()\n", [PAD, EMPTY]),
    ("a()\n# region E\n# endregion E\n# region B\nb()\n# endregion B\n", [PAD, EMPTY]),
    ("def f():\n    a()\n\n    # region E\n    # endregion E\n\n    b()\n", [PAD, EMPTY]),
    ("def f():\n    # region E\n    # endregion E\n\n    a()\n", [PAD, EMPTY, "ZA3203"]),
    ("def f():\n    a()\n\n    # region E\n    # endregion E\n", [PAD, EMPTY, "ZA3203"]),
    ('def f():\n    """Doc."""\n    # region X\n    a = 1\n    # endregion X\n    return a\n', [PAD]),

    (
        "match x:\n    case 1:\n        a()\n    # region X\n    case 2:\n        b()\n    # endregion X\n    case 3:\n        c()\n",
        [PAD],
    ),
]


@pytest.mark.parametrize("padding", PADDINGS)
@pytest.mark.parametrize(("text", "rules"), ONE_PASS_SHAPES)
def test_the_rules_around_a_marker_settle_in_one_pass(text: str, rules: list[str], padding: RegionPadding) -> None:
    config = config_for(rules, Options(region_padding=padding))
    result = fix(text, config)

    assert result.passes <= 1
    assert lint(result.text, config) == []

    for mode in ("first", "last"):
        assert fix_in_steps(text, config, mode, rounds=60) == result.text, mode


def test_a_removal_leaves_no_blank_line_right_below_a_block_header() -> None:
    text = "def f():\n    a()\n\n    # region E\n    # endregion E\n"

    assert fix_with(text, EMPTY) == "def f():\n    a()\n"
    assert fix_with("if x:\n\n    # region E\n    # endregion E\n    a()\n", EMPTY, "ZA3203") == "if x:\n    a()\n"
    assert fix("def f():\n    # region E\n    # endregion E\n\n    a()\n", config_for([EMPTY, "ZA3203"])).passes <= 1


@pytest.mark.parametrize(
    ("text", "fixed"),

    [
        ("# region C# helpers\na = 1\n# endregion C#\n", "# region C# helpers\na = 1\n# endregion C# helpers\n"),
        ("# region X\na = 1\n# endregion X # done\n", None),
        ("# region X\na = 1\n# endregion Y\n", "# region X\na = 1\n# endregion X\n"),
    ],
)
def test_the_closing_marker_takes_the_text_after_its_keyword_as_the_name(text: str, fixed: str | None) -> None:
    assert fix_with(text, NAME) == (text if fixed is None else fixed)


ORDER_SHAPES: list[tuple[str, Literal["stanza"] | None]] = [
    ("x = 1\n# note\n# region E\n# endregion E\n# region A\ny = 2\n# endregion A\nz = 3\n", None),
    ("a = 1\n# region A\nb = 2\n# endregion A\n# note\nc = 3\n", "stanza"),
    ("a = 1\n# region A\nb = 2\n# note\n# endregion A\nc = 3\n", "stanza"),
    ("import os\n# region X\nimport sys\n# endregion X\nx = 1\n", "stanza"),
    ("a = 1\n\n# region X\n\n# endregion X\n\nb = 2\n", "stanza"),
    ("a = 1\r\n\r\n# region X\r\n\r\n# endregion X\r\n\r\nb = 2\r\n", "stanza"),
    ("a = 1\n\n# region X  # noqa: ZA3407\n# endregion X  # noqa: ZA3407\n\nb = 2\n", "stanza"),
    ("a = 1\n\n# region X  # noqa: ZA3407\n# endregion X\n\nb = 2\n", "stanza"),
    ("def f():\n    a = 1\n\n    # region X  # noqa: ZA3407\n\n    # endregion X\n\n    b = 2\n", "stanza"),
    ("x = 1\n# region E  # noqa: ZA3407\n# endregion E\n# region A\ny = 2\n# endregion A\nz = 3\n", None),
    ("if a:\n    b = 1\n\n# region X\n# endregion X\n\nelse:\n    c = 2\n", "stanza"),
    ("if a:\n    b = 1\n\n    # region X\n    # endregion X\n\nelse:\n    c = 2\n", "stanza"),
    ("a = 1\n# region X  # noqa\n# endregion X\nb = 2\n", "stanza"),
    ("a = 1\n# region X  # noqa\nc = 3\n# endregion X\nb = 2\n", "stanza"),
    ("a = 1\n# region Issue #42\nb = 2\n# endregion\nc = 3\n", "stanza"),
    ('a = 1\n# region "a # b"\nb = 2\n# endregion\nc = 3\n', "stanza"),
    ("a = 1\n# region X # note\nb = 2\n# endregion\nc = 3\n", "stanza"),
    ("a = 1\n# region X # note  # noqa\nb = 2\n# endregion\nc = 3\n", "stanza"),
    ("a = 1\n# region X#noqa\nb = 2\n# endregion\nc = 3\n", "stanza"),
    ("a = 1\n# region X#type: ignore\nb = 2\n# endregion\nc = 3\n", "stanza"),
    ("a = 1\n# region X#noqa\n# endregion\nc = 3\n", "stanza"),
    ("if a:\n    b = 1\n\n# region X\n# endregion X\n# note\n\nelse:\n    c = 2\n", "stanza"),
    ("if a:\n    b = 1\n\n# region X\n# endregion X\n# note\n\nelif b:\n    c = 2\n", "stanza"),
    ("if x:\n    a = 1\n    # region A\n    b = 1\n    # endregion A\nelse:\n    c = 2\n", "stanza"),
    ("if x:\n    a = 1\n    # region A\n    b = 1\n    # endregion A\nelif y:\n    c = 2\n", "stanza"),
    ("try:\n    a = 1\n    # region A\n    b = 1\n    # endregion A\nexcept E:\n    c = 2\n", "stanza"),
    ("try:\n    a = 1\n    # region A\n    b = 1\n    # endregion A\nfinally:\n    c = 2\n", "stanza"),
    ("for i in x:\n    a = 1\n    # region A\n    b = 1\n    # endregion A\nelse:\n    c = 2\n", "stanza"),
    ("if a:\n    b = 1\n\n# region X  # noqa: ZA3407\n# endregion X\n\nelse:\n    c = 2\n", "stanza"),
    ("if a:\n    b = 1\n\n# region X\n# endregion X\n# region Y\n# hi\n# endregion Y\n\nelse:\n    c = 2\n", "stanza"),
    ("if x:\n    a = 1\n    # region A\n    b = 1\n    # endregion A\n\nelse:\n    c = 2\n", "stanza"),
    ("if x:\n    a = 1\n    # region A\n    # endregion A\nelse:\n    c = 2\n", "stanza"),

    (
        "def f(x):\n    if x:\n        a = 1\n        # region A\n        b = 1\n        # endregion A\n    else:\n        c = 2\n",
        "stanza",
    ),

    ("if x:\n    a = 1\n    # region A\n    b = 1\n    # endregion A\nelse:\n    c = 2\n", None),
    ("if x:\n    a = 1\n    # region A\n    b = 1\n    # endregion A\nelif y:\n    c = 2\n", None),
    ("try:\n    a = 1\n    # region A\n    b = 1\n    # endregion A\nexcept E:\n    c = 2\n", None),
]


@pytest.mark.parametrize("padding", PADDINGS)
@pytest.mark.parametrize(("text", "level"), ORDER_SHAPES)
def test_every_order_of_the_fixes_writes_one_text_in_one_pass(
    text: str, level: Literal["stanza"] | None, padding: RegionPadding
) -> None:
    options = Options(region_padding=padding)
    config = Config.create(level, options=options) if level else config_for([PAD, NAME, EMPTY], options)
    result = fix(text, config)

    assert result.passes <= 1
    assert fix(result.text, config).passes == 0

    for mode in ("first", "last", "code", "all"):
        assert fix_in_steps(text, config, mode, rounds=60) == result.text, mode


def test_a_silenced_empty_region_stays_and_the_blank_line_goes_above_it() -> None:
    silenced = "a = 1\n\n# region X  # noqa: ZA3407\n# endregion X  # noqa: ZA3407\n\nb = 2\n"

    assert fix(silenced, Config.create("stanza")).text == silenced

    text = "x = 1\n# region E  # noqa: ZA3407\n# endregion E\n# region A\ny = 2\n# endregion A\nz = 3\n"
    fixed = fix(text, config_for([PAD, EMPTY])).text

    assert fixed.startswith("x = 1\n\n# region E  # noqa: ZA3407\n# endregion E\n# region A\n")


@pytest.mark.parametrize("keyword", ["else:", "elif y:", "except E:", "finally:"])
def test_a_marker_at_the_end_of_a_clause_body_is_padded_and_the_gap_below_is_left_to_the_clause_rules(
    keyword: str,
) -> None:
    head = "try:" if keyword in ("except E:", "finally:") else "if x:"
    text = f"{head}\n    a = 1\n    # region A\n    b = 1\n    # endregion A\n{keyword}\n    c = 2\n"
    padded = f"{head}\n    a = 1\n\n    # region A\n\n    b = 1\n\n    # endregion A\n{keyword}\n    c = 2\n"
    tight = f"{head}\n    a = 1\n\n    # region A\n    b = 1\n    # endregion A\n{keyword}\n    c = 2\n"

    assert fix_with(text, PAD) == padded
    assert fix_with(text, PAD, options=Options(region_padding="tight")) == tight


KEPT_COMMENT_SHAPES = [
    "a = 1\n# region A\n# endregion A\n# note\nb = 2\n",
    "a = 1\n# region A\n# endregion A\n# note\n# region B  # noqa: ZA3407\n# endregion B\nb = 2\n",
    "a = 1\n\n# region A\n# endregion A\n# note\nb = 2\n",
    "a = 1\n# region A\n# endregion A\n\n# note\nb = 2\n",
    "a = 1\n# region A\n# endregion A\n# region B\n# endregion B\n# note\nb = 2\n",
    "a = 1\n# region A\n# endregion A\n\n# region B\n# endregion B\n# note\nb = 2\n",
    "a = 1  # t\n# region A\n# endregion A\n# note\nb = 2\n",
    "a = 1\n# region A\n# endregion A\n# n1\n\n# n2\nb = 2\n",
]


@pytest.mark.parametrize("text", KEPT_COMMENT_SHAPES)
@pytest.mark.parametrize("rules", [["ZA3016", EMPTY], ["ZA3016", PAD, NAME, EMPTY], None])
def test_an_empty_region_above_a_kept_comment_settles_in_one_pass_in_every_order(
    text: str, rules: list[str] | None
) -> None:
    config = config_for(rules) if rules else Config.create("stanza")
    result = fix(text, config)

    assert result.passes == 1
    assert fix(result.text, config).passes == 0

    for mode in ("first", "last", "code", "all"):
        assert fix_in_steps(text, config, mode, rounds=60) == result.text, mode


def test_a_region_below_the_header_comments_takes_one_blank_line_below_its_opener() -> None:
    text = "# Copyright\n\n# region Imports\nimport os\n# endregion Imports\n\nx = 1\n"
    fixed = "# Copyright\n\n# region Imports\n\nimport os\n\n# endregion Imports\n\nx = 1\n"

    assert fix_with(text, PAD) == fixed
    assert fix(text, Config.create("stanza")).text == fixed


def test_the_file_header_leaves_a_region_marker_that_opens_the_file_to_the_region_rule() -> None:
    text = "# region Imports\nimport os\nimport sys\n# endregion Imports\n\nx = 1\n"

    assert findings_with(text, "ZA3022") == []
    assert fix(text, Config.create("stanza", options=TIGHT)).text == text


def test_a_header_comment_directly_above_a_region_opener_keeps_its_gap_whatever_the_opener_has_below() -> None:
    text = "# Copyright\n# region Imports\n# Header 2\nimport os\n# endregion Imports\n\nx = 1\n"
    padded = "# Copyright\n# region Imports\n\n# Header 2\nimport os\n\n# endregion Imports\n\nx = 1\n"

    assert findings_with(text, "ZA3022") == []
    assert findings_with(padded, "ZA3022") == []
    assert fix(text, Config.create("stanza")).text == padded


def test_the_region_rule_pads_a_region_below_the_shebang() -> None:
    text = "#!/usr/bin/env python\n# region Imports\nimport os\n# endregion Imports\n\nx = 1\n"
    fixed = "#!/usr/bin/env python\n# region Imports\n\nimport os\n\n# endregion Imports\n\nx = 1\n"

    assert fix_with(text, PAD) == fixed


def test_an_empty_region_below_a_function_docstring_goes_in_one_pass_with_the_blank_lines() -> None:
    text = 'def f():\n    """Doc."""\n\n    # region Empty\n    # endregion\n    x = 1\n'
    result = fix(text, Config.create("none", enable=["ZA3905", EMPTY]))

    assert result.text == 'def f():\n    """Doc."""\n    x = 1\n'
    assert result.passes == 1
