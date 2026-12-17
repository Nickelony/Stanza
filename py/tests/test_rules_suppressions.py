"""One case for each behavior of the two suppression block rules, and for how they settle with the rules around them."""

from __future__ import annotations

import tokenize

import pytest

from nickelony_stanza import Config, Options, fix, lint
from nickelony_stanza.analysis import source as source_module
from nickelony_stanza.analysis.regions import Marker, _shares_block
from nickelony_stanza.analysis.source import SourceFile, is_file_directive, read_suppression
from nickelony_stanza.config import ConfigError, config_from_table
from nickelony_stanza.engine import apply_edits
from nickelony_stanza.options import SuppressionBlockPadding
from nickelony_stanza.rules.base import Level
from tests.helpers import (
    Case,
    apply_each_finding,
    case,
    check_case,
    config_for,
    findings_with,
    fix_in_steps,
    run_formatter,
)

SEPARATE = "ZA3403"
TIGHTEN = "ZA3404"
PADDED = Options(suppression_block_padding="padded")

PADDINGS: tuple[SuppressionBlockPadding, ...] = ("padded", "tight")

SEPARATE_CASES = [
    # What the rule writes.
    case(
        "separate: a pylint block between statements gets a blank line above it and below it",
        SEPARATE,
        "a = 1\n# pylint: disable=x\nb = 2\n# pylint: enable=x\nc = 3\n",
        "a = 1\n\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n\nc = 3\n",
    ),

    case(
        "separate: a fmt block between statements",
        SEPARATE,
        "a = 1\n# fmt: off\nb = [1,\n  2]\n# fmt: on\nc = 3\n",
        "a = 1\n\n# fmt: off\nb = [1,\n  2]\n# fmt: on\n\nc = 3\n",
    ),

    case(
        "separate: padded writes a blank line inside the block too",
        SEPARATE,
        "a = 1\n# pylint: disable=x\nb = 2\n# pylint: enable=x\nc = 3\n",
        "a = 1\n\n# pylint: disable=x\n\nb = 2\n\n# pylint: enable=x\n\nc = 3\n",
        PADDED,
    ),

    case(
        "separate: the codes pair whatever their order",
        SEPARATE,
        "a = 1\n# pylint: disable=x, y\nb = 2\n# pylint: enable=y,x\nc = 3\n",
        "a = 1\n\n# pylint: disable=x, y\nb = 2\n# pylint: enable=y,x\n\nc = 3\n",
    ),

    case(
        "separate: a note after the codes",
        SEPARATE,
        "a = 1\n# pylint: disable=x  # legacy\nb = 2\n# pylint: enable=x\nc = 3\n",
        "a = 1\n\n# pylint: disable=x  # legacy\nb = 2\n# pylint: enable=x\n\nc = 3\n",
    ),

    case(
        "separate: an enable closes the latest open disable of the same codes",
        SEPARATE,
        "a = 1\n# pylint: disable=x\nb = 2\n# pylint: disable=y\nc = 3\n# pylint: enable=x\nd = 4\n",
        "a = 1\n\n# pylint: disable=x\nb = 2\n# pylint: disable=y\nc = 3\n# pylint: enable=x\n\nd = 4\n",
    ),

    case(
        "separate: a block in a function body",
        SEPARATE,
        "def f():\n    a = 1\n    # pylint: disable=x\n    b = 2\n    # pylint: enable=x\n    return b\n",
        "def f():\n    a = 1\n\n    # pylint: disable=x\n    b = 2\n    # pylint: enable=x\n\n    return b\n",
    ),

    case(
        "separate: a comment directly above the opening comment moves with it",
        SEPARATE,
        "a = 1\n# Old API.\n# pylint: disable=x\nb = 2\n# pylint: enable=x\nc = 3\n",
        "a = 1\n\n# Old API.\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n\nc = 3\n",
    ),

    case(
        "separate: a block after a statement with a comment of its own",
        SEPARATE,
        "a = 1  # note\n# pylint: disable=x\nb = 2\n# pylint: enable=x\nc = 3\n",
        "a = 1  # note\n\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n\nc = 3\n",
    ),

    case(
        "separate: a block that ends a body takes no blank line below it",
        SEPARATE,
        "def f():\n    a = 1\n    # pylint: disable=x\n    b = 2\n    # pylint: enable=x\nc = 3\n",
        "def f():\n    a = 1\n\n    # pylint: disable=x\n    b = 2\n    # pylint: enable=x\nc = 3\n",
    ),

    # What the rule leaves alone.
    case(
        "separate: a block that opens a body takes no blank line above it",
        SEPARATE,
        "def f():\n    # pylint: disable=x\n    b = 2\n    # pylint: enable=x\n    return b\n",
        "def f():\n    # pylint: disable=x\n    b = 2\n    # pylint: enable=x\n\n    return b\n",
    ),

    case(
        "separate: a disable that nothing enables is no block",
        SEPARATE,
        "a = 1\n# pylint: disable=x\nb = 2\n",
    ),

    case(
        "separate: an enable of other codes closes nothing",
        SEPARATE,
        "a = 1\n# pylint: disable=x\nb = 2\n# pylint: enable=y\nc = 3\n",
    ),

    case(
        "separate: a pair in two bodies is no block",
        SEPARATE,
        "def f():\n    a = 1\n    # pylint: disable=x\n    b = 2\n\n\ndef g():\n    c = 3\n    # pylint: enable=x\n    d = 4\n",
    ),

    case(
        "separate: a directive for the next line opens no block",
        SEPARATE,
        "a = 1\n# pylint: disable-next=x\nb = 2\n# pylint: enable=x\nc = 3\n",
    ),

    case(
        "separate: a pylint block inside a fmt block is text the formatter keeps",
        SEPARATE,
        "x = 0\n\n# fmt: off\na = 1\n# pylint: disable=x\nb = 2\n# pylint: enable=x\nc = 3\n# fmt: on\n\nd = 4\n",
    ),

    case(
        "separate: the start and the end of the file take no blank line",
        SEPARATE,
        "# pylint: disable=x\na = 1\n# pylint: enable=x\n",
    ),

    case(
        "separate: two directives beside each other stay tight",
        SEPARATE,
        "a = 1\n# pylint: disable=x\n# fmt: off\nb = [1,\n  2]\n# fmt: on\n# pylint: enable=x\nc = 3\n",
        "a = 1\n\n# pylint: disable=x\n# fmt: off\nb = [1,\n  2]\n# fmt: on\n# pylint: enable=x\n\nc = 3\n",
    ),

    case(
        "separate: a gap beside a function is left to the formatter",
        SEPARATE,
        "a = 1\n# pylint: disable=x\ndef f():\n    pass\n# pylint: enable=x\nb = 2\n",
    ),
]

