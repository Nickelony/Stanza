"""The `--reset` of `format` removes every blank line outside a string but one beside a comment or between imports."""

from __future__ import annotations

import ast
import io
import sys

from pathlib import Path

import pytest

from nickelony_stanza.cli import run
from nickelony_stanza.reset import reset_blank_lines
from tests.helpers import write_file


def test_every_blank_line_between_statements_and_definitions_goes() -> None:
    text = "import os\n\n\nx = 1\n\ny = 2\n\n\ndef f():\n\n    a = 1\n\n    return a\n"
    assert reset_blank_lines(text) == "import os\nx = 1\ny = 2\ndef f():\n    a = 1\n    return a\n"


def test_a_blank_line_inside_brackets_goes() -> None:
    assert reset_blank_lines("x = [\n    1,\n\n    2,\n]\n") == "x = [\n    1,\n    2,\n]\n"


def test_a_blank_line_inside_a_string_stays() -> None:
    text = 'x = 1\n\ndoc = """first\n\nsecond"""\n\ny = 2\n'
    assert reset_blank_lines(text) == 'x = 1\ndoc = """first\n\nsecond"""\ny = 2\n'


def test_a_blank_line_inside_a_multi_line_f_string_stays() -> None:
    text = 'name = "a"\n\ntext = f"""{name}\n\n{name}"""\n'
    assert reset_blank_lines(text) == 'name = "a"\ntext = f"""{name}\n\n{name}"""\n'


def test_one_blank_line_stays_above_and_below_a_comment_only_line() -> None:
    text = "x = 1\n\n\n# The counters below.\n\n\ny = 2\n"
    assert reset_blank_lines(text) == "x = 1\n\n# The counters below.\n\ny = 2\n"


def test_a_trailing_comment_after_code_does_not_count() -> None:
    assert reset_blank_lines("x = 1  # one\n\ny = 2\n") == "x = 1  # one\ny = 2\n"


def test_a_detached_run_of_comments_keeps_its_blank_line_on_each_side() -> None:
    text = "x = 1\n\n# A note,\n# which runs over two lines,\n# and a third.\n\ny = 2\n"
    assert reset_blank_lines(text) == text


def test_a_blank_line_between_two_comment_lines_stays() -> None:
    text = "# The first note.\n\n# The second note.\nx = 1\n"
    assert reset_blank_lines(text) == text


def test_several_blank_lines_beside_a_comment_shrink_to_one() -> None:
    assert reset_blank_lines("x = 1\n\n\n\n# A note.\ny = 2\n") == "x = 1\n\n# A note.\ny = 2\n"


def test_a_comment_that_touches_the_code_below_gets_no_blank_line() -> None:
    text = "x = 1\n# The count.\ny = 2\n"
    assert reset_blank_lines(text) == text


def test_blank_lines_at_the_start_and_the_end_go() -> None:
    assert reset_blank_lines("\n\n# A header.\nx = 1\n# A footer.\n\n\n") == "# A header.\nx = 1\n# A footer.\n"


def test_windows_line_endings_are_kept() -> None:
    assert reset_blank_lines("x = 1\r\n\r\n# A note.\r\n\r\n\r\ny = 2\r\n") == "x = 1\r\n\r\n# A note.\r\n\r\ny = 2\r\n"


def test_a_reset_of_its_own_output_changes_nothing() -> None:
    text = "x = 1\n\n\n# A note.\n\n\n\ny = '''a\n\nb'''\n\n\nz = 3\n"
    once = reset_blank_lines(text)

    assert reset_blank_lines(once) == once


def test_a_form_feed_after_a_comment_breaks_no_line() -> None:
    text = "x = 1  # note\x0c\ny = 2\nprint(x, y)\n"
    assert reset_blank_lines(text) == text


def test_a_line_separator_inside_a_comment_breaks_no_line() -> None:
    text = "# a\u2028b\n\nx = 1\n\ny = 2\n"
    assert reset_blank_lines(text) == "# a\u2028b\n\nx = 1\ny = 2\n"


def test_page_breaks_above_a_docstring_go_and_its_blank_lines_stay() -> None:
    text = 'x = 1\n\x0c\n\x0c\n\x0c\ns = """p\n\nq"""\n'
    assert reset_blank_lines(text) == 'x = 1\ns = """p\n\nq"""\n'


def test_old_mac_line_endings_are_kept() -> None:
    assert reset_blank_lines("x = 1\r\r# A note.\r\r\ry = 2\r") == "x = 1\r\r# A note.\r\ry = 2\r"


def test_one_blank_line_between_two_imports_stays() -> None:
    text = "import os\n\n\nimport sys\n\nfrom a import b\nimport c\n\nx = 1\n"
    assert reset_blank_lines(text) == "import os\n\nimport sys\n\nfrom a import b\nimport c\nx = 1\n"


def test_a_blank_line_between_imports_in_a_block_stays() -> None:
    text = "try:\n    import a\n\n    import b\n\n    x = 1\nexcept ImportError:\n    pass\n"
    assert reset_blank_lines(text) == "try:\n    import a\n\n    import b\n    x = 1\nexcept ImportError:\n    pass\n"


