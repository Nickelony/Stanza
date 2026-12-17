"""The `report-only` key: rules that keep reporting while no command applies their fixes."""

from __future__ import annotations

from pathlib import Path

import pytest

from nickelony_stanza import ConfigError, fix, lint
from nickelony_stanza.cli import run
from nickelony_stanza.config import Config, config_from_table
from tests.helpers import write_file

# ZA3002 asks for the blank line after the declarations, and ZA3001 for the ones around the multi-line `if`.
SOURCE = "a = 1\nb = 2\nrun()\nif a:\n    b()\nrun()\n"
PYPROJECT = '[tool.stanza]\nlevel = "stanza"\nreport-only = ["ZA3002"]\n'


def test_fix_never_writes_the_fix_of_a_listed_rule_and_writes_the_others(
    tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    write_file(tmp_path, "pyproject.toml", PYPROJECT)
    path = write_file(tmp_path, "a.py", SOURCE)

    assert run(["fix", "--config", str(tmp_path / "pyproject.toml"), str(path)]) == 0

    fixed = path.read_text()

    assert fixed.startswith("a = 1\nb = 2\nrun()\n")
    assert "\n\nif a:" in fixed

    error = capsys.readouterr().err

    assert "report-only: these findings are never fixed" in error
    assert "a.py:3:1: ZA3002" in error


def test_a_second_run_changes_nothing_and_a_listed_rule_does_not_stop_the_fix_from_settling(tmp_path: Path) -> None:
    write_file(tmp_path, "pyproject.toml", PYPROJECT)

    path = write_file(tmp_path, "a.py", SOURCE)
    config = str(tmp_path / "pyproject.toml")

    assert run(["fix", "--config", config, str(path)]) == 0

    stamp = path.stat().st_mtime_ns

    assert run(["fix", "--config", config, str(path)]) == 0
    assert path.stat().st_mtime_ns == stamp


def test_format_check_prints_a_listed_finding_and_exits_with_zero(
    tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    write_file(tmp_path, "pyproject.toml", PYPROJECT)

    path = write_file(tmp_path, "a.py", "a = 1\nb = 2\nrun()\n")
    code = run(["format", "--check", "--formatter", "none", "--config", str(tmp_path / "pyproject.toml"), str(path)])

    assert code == 0
    assert "a.py:3:1: ZA3002" in capsys.readouterr().err


def test_format_check_fails_for_the_same_finding_when_nothing_is_listed(tmp_path: Path) -> None:
    write_file(tmp_path, "pyproject.toml", '[tool.stanza]\nlevel = "stanza"\n')
    path = write_file(tmp_path, "a.py", "a = 1\nb = 2\nrun()\n")

    assert (
        run(["format", "--check", "--formatter", "none", "--config", str(tmp_path / "pyproject.toml"), str(path)]) == 1
    )


def test_format_check_still_fails_for_a_finding_that_is_not_listed(tmp_path: Path) -> None:
    write_file(tmp_path, "pyproject.toml", PYPROJECT)
    path = write_file(tmp_path, "a.py", SOURCE)

    assert (
        run(["format", "--check", "--formatter", "none", "--config", str(tmp_path / "pyproject.toml"), str(path)]) == 1
    )


def test_check_still_reports_and_fails_for_a_listed_rule(tmp_path: Path, capsys: pytest.CaptureFixture[str]) -> None:
    write_file(tmp_path, "pyproject.toml", PYPROJECT)
    path = write_file(tmp_path, "a.py", "a = 1\nb = 2\nrun()\n")

    assert run(["check", "--config", str(tmp_path / "pyproject.toml"), str(path)]) == 1
    assert "ZA3002" in capsys.readouterr().out


def test_a_rule_is_listed_by_code_or_by_name_and_need_not_be_enabled() -> None:
    by_name = config_from_table({"report-only": ["separate-declaration-runs", "ZA3002", "ZA3003"]})

    assert by_name.report_only == ("ZA3002", "ZA3003")
    assert Config.create(level="none", report_only=["ZA3002"]).report_only == ("ZA3002",)


def test_an_empty_list_lists_nothing() -> None:
    assert config_from_table({"report-only": []}).report_only == ()
    assert config_from_table({}).report_only == ()


def test_a_listed_rule_is_still_linted_and_still_fixed_by_a_run_that_does_not_list_it() -> None:
    listed = Config.create("stanza", report_only=["ZA3002"])
    plain = Config.create("stanza")

    assert [finding.code for finding in lint(SOURCE, listed)] == [finding.code for finding in lint(SOURCE, plain)]
    assert fix(SOURCE, listed).text != fix(SOURCE, plain).text


@pytest.mark.parametrize(
    ("value", "message"),

    [
        (["ZA9999"], "Unknown rule 'ZA9999' in report-only."),
        ("ZA3002", "'report-only' in [tool.stanza] must be a list of strings."),
        ([3002], "'report-only' in [tool.stanza] must be a list of strings."),
    ],
)
def test_a_list_that_names_no_rule_or_is_no_list_of_strings_is_an_error(value: object, message: str) -> None:
    with pytest.raises(ConfigError, match=message.replace("[", r"\[").replace("]", r"\]")):
        config_from_table({"report-only": value})