TIGHTEN_CASES = [
    case(
        "tighten: the blank lines inside a tight block go",
        TIGHTEN,
        "a = 1\n\n# pylint: disable=x\n\n\nb = 2\n\n# pylint: enable=x\n\nc = 3\n",
        "a = 1\n\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n\nc = 3\n",
    ),

    case(
        "tighten: a fmt block",
        TIGHTEN,
        "a = 1\n\n# fmt: off\n\nb = [1,\n  2]\n\n# fmt: on\n\nc = 3\n",
        "a = 1\n\n# fmt: off\nb = [1,\n  2]\n# fmt: on\n\nc = 3\n",
    ),

    case(
        "tighten: the block that ends a compound statement",
        TIGHTEN,
        "# pylint: disable=x\nif a:\n    b()\n\n# pylint: enable=x\n",
        "# pylint: disable=x\nif a:\n    b()\n# pylint: enable=x\n",
    ),

    case(
        "tighten: the closing comment that ends a function body",
        TIGHTEN,
        "def f():\n    # pylint: disable=x\n\n    v3 = 3\n\n    # pylint: enable=x\n",
        "def f():\n    # pylint: disable=x\n    v3 = 3\n    # pylint: enable=x\n",
    ),

    case(
        "tighten: a comment inside keeps the gap",
        TIGHTEN,
        "a = 1\n# pylint: disable=x\n\n# note\nb = 2\n# note\n\n# pylint: enable=x\nc = 3\n",
    ),

    case(
        "tighten: a function or a class beside the comment keeps the gap",
        TIGHTEN,
        "# pylint: disable=x\n\n\ndef f():\n    pass\n\n\n# pylint: enable=x\n",
    ),

    case(
        "tighten: a padded block keeps its blank lines",
        TIGHTEN,
        "a = 1\n# pylint: disable=x\n\nb = 2\n\n# pylint: enable=x\nc = 3\n",
        None,
        PADDED,
    ),

    case(
        "tighten: an empty block keeps its gap",
        TIGHTEN,
        "a = 1\n# pylint: disable=x\n\n# pylint: enable=x\nc = 3\n",
    ),

    case(
        "tighten: a disable with no enable keeps its gap",
        TIGHTEN,
        "a = 1\n# pylint: disable=x\n\nb = 2\n",
    ),
]


@pytest.mark.parametrize("item", SEPARATE_CASES + TIGHTEN_CASES, ids=lambda item: item.id)
def test_the_suppression_rules_write_the_blank_lines_of_a_block(item: Case) -> None:
    check_case(item)


@pytest.mark.parametrize("ending", ["\n", "\r\n"])
@pytest.mark.parametrize("padding", PADDINGS)
@pytest.mark.parametrize(
    "inside",

    [
        "# fmt: off\n\nx=  1\n# fmt: off",
        "# pylint: disable=x\nx=  1\n# pylint: enable=x",
        "# region R\n# endregion\n# region S\nx=  1\n# endregion",
        "# pylint: disable=x\n# note\n# fmt: off\n\n\nx=  1\n# pylint: enable=x",
    ],
)
def test_markers_inside_a_formatter_block_keep_their_text(
    ending: str, padding: SuppressionBlockPadding, inside: str
) -> None:
    text = f"a = 0\n# yapf: disable\n{inside}\n# fmt: on\nb = 2".replace("\n", ending)
    expected = text.replace("# yapf:", ending + "# yapf:").replace("b = 2", ending + "b = 2")
    config = Config.create("stanza", enable=["ZA3405", "ZA3407"], options=Options(suppression_block_padding=padding))

    assert fix(text, config).text == expected
    assert fix(expected, config).passes == 0
    assert lint(expected, config) == []


@pytest.mark.parametrize(
    "text",

    [
        "# fmt: off\n# fmt: off\n\nx = 1\n# fmt: on\n",
        "# yapf: disable\nx = 1\n# fmt: off\n\ny = 2\n# fmt: on\n",
        "# fmt: off\n# pylint: disable=x\n\nx = 1\n# fmt: on\n\n# pylint: enable=x\n",
        "# fmt: off\n# region X\nx = 1\n# fmt: on\n\n# endregion\n",
        "# region X\n# fmt: off\nx = 1\n# endregion\n",
        "# region A\n# region B # fmt: off\n# endregion # fmt: on\n# endregion A\n",
        "def f():\n    # fmt: off\n    # fmt: off\n\n    return  1\n    # fmt: on\n",
        "# fmt: off\n# region X\n# endregion\n# pylint: disable=x\n\nx = 1\n# pylint: enable=x",
    ],
)
def test_a_marker_pair_with_a_protected_end_stays_as_written(text: str) -> None:
    config = config_for([SEPARATE, TIGHTEN, "ZA3401", "ZA3405", "ZA3407"])
    assert fix(text, config).passes == 0


def test_the_separating_rule_reports_each_blank_line_at_its_comment() -> None:
    findings = findings_with("a = 1\n# pylint: disable=x\nb = 2\n# pylint: enable=x\nc = 3\n", SEPARATE)

    assert [(finding.line, finding.message) for finding in findings] == [
        (2, "Add a blank line above this suppression comment."),
        (4, "Add a blank line below this suppression comment."),
    ]


def test_the_tightening_rule_reports_at_its_comment_and_keeps_the_line_ending() -> None:
    text = "a = 1\r\n# pylint: disable=x\r\n\r\nb = 2\r\n# pylint: enable=x\r\nc = 3\r\n"
    findings = findings_with(text, TIGHTEN)

    assert [finding.line for finding in findings] == [2]

    assert fix(text, config_for([TIGHTEN, SEPARATE])).text == (
        "a = 1\r\n\r\n# pylint: disable=x\r\nb = 2\r\n# pylint: enable=x\r\n\r\nc = 3\r\n"
    )


def test_a_noqa_comment_silences_a_suppression_rule_at_its_comment() -> None:
    text = "a = 1\n# pylint: disable=x  # noqa: ZA3403\n\nb = 2\n# pylint: enable=x\nc = 3\n"
    assert [finding.code for finding in lint(text, config_for([SEPARATE, TIGHTEN]))] == [TIGHTEN, SEPARATE]
    silenced = text.replace("# noqa: ZA3403", "# noqa: ZA3403, ZA3404")
    assert [finding.line for finding in lint(silenced, config_for([SEPARATE, TIGHTEN]))] == [5]