IGNORED_OFF = [
    "# fmt: off # fmt: on",
    "# fmt:on; fmt:off",
    "# yapf: disable # yapf: enable",
    "x = [\n    1,\n    # fmt: off\n]",
    "x = (\n    # note # fmt:off\n    # note\n)",
    "x = {\n    # yapf: disable\n\n    # fmt: off\n}",
]


@pytest.mark.parametrize("prefix", IGNORED_OFF)
def test_a_comment_that_opens_no_formatter_region_leaves_the_rest_of_the_file_free(prefix: str) -> None:
    text = prefix + "\nx = 1\n\n\ny = 2"
    assert reset_blank_lines(text) == prefix + "\nx = 1\ny = 2"


def test_a_region_formatting_is_off_in_keeps_its_blank_lines() -> None:
    text = "x = 1\n# fmt: off\ny = [\n\n\n    1,\n]\n# fmt: on\nz = 2\n\nw = 3\n"
    assert reset_blank_lines(text) == "x = 1\n# fmt: off\ny = [\n\n\n    1,\n]\n# fmt: on\nz = 2\nw = 3\n"


def test_an_unclosed_bracket_is_a_syntax_error() -> None:
    with pytest.raises(SyntaxError):
        reset_blank_lines("x = (\n\n")


def test_a_reset_is_refused_with_a_check(tmp_path: Path, capsys: pytest.CaptureFixture[str]) -> None:
    text = "x = 1\n\ny = 2\n"
    path = write_file(tmp_path, "a.py", text)

    assert run(["format", "--reset", "--check", "--formatter", "none", str(path)]) == 2
    assert "--reset cannot be combined with --check" in capsys.readouterr().err
    assert path.read_text() == text


def test_a_reset_formats_the_named_files_alone_and_a_second_run_changes_nothing(tmp_path: Path) -> None:
    text = "import os\n\n\nx = 1\n\ny = 2\n\n# Below.\n\n\nz = os.sep\n"
    named = write_file(tmp_path, "named.py", text)
    other = write_file(tmp_path, "other.py", text)
    arguments = ["format", "--reset", "--formatter", "none", "--level", "recommended"]

    assert run([*arguments, str(named)]) == 0

    reset = named.read_text()

    assert reset != text
    assert "\n\n# Below.\n\n" in reset
    assert other.read_text() == text

    stamp = named.stat().st_mtime_ns

    assert run([*arguments, str(named)]) == 0
    assert named.stat().st_mtime_ns == stamp


def test_a_reset_formats_a_file_with_old_mac_line_endings(tmp_path: Path) -> None:
    path = tmp_path / "a.py"
    path.write_bytes(b"x = 1\r\ry = 2\r")

    assert run(["format", "--reset", "--formatter", "none", "--level", "none", str(path)]) == 0
    assert path.read_bytes() == b"x = 1\ry = 2\r"


def test_the_reset_reads_standard_input(
    monkeypatch: pytest.MonkeyPatch, capsysbinary: pytest.CaptureFixture[bytes]
) -> None:
    class _Input:
        buffer = io.BytesIO(b"x = 1\n\ny = 2\n")

    monkeypatch.setattr(sys, "stdin", _Input())

    assert run(["format", "--reset", "--formatter", "none", "--level", "none", "-"]) == 0
    assert capsysbinary.readouterr().out == b"x = 1\ny = 2\n"


_FIELDS = [
    'f"""{(1 +\n\n 2)=}"""',
    'f"""{(1 +\n\n\n 2)=}"""',
    'f"""{[1,\n\n2]=}"""',
]

if sys.version_info >= (3, 12):
    _FIELDS.extend(['f"""{(f"{1}" +\n\n "b")=}"""', 'f"""{(1 +\n# region X\n# endregion X\n 2)=}"""'])

if sys.version_info >= (3, 14):
    _FIELDS.append('t"""{(1 +\n\n 2)}"""')


@pytest.mark.parametrize("level", ["recommended", "stanza"])
@pytest.mark.parametrize("expression", _FIELDS)
def test_interpolated_text_survives_reset_and_fix(tmp_path: Path, level: str, expression: str) -> None:
    text = f"x = {expression}\n"
    path = write_file(tmp_path, "a.py", "\n" + text)

    assert run(["format", "--reset", "--formatter", "none", "--level", level, str(path)]) == 0
    assert ast.dump(ast.parse(path.read_bytes())) == ast.dump(ast.parse(text))
    assert path.read_text() == text


def test_reset_verifies_the_tree_before_formatting(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    path = write_file(tmp_path, "a.py", "x = 1\n")

    def fail_pipeline(*args: object, **kwargs: object) -> None:
        pytest.fail("The formatter pipeline ran before the reset tree was verified.")

    monkeypatch.setattr("nickelony_stanza.cli.run_pipeline", fail_pipeline)
    monkeypatch.setattr("nickelony_stanza.reset.read_layout_blank_lines", lambda source: [1])

    assert run(["format", "--reset", "--formatter", "none", str(path)]) == 2
    assert path.read_text() == "x = 1\n"