def test_the_padding_setting_reads_padded_and_tight_and_refuses_anything_else() -> None:
    assert config_from_table({}).options.suppression_block_padding == "tight"
    assert config_from_table({"suppression-block-padding": "padded"}).options.suppression_block_padding == "padded"

    with pytest.raises(ConfigError):
        config_from_table({"suppression-block-padding": "loose"})


@pytest.mark.parametrize(
    ("comment", "expected"),

    [
        ("# fmt: off", ("start", frozenset({"fmt:"}))),
        ("# yapf: disable", ("start", frozenset({"fmt:"}))),
        ("# fmt: on", ("end", frozenset({"fmt:"}))),
        ("# fmt: off # fmt: on", ("end", frozenset({"fmt:"}))),
        ("# pylint: disable=a, b", ("start", frozenset({"a", "b"}))),
        ("# pylint:enable=b,a  # done", ("end", frozenset({"a", "b"}))),
        ("# pylint: disable-next=a", None),
        ("# pylint: disable", None),
        ("# fmt: off # fmt: skip", None),
        ("# disable=a", None),
    ],
)
def test_one_reading_tells_a_suppression_comment(comment: str, expected: object) -> None:
    assert read_suppression(comment) == expected


@pytest.mark.parametrize(
    ("comment", "expected"),

    [
        ("# type: ignore", True),
        ("# mypy: strict", True),
        ("# pyright: basic", True),
        ("# pylint: skip-file", True),
        ("# pylint: disable=x", True),
        ("# ruff: noqa", True),
        ("# pyre-strict", True),
        ("# pyre-ignore-all-errors", True),
        ("# pyright: ignore", False),
        ("# pyre-fixme[16]", False),
        ("# pyre-ignore[16]", False),
        ("# pylint: disable-next=x", False),
        ("# noqa", False),
        ("# fmt: off", False),
        ("# About x", False),
    ],
)
def test_one_reading_tells_a_directive_for_the_whole_file(comment: str, expected: bool) -> None:
    assert is_file_directive(comment) is expected


HEADER_CASES = [
    case(
        "header: a pyre-fixme stays with the statement below it",
        "ZA3022",
        "# pyre-fixme[16]\nx = foo.bar\n",
    ),

    case(
        "header: a pyre-ignore stays with the import below it, below the header",
        "ZA3022",
        "# Copyright\n# pyre-ignore[21]\nimport a\n",
        "# Copyright\n\n# pyre-ignore[21]\nimport a\n",
    ),

    case(
        "header: a pyre mode for the whole file is header",
        "ZA3022",
        "# pyre-strict\nx = 1\n",
        "# pyre-strict\n\nx = 1\n",
    ),

    case(
        "header: a directive for the whole file above a definition leaves the gap to the formatter",
        "ZA3022",
        "# type: ignore\ndef f():\n    pass\n",
    ),

    case(
        "header: an opening comment in the middle of the run ends the header above it",
        "ZA3022",
        "# Copyright\n# pylint: disable=x\n# About imports\nimport a\n# pylint: enable=x\nimport b\n",
        "# Copyright\n\n# pylint: disable=x\n# About imports\nimport a\n# pylint: enable=x\nimport b\n",
    ),

    case(
        "header: a padded block whose opening comment a note leads ends the header above the note",
        "ZA3022",
        "# mypy: strict\n# Note\n# pylint: disable=x\n\nx = 1\n\n# pylint: enable=x\ny = 1\n",
        "# mypy: strict\n\n# Note\n# pylint: disable=x\n\nx = 1\n\n# pylint: enable=x\ny = 1\n",
    ),

    case(
        "header: an opening comment at the end of the header leads the line below",
        "ZA3022",
        "# Copyright\n# pylint: disable=x\nimport os\n# pylint: enable=x\nimport sys\n",
        "# Copyright\n\n# pylint: disable=x\nimport os\n# pylint: enable=x\nimport sys\n",
    ),

    case(
        "header: a disable that nothing enables stays in the header",
        "ZA3022",
        "# Copyright\n# pylint: disable=x\nimport os\n",
        "# Copyright\n# pylint: disable=x\n\nimport os\n",
    ),

    *[
        case(
            f"header: the file directive {directive} is a header above any statement",
            "ZA3022",
            f"{directive}\nx = 1\n",
            f"{directive}\n\nx = 1\n",
        )
        for directive in ("# type: ignore", "# mypy: strict", "# pylint: skip-file", "# pylint: disable=x")
    ],

    case(
        "header: the header above a statement ends at its last file directive",
        "ZA3022",
        "# mypy: strict\n# About x\nx = 1\n",
        "# mypy: strict\n\n# About x\nx = 1\n",
    ),

    case(
        "header: an opening comment above a statement is no header",
        "ZA3022",
        "# pylint: disable=x\nx = 1\n# pylint: enable=x\n",
    ),
]


@pytest.mark.parametrize("item", HEADER_CASES, ids=lambda item: item.id)
def test_the_file_header_reads_directives_as_the_suppression_rules_do(item: Case) -> None:
    check_case(item)


# Each text puts a block beside what the rules around it judge: region markers, the file header, a commented sibling,
# an empty region, the end of a body and a fmt block.
INTERPLAY_TEXTS = [
    "a = 1\n# region R\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n# endregion R\nc = 3\n",
    "a = 1\n# pylint: disable=x\n# region R\nb = 2\n# endregion R\n# pylint: enable=x\nc = 3\n",
    "# Copyright\n# pylint: disable=x\nimport os\n# pylint: enable=x\nimport sys\n",
    '"""Doc."""\n# pylint: disable=x\nimport os\n# pylint: enable=x\nx = 1\n',
    "a = 1\n# note\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n# note\nc = 3\n",
    "a = 1\n# pylint: disable=x\n\n# note\nb = 2\n# pylint: enable=x\n\n# note\nc = 3\n",
    "a = 1\n# region E\n# endregion E\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n# region F\n# endregion F\nc = 3\n",
    "a = 1\n\n# pylint: disable=x\n\n# region E\n# endregion E\n\nb = 2\n\n# pylint: enable=x\n\nc = 3\n",
    "def f():\n    a = 1\n    # pylint: disable=x\n    b = 2\n\n    # pylint: enable=x\n    return b\n",
    "if a:\n    b = 1\n    # pylint: disable=x\n    c = 2\n    # pylint: enable=x\nelse:\n    d = 3\n",
    "a = 1\n# fmt: off\nb = [1,\n  2]\n\n# fmt: on\nc = 3\n",
    "for i in x:\n\n    # pylint: disable=x\n\n    a()\n    b()\n\n    # pylint: enable=x\n\n",
    "# Copyright\n# pylint: disable=x\n# About imports\nimport a\n# pylint: enable=x\nimport b\n",
    "# mypy: strict\n# Note\n# pylint: disable=x\n\nx = 1\n\n# pylint: enable=x\ny = 1\n",
]

# The rules that write or remove a blank line near a suppression comment, besides the two suppression rules.
NEIGHBORS = ["ZA3401", "ZA3407", "ZA3016", "ZA3022", "ZA3001", "ZA3203", "ZA3013", "ZA3052", "ZA3054", "ZA3905"]


def _subsets() -> list[tuple[str, ...]]:
    """Lists the rule sets a block meets: each suppression rule and both with every neighbor in turn, and with all."""
    both = (SEPARATE, TIGHTEN)

    return [
        *((rule, neighbor) for rule in both for neighbor in NEIGHBORS),
        *((*both, neighbor) for neighbor in NEIGHBORS),
        both,
        (*both, *NEIGHBORS),
    ]


@pytest.mark.parametrize("text", INTERPLAY_TEXTS, ids=range(len(INTERPLAY_TEXTS)))
def test_any_order_of_the_fixes_settles_on_the_text_of_a_batch_fix(text: str) -> None:
    for subset in _subsets():
        for padding in PADDINGS:
            options = Options(suppression_block_padding=padding, region_padding=padding)
            config = Config.create("none", enable=subset, options=options)
            batch = fix(text, config).text

            assert fix(batch, config).passes == 0, f"{subset} {padding}: a second fix changes the text"
            assert lint(batch, config) == [], f"{subset} {padding}: the fixed text is reported"

            for mode in ("first", "last", "code", "all"):
                assert fix_in_steps(text, config, mode, rounds=60) == batch, f"{subset} {padding}: {mode}"

            for each in apply_each_finding(text, config):
                assert fix(each, config).text == batch, f"{subset} {padding}: one finding of the text, then a fix"


# Each text, and what the Stanza level with the keepers of runs writes for it while the block is padded and tight.
KEEPER_TEXTS = [
    (
        "a = 1\n# pylint: disable=x\nc = 3\n# pylint: enable=x\nd = 4\n",

        {
            "padded": "a = 1\n\n# pylint: disable=x\n\nc = 3\n\n# pylint: enable=x\n\nd = 4\n",
            "tight": "a = 1\n\n# pylint: disable=x\nc = 3\n# pylint: enable=x\n\nd = 4\n",
        },
    ),

    (
        "class C:\n    a = 1\n    # pylint: disable=x\n    b = 2\n    # pylint: enable=x\n    c = 3\n",

        {
            "padded": "class C:\n    a = 1\n\n    # pylint: disable=x\n\n    b = 2\n\n    # pylint: enable=x\n\n    c = 3\n",
            "tight": "class C:\n    a = 1\n\n    # pylint: disable=x\n    b = 2\n    # pylint: enable=x\n\n    c = 3\n",
        },
    ),
]


@pytest.mark.parametrize(("text", "expected"), KEEPER_TEXTS, ids=range(len(KEEPER_TEXTS)))
def test_a_keeper_of_runs_removes_no_blank_line_beside_a_block(text: str, expected: dict[str, str]) -> None:
    # A keeper removes no blank line from a gap that holds a comment, so a suppression comment ends its run.
    for padding in PADDINGS:
        config = Config.create(
            "stanza", enable=["ZA3055", "ZA3056"], options=Options(suppression_block_padding=padding)
        )

        batch = fix(text, config).text

        assert batch == expected[padding], padding
        assert fix(batch, config).passes == 0, padding
        assert lint(batch, config) == [], padding

        for mode in ("first", "last"):
            assert fix_in_steps(text, config, mode, rounds=60) == batch, f"{padding}: {mode}"


def test_no_blank_line_goes_between_a_suppression_comment_and_a_region_marker() -> None:
    config = config_for([SEPARATE, "ZA3401"])

    assert fix(INTERPLAY_TEXTS[0], config).text == (
        "a = 1\n\n# region R\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n# endregion R\n\nc = 3\n"
    )

    assert fix(INTERPLAY_TEXTS[1], config).text == (
        "a = 1\n\n# pylint: disable=x\n# region R\n\nb = 2\n\n# endregion R\n# pylint: enable=x\n\nc = 3\n"
    )


LONE_CASES = [
    case(
        "lone: a disable that nothing enables moves with the region marker below it",
        "ZA3401",
        "a = 1\n# pylint: disable=x\n# region R\nb = 1\n# endregion\nc = 1\n",
        "a = 1\n\n# pylint: disable=x\n# region R\n\nb = 1\n\n# endregion\n\nc = 1\n",
    ),

    case(
        "lone: an enable that closes nothing takes a blank line below the closing marker above it",
        "ZA3401",
        "a = 1\n# region R\nb = 1\n# endregion\n# pylint: enable=x\nc = 1\n",
        "a = 1\n\n# region R\n\nb = 1\n\n# endregion\n\n# pylint: enable=x\nc = 1\n",
    ),

    case(
        "lone: a disable and an enable of other codes pair with nothing",
        "ZA3401",
        "a = 1\n# region R\n# pylint: disable=x\nb = 1\n# pylint: enable=y\n# endregion\nc = 1\n",
        "a = 1\n\n# region R\n\n# pylint: disable=x\nb = 1\n\n# pylint: enable=y\n# endregion\n\nc = 1\n",
    ),
]


@pytest.mark.parametrize("item", LONE_CASES, ids=lambda item: item.id)
def test_a_suppression_comment_that_pairs_with_none_moves_with_a_region_marker(item: Case) -> None:
    check_case(item)
    assert fix(item.before, Config.create("minimal", enable=["ZA3401"])).text == item.after


def test_the_separating_rule_leaves_the_gap_beside_a_region_marker_while_the_region_rule_is_off() -> None:
    # The region rule judges the gap beside its marker, so turning it on later moves no line the batch fix keeps.
    text = "a = 1\n# region R\n# pylint: disable=x\nb = 1\n# pylint: enable=x\n# endregion\nc = 1\n"
    alone = fix(text, config_for([SEPARATE])).text

    assert alone == "a = 1\n\n# region R\n# pylint: disable=x\nb = 1\n# pylint: enable=x\n# endregion\nc = 1\n"

    for level in ("minimal", "recommended", "stanza"):
        config = Config.create(level, enable=["ZA3401", SEPARATE])
        assert fix(alone, config).text == fix(text, config).text, level


def test_a_region_marker_that_pairs_with_none_moves_with_a_suppression_comment() -> None:
    # ZA3401 reads such a marker as an ordinary comment, so the separating rule does too.
    cases = [
        (
            "a = 1\n# region R\n# pylint: disable=x\nb = 1\n# pylint: enable=x\nc = 1\n",
            "a = 1\n\n# region R\n# pylint: disable=x\nb = 1\n# pylint: enable=x\n\nc = 1\n",
        ),

        (
            "a = 1\n# pylint: disable=x\nb = 1\n# pylint: enable=x\n# endregion\nc = 1\n",
            "a = 1\n\n# pylint: disable=x\nb = 1\n# pylint: enable=x\n\n# endregion\nc = 1\n",
        ),
    ]

    config = Config.create("recommended", enable=[SEPARATE])

    for before, after in cases:
        assert fix(before, config).text == after
        assert fix(fix(before, config_for([SEPARATE])).text, config).text == after


def test_a_padded_block_treats_a_region_marker_alike_inside_both_its_ends_while_the_region_rule_is_off() -> None:
    config = Config.create("stanza", disable=["ZA3401", "ZA3405"], options=PADDED)

    # The padding goes outside the block, and a gap beside a marker stays as written at both ends.
    tight = "a = 1\n# pylint: disable=x\n# region R\nb = 1\n# endregion\n# pylint: enable=x\nx = 1\n"
    outside = "a = 1\n\n# pylint: disable=x\n# region R\nb = 1\n# endregion\n# pylint: enable=x\n\nx = 1\n"
    padded = "a = 1\n\n# pylint: disable=x\n\n# region R\nb = 1\n# endregion\n\n# pylint: enable=x\n\nx = 1\n"

    assert fix(tight, config).text == outside
    assert fix(padded, config).text == padded


def test_no_rule_writes_a_blank_line_between_a_closing_comment_and_the_region_marker_below_it() -> None:
    # While the region rule is off, the marker stays with the closing comment, as ZA0016 writes no line above `#endregion`.
    texts: list[tuple[Level, str]] = [
        ("stanza", "a = 1\n# region R\n# pylint: disable=x\nb = 1\n# pylint: enable=x\n# endregion\nc = 1\n"),

        (
            "recommended",
            "import a\n# region R\n# pylint: disable=x\nimport os\n# pylint: enable=x\n# endregion\nx = 1\n",
        ),
    ]

    for level, text in texts:
        for padding in PADDINGS:
            config = Config.create(
                level,
                enable=[SEPARATE, TIGHTEN],
                disable=["ZA3401"],
                options=Options(suppression_block_padding=padding),
            )

            fixed = fix(text, config).text

            assert "# pylint: enable=x\n# endregion" in fixed, f"{level} {padding}: {fixed!r}"
            assert fix(fixed, config).text == fixed, f"{level} {padding}"


def test_the_blank_line_below_a_closing_comment_goes_above_an_opening_region_marker_below_it() -> None:
    # Only a closing marker stays with the closing comment, so the line goes above the region, not inside it.
    text = "import os\n# pylint: disable=x\nimport sys\n# pylint: enable=x\n# region S\nx = 1\n# endregion\ny = 2\n"
    levels: tuple[Level, ...] = ("recommended", "stanza")

    for level in levels:
        for padding in PADDINGS:
            config = Config.create(
                level,
                enable=[SEPARATE, TIGHTEN],
                disable=["ZA3401"],
                options=Options(suppression_block_padding=padding),
            )

            fixed = fix(text, config).text

            assert "# pylint: enable=x\n\n# region S\nx = 1\n" in fixed, f"{level} {padding}: {fixed!r}"
            assert fix(fixed, config).text == fixed, f"{level} {padding}"


def test_the_line_below_a_closing_comment_goes_above_an_opening_region_marker_while_the_region_rule_is_on() -> None:
    # The blank line ZA3401 writes below the marker does not stand in for it, so any order of the fixes writes it.
    text = "import os\n# pylint: disable=x\nimport sys\n# pylint: enable=x\n# region S\nx = 1\n# endregion\ny = 2\n"
    levels: tuple[Level, ...] = ("recommended", "stanza")

    for level in levels:
        for padding in PADDINGS:
            config = Config.create(
                level, enable=["ZA3401", SEPARATE, TIGHTEN], options=Options(suppression_block_padding=padding)
            )

            result = fix(text, config)

            assert "# pylint: enable=x\n\n# region S\n\nx = 1\n" in result.text, f"{level} {padding}: {result.text!r}"
            assert result.passes == 1, f"{level} {padding}"
            assert fix(fix(text, config_for(["ZA3401"])).text, config).text == result.text, f"{level} {padding}"

            for mode in ("first", "last"):
                assert fix_in_steps(text, config, mode, rounds=60) == result.text, f"{level} {padding}: {mode}"


def test_a_closing_region_marker_stays_with_the_closing_comment_above_it_whether_or_not_the_region_rule_is_on() -> None:
    text = "# region R\n# pylint: disable=x\nv1 = 1\n# pylint: enable=x\n# endregion\n# region R\nv2 = 2\nv3 = 3\n"

    for disable in ([], ["ZA3401"]):
        fixed = fix(text, Config.create("stanza", disable=disable)).text
        assert "# pylint: enable=x\n# endregion R\n" in fixed, f"{disable}: {fixed!r}"


def test_a_comment_below_the_closing_comment_takes_its_blank_line_outside_the_block() -> None:
    fixed = fix(INTERPLAY_TEXTS[4], config_for([SEPARATE, TIGHTEN, "ZA3016"])).text
    assert fixed == "a = 1\n\n# note\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n\n# note\nc = 3\n"


@pytest.mark.parametrize("level", ["minimal", "recommended", "stanza"])
def test_the_levels_settle_a_block_in_one_pass(level: Level) -> None:
    config = Config.create(level)

    for text in INTERPLAY_TEXTS:
        result = fix(text, config)

        assert result.passes <= 1
        assert lint(result.text, config) == []
        assert fix(result.text, config).text == result.text


def test_an_empty_region_directly_inside_a_tight_block_goes_with_no_blank_line_in_its_place() -> None:
    text = "a = 1\n\n# pylint: disable=x\n\n# region E\n# endregion E\n\nb = 2\n\n# region F\n# endregion F\n\n# pylint: enable=x\n\nc = 3\n"

    for rules in ([TIGHTEN, "ZA3407"], [SEPARATE, TIGHTEN, "ZA3407"]):
        result = fix(text, config_for(rules))

        assert result.text == "a = 1\n\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n\nc = 3\n", rules
        assert result.passes == 1, rules


def test_the_suppression_rules_are_in_the_stanza_level() -> None:
    recommended = {rule.code for rule in Config.create("recommended").rules}
    stanza = {rule.code for rule in Config.create("stanza").rules}

    assert {SEPARATE, TIGHTEN} <= stanza
    assert not {SEPARATE, TIGHTEN} & recommended


@pytest.mark.parametrize("tool", ["black", "ruff"])
@pytest.mark.parametrize("padding", PADDINGS)
def test_a_formatter_keeps_the_blank_lines_the_suppression_rules_write(
    tool: str, padding: SuppressionBlockPadding
) -> None:
    text = "\n\n".join(INTERPLAY_TEXTS[index] for index in (0, 3, 4, 8, 10))
    config = config_for([SEPARATE, TIGHTEN], Options(suppression_block_padding=padding))
    formatted = run_formatter(tool, text)

    assert formatted is not None

    fixed = fix(formatted, config).text

    assert run_formatter(tool, fixed) == fixed
    assert apply_edits(SourceFile(fixed), lint(fixed, config)) == fixed


@pytest.mark.parametrize("tool", ["black", "ruff"])
@pytest.mark.parametrize("tail", ["", "x = 1\n", "\n\ndef f():\n    pass\n"])
def test_a_closing_comment_below_the_last_import_keeps_the_blank_line_black_writes(tool: str, tail: str) -> None:
    # Black writes a blank line below the last import whatever follows, and `ruff format` keeps one it finds.
    text = "# pylint: disable=x\nimport a\n\n# pylint: enable=x\n" + tail
    config = config_for([SEPARATE, TIGHTEN])
    fixed = fix(text, config).text

    assert "import a\n\n# pylint: enable=x\n" in fixed
    assert run_formatter(tool, fixed) == fixed


@pytest.mark.parametrize("padding", PADDINGS)
@pytest.mark.parametrize("level", ["minimal", "recommended", "stanza"])
def test_a_gap_between_a_region_marker_and_a_suppression_comment_stays_as_written(
    level: Level, padding: SuppressionBlockPadding
) -> None:
    # As ZA0401, ZA0403 and ZA0404 leave a gap between two directives, no rule writes or removes a blank line there.
    options = Options(suppression_block_padding=padding, region_padding=padding)
    config = Config.create(level, options=options)
    inside = "\n" if padding == "padded" else ""
    block = f"# pylint: disable=x\n{inside}b = 2\n{inside}# pylint: enable=x\n"

    for gap in ("", "\n"):
        text = f"a = 1\n\n# region R\n{gap}{block}{gap}# endregion R\n\nc = 3\n"
        assert fix(text, config).text == text, f"{gap!r}"


def test_the_comments_above_an_opening_comment_lead_no_unit_while_the_block_is_padded() -> None:
    # The blank line the padded block takes below its opening comment sets the comments above it apart from the code,
    # so no rule writes a line above them, whether or not the block is padded yet.
    tight = "# pylint: disable=x\n\nb = 1\n\n# pylint: enable=x\n# region R\n# pylint: disable=y\nc = 1\n\n# pylint: enable=y\n# endregion R\n"
    padded = tight.replace("disable=y\nc", "disable=y\n\nc")

    configs = [
        config_for(["ZA3016", SEPARATE, TIGHTEN], PADDED),
        Config.create("stanza", disable=["ZA3401"], options=PADDED),
    ]

    for config in configs:
        assert fix(tight, config).text == padded
        assert fix(padded, config).text == padded


# Each text, the level or the rules, the padding of a block, whether ZA3401 is on, and the text one pass writes.
# The texts of a pair that differ only in a blank line a rule writes or removes settle on one text.
MARKED = ("ZA3016", "ZA3401", SEPARATE, TIGHTEN)
MARKERS_AND_HEADERS = ("ZA3001", "ZA3019", "ZA3022", "ZA3401", "ZA3407", SEPARATE, TIGHTEN)

SETTLED_TEXTS: list[tuple[Level | tuple[str, ...], SuppressionBlockPadding, bool, str, str]] = [
    (
        MARKERS_AND_HEADERS,
        "tight",
        True,
        "import os\n# pylint: disable=x\nimport sys\n# pylint: enable=x\n# pylint: disable=y\n\nv1 = 1\n# pylint: enable=y\n",
        "import os\n\n# pylint: disable=x\nimport sys\n# pylint: enable=x\n\n# pylint: disable=y\nv1 = 1\n# pylint: enable=y\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "padded",
        True,
        "import os\n# pylint: disable=x\nimport sys\n# pylint: enable=x\n# pylint: disable=y\nv1 = 1\n# pylint: enable=y\n",
        "import os\n\n# pylint: disable=x\n\nimport sys\n\n# pylint: enable=x\n\n# pylint: disable=y\n\nv1 = 1\n\n# pylint: enable=y\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "padded",
        True,
        "# pylint: disable=z\n\n# pylint: disable=x\n# pylint: enable=x\n# pylint: disable=y\n\nv1 = 1\n\n# pylint: enable=y\n",
        "# pylint: disable=z\n\n# pylint: disable=x\n# pylint: enable=x\n# pylint: disable=y\n\nv1 = 1\n\n# pylint: enable=y\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "padded",
        True,
        "# pylint: disable=z\n\n# pylint: disable=x\n# pylint: enable=x\n# pylint: disable=y\nv1 = 1\n# pylint: enable=y\n",
        "# pylint: disable=z\n\n# pylint: disable=x\n# pylint: enable=x\n# pylint: disable=y\n\nv1 = 1\n\n# pylint: enable=y\n",
    ),

    (
        "stanza",
        "tight",
        True,
        "# pylint: disable=y\n\nv2 = 2\n\n# pylint: enable=y\n# pylint: disable=x\n\nv3 = 3\n\nv4 = 4\n\nv5 = 5\n\nv6 = 6\n\n# pylint: enable=x\n",
        "# pylint: disable=y\nv2 = 2\n# pylint: enable=y\n# pylint: disable=x\nv3 = 3\n\nv4 = 4\n\nv5 = 5\n\nv6 = 6\n# pylint: enable=x\n",
    ),

    (
        "stanza",
        "tight",
        True,
        "v1 = 1\n# endregion Q\n# region R\nv3 = 3\n# endregion R\n",
        "v1 = 1\n\n# endregion Q\n# region R\n\nv3 = 3\n\n# endregion R\n",
    ),

    (
        "stanza",
        "tight",
        True,
        "v1 = 1\n# endregion Q\n# region R\n\nv3 = 3\n\n# endregion R\n",
        "v1 = 1\n\n# endregion Q\n# region R\n\nv3 = 3\n\n# endregion R\n",
    ),

    (
        MARKED,
        "tight",
        True,
        "# pylint: disable=y\na = 1\n# pylint: enable=y\n# region R\n# note\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n# endregion R\n",
        "# pylint: disable=y\na = 1\n# pylint: enable=y\n\n# region R\n\n# note\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n# endregion R\n",
    ),

    (
        MARKED,
        "tight",
        True,
        "# pylint: disable=y\na = 1\n# pylint: enable=y\n# region R\n# note\n# pylint: disable=x\n\nb = 2\n# pylint: enable=x\n# endregion R\n",
        "# pylint: disable=y\na = 1\n# pylint: enable=y\n\n# region R\n\n# note\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n# endregion R\n",
    ),

    (
        MARKED,
        "tight",
        True,
        "# pylint: disable=y\na = 1\n# pylint: enable=y\n# region R\n\n# note\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n# endregion R\n",
        "# pylint: disable=y\na = 1\n# pylint: enable=y\n\n# region R\n\n# note\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n# endregion R\n",
    ),

    (
        MARKED,
        "tight",
        False,
        "# pylint: disable=y\na = 1\n# pylint: enable=y\n# region R\n# note\n# pylint: disable=x\n\nb = 2\n# pylint: enable=x\n# endregion R\n",
        "# pylint: disable=y\na = 1\n# pylint: enable=y\n\n# region R\n# note\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n# endregion R\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "tight",
        True,
        "import os\n# pylint: disable=x\nimport sys\n# pylint: enable=x\n# region Q\n# endregion Q\n# region S\nc = 3\n# endregion S\n",
        "import os\n\n# pylint: disable=x\nimport sys\n# pylint: enable=x\n\n# region S\n\nc = 3\n\n# endregion S\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "padded",
        True,
        "import os\n# pylint: disable=x\nimport sys\n# pylint: enable=x\n# region Q\n# endregion Q\n# region S\nc = 3\n# endregion S\n",
        "import os\n\n# pylint: disable=x\n\nimport sys\n\n# pylint: enable=x\n\n# region S\n\nc = 3\n\n# endregion S\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "tight",
        False,
        "a = 1\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n# region Q\n# endregion Q\n# region S\nc = 3\n# endregion S\nd = 4\n",
        "a = 1\n\n# pylint: disable=x\nb = 2\n# pylint: enable=x\n# region S\nc = 3\n# endregion S\nd = 4\n",
    ),

    (
        "stanza",
        "tight",
        True,
        "# pylint: disable=x\nv2 = 2\n# pylint: enable=x\n# region R\n# endregion R\n# pylint: disable=y\n# note\nv5 = 5\n# pylint: enable=y\n",
        "# pylint: disable=x\nv2 = 2\n# pylint: enable=x\n\n# pylint: disable=y\n# note\nv5 = 5\n# pylint: enable=y\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "padded",
        False,
        "# pylint: disable=x\nv1 = 1\n# region Q\n# endregion Q\n# pylint: enable=x\n",
        "# pylint: disable=x\n\nv1 = 1\n\n# pylint: enable=x\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "padded",
        True,
        "v6 = 6\n# endregion R\n# region R\n# endregion R\n# pylint: disable=x\n# pylint: enable=x\n",
        "v6 = 6\n\n# endregion R\n# pylint: disable=x\n# pylint: enable=x\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "tight",
        True,
        "# region Q\n# endregion Q\n# pylint: enable=x\nv1 = 1\n",
        "# pylint: enable=x\n\nv1 = 1\n",
    ),

    (
        "stanza",
        "tight",
        True,
        "def g():\n    # region R\n    # pylint: disable=x\n    # region Q\n    v1 = 1\n    # endregion Q\n    # pylint: enable=x\n    # endregion R\n",
        "def g():\n    # region R\n    # pylint: disable=x\n    # region Q\n\n    v1 = 1\n\n    # endregion Q\n    # pylint: enable=x\n    # endregion R\n",
    ),

    (
        "stanza",
        "tight",
        False,
        "# pylint: disable=y\nv1 = 1\n\n# pylint: enable=y\n# region Q\n\n# endregion Q\n# pylint: disable=x\n\nv2 = 2\n# pylint: enable=x\n# endregion Q\nv3 = 3\n",
        "# pylint: disable=y\nv1 = 1\n# pylint: enable=y\n# pylint: disable=x\nv2 = 2\n# pylint: enable=x\n\n# endregion Q\nv3 = 3\n",
    ),

    (
        "stanza",
        "padded",
        True,
        "v0 = 0\n# pylint: disable=x\nv1 = 1\n# pylint: enable=x\n# pylint: disable=x\n# note\n\n# note\nv30 = 30\n# pylint: enable=x\n",

        "v0 = 0\n\n# pylint: disable=x\n\nv1 = 1\n\n# pylint: enable=x\n\n# pylint: disable=x\n\n# note\n\n# note\nv30 = 30\n\n"
        "# pylint: enable=x\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "tight",
        True,
        "v0 = 0\n# pylint: disable=x\nv1 = 1\n# pylint: enable=x\n# region Q\n# note\n\nv7 = [\n    1,\n]\n# endregion Q\n",
        "v0 = 0\n\n# pylint: disable=x\nv1 = 1\n# pylint: enable=x\n\n# region Q\n\n# note\n\nv7 = [\n    1,\n]\n\n# endregion Q\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "tight",
        True,
        "# region R\nv9 = 9\n# endregion R\n# fmt: off\n\nv10 = 10\n# fmt: on\n",
        "# region R\n\nv9 = 9\n\n# endregion R\n# fmt: off\nv10 = 10\n# fmt: on\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "padded",
        True,
        "# region R\nv9 = 9\n# endregion R\n# fmt: off\n\nv10 = 10\n# fmt: on\n",
        "# region R\n\nv9 = 9\n\n# endregion R\n# fmt: off\n\nv10 = 10\n\n# fmt: on\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "tight",
        True,
        "# region Q\nv16 = 16\n# endregion R\n# fmt: off\n# region Q\n# endregion Q\n",
        "# region Q\n\nv16 = 16\n# endregion R\n# fmt: off\n# region Q\n# endregion Q\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "tight",
        True,
        "# pylint: enable=x\n# fmt: off\n# region R\n\n# endregion Q\nv1 = 1\n",
        "# pylint: enable=x\n# fmt: off\n# region R\n\n# endregion Q\nv1 = 1\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "tight",
        True,
        "# pylint: disable=x\nv1 = 1\n# pylint: enable=x\n# fmt: off\n\nv2 = [\n]\n# fmt: on\n",
        "# pylint: disable=x\nv1 = 1\n# pylint: enable=x\n\n# fmt: off\nv2 = [\n]\n# fmt: on\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "tight",
        True,
        "def g():\n    # pylint: disable=x\n    v1 = 1\n    # pylint: enable=x\n    # fmt: off\n\n    v2 = [\n    ]\n    # fmt: on\n",
        "def g():\n    # pylint: disable=x\n    v1 = 1\n    # pylint: enable=x\n\n    # fmt: off\n    v2 = [\n    ]\n    # fmt: on\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "tight",
        True,
        "def f():\n    a = 1\n    # pylint: disable=x\n    b = [1,\n 2]\n    # pylint: enable=x\n    c = 3\n",
        "def f():\n    a = 1\n\n    # pylint: disable=x\n    b = [1,\n 2]\n    # pylint: enable=x\n\n    c = 3\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "padded",
        True,
        "def f():\n    a = 1\n    # pylint: disable=x\n    b = [1,\n 2]\n    # pylint: enable=x\n    c = 3\n",
        "def f():\n    a = 1\n\n    # pylint: disable=x\n\n    b = [1,\n 2]\n\n    # pylint: enable=x\n\n    c = 3\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "tight",
        True,
        "def f():\n    a = 1\n    # pylint: disable=x\n    b = '''x\ny'''\n    # pylint: enable=x\n    c = 3\n",
        "def f():\n    a = 1\n\n    # pylint: disable=x\n    b = '''x\ny'''\n    # pylint: enable=x\n\n    c = 3\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "padded",
        True,
        "def f():\n    a = 1\n    # pylint: disable=x\n    b = '''x\ny'''\n    # pylint: enable=x\n    c = 3\n",
        "def f():\n    a = 1\n\n    # pylint: disable=x\n\n    b = '''x\ny'''\n\n    # pylint: enable=x\n\n    c = 3\n",
    ),

    # At module level the code stands at column 0 and so never splits a pair: these four guard against a regression.
    (
        MARKERS_AND_HEADERS,
        "tight",
        True,
        "a = 1\n# pylint: disable=x\nb = [1,\n2]\n# pylint: enable=x\nc = 3\n",
        "a = 1\n\n# pylint: disable=x\nb = [1,\n2]\n# pylint: enable=x\n\nc = 3\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "padded",
        True,
        "a = 1\n# pylint: disable=x\nb = [1,\n2]\n# pylint: enable=x\nc = 3\n",
        "a = 1\n\n# pylint: disable=x\n\nb = [1,\n2]\n\n# pylint: enable=x\n\nc = 3\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "tight",
        True,
        "a = 1\n# pylint: disable=x\nb = '''x\ny'''\n# pylint: enable=x\nc = 3\n",
        "a = 1\n\n# pylint: disable=x\nb = '''x\ny'''\n# pylint: enable=x\n\nc = 3\n",
    ),

    (
        MARKERS_AND_HEADERS,
        "padded",
        True,
        "a = 1\n# pylint: disable=x\nb = '''x\ny'''\n# pylint: enable=x\nc = 3\n",
        "a = 1\n\n# pylint: disable=x\n\nb = '''x\ny'''\n\n# pylint: enable=x\n\nc = 3\n",
    ),
]


@pytest.mark.parametrize(
    ("rules", "padding", "marking", "text", "expected"),
    SETTLED_TEXTS,

    ids=[
        "closer-tight",
        "closer-padded",
        "header-padded",
        "header-tight",
        "run-keepers",
        "unpaired-endregion-tight",
        "unpaired-endregion-padded",
        "opener-unpadded-tight-region",
        "opener-padded-tight-region",
        "opener-padded-below-only",
        "opener-padded-no-region",
        "empty-region-closer-tight",
        "empty-region-closer-padded",
        "empty-region-no-region-rule",
        "empty-region-commented",
        "empty-region-in-block",
        "unpaired-endregion-above-block",
        "empty-region-above-header",
        "marker-in-body-header",
        "empty-region-above-unpadded-opener",
        "closer-above-padded-opener-run",
        "closer-above-region-comment",
        "fmt-block-below-endregion-tight",
        "fmt-block-below-endregion-padded",
        "fmt-off-above-empty-region",
        "fmt-off-below-header-empty-region",
        "closer-above-padded-fmt-block",
        "closer-above-padded-fmt-block-in-body",
        "continuation-bracket-in-body-tight",
        "continuation-bracket-in-body-padded",
        "continuation-string-in-body-tight",
        "continuation-string-in-body-padded",
        "continuation-bracket-at-module-tight",
        "continuation-bracket-at-module-padded",
        "continuation-string-at-module-tight",
        "continuation-string-at-module-padded",
    ],
)
def test_one_pass_writes_one_text_beside_the_markers_of_a_gap(
    rules: Level | tuple[str, ...], padding: SuppressionBlockPadding, marking: bool, text: str, expected: str
) -> None:
    # The gap is read as the fixes of ZA3401, ZA3403, ZA3404 and ZA3407 leave it, so the other rules write their lines in the same pass.
    options = Options(suppression_block_padding=padding)
    disable = [] if marking else ["ZA3401"]

    config = (
        config_for([code for code in rules if code not in disable], options)
        if isinstance(rules, tuple)
        else Config.create(rules, disable=disable, options=options)
    )

    result = fix(text, config)

    assert result.text == expected
    assert result.passes == (0 if text == expected else 1)
    assert fix(expected, config).text == expected


def test_a_blank_line_splits_no_pair_when_the_source_reads_no_tokens(monkeypatch: pytest.MonkeyPatch) -> None:
    # No source that parses fails to tokenize, so the tokenizer is made to fail; then every line with text counts as a start.
    source = SourceFile("def f():\n    # pylint: disable=x\n    b = 1\n\n    c = 2\n    # pylint: enable=x\n")
    assert source.comments_by_line

    def fail(lines: object) -> None:
        raise tokenize.TokenError("unterminated")

    monkeypatch.setattr(source_module, "generate_tokens", fail)

    assert source.logical_line_starts == frozenset({1, 2, 3, 5, 6})
    assert _shares_block(source, Marker(2, "start", "", 0), Marker(6, "end", "", 0))
