"""The metadata the configurator site reads stays equal to what the tool reports."""

from __future__ import annotations

import json

from pathlib import Path

import pytest

from nickelony_stanza import metadata
from nickelony_stanza.config import _KEYS, ConfigError, config_from_table
from nickelony_stanza.metadata import METADATA_PATH, REGENERATE_COMMAND, collect, render
from nickelony_stanza.rules import ALL_RULES


def test_the_stored_file_is_what_the_tool_reports() -> None:
    stored = json.loads(METADATA_PATH.read_text(encoding="utf-8"))
    assert stored == collect(), f"py/metadata.json is out of date. Regenerate it with `{REGENERATE_COMMAND}` in py/."


def test_the_text_is_deterministic() -> None:
    assert render() == render()
    assert json.loads(render()) == collect()


def test_the_facts_name_only_keys_and_rules_the_tool_has() -> None:
    metadata = collect()

    assert set(metadata["keys"]) == _KEYS
    assert set(metadata["options"]) <= _KEYS
    assert [rule["code"] for rule in metadata["rules"]] == sorted(rule.code for rule in ALL_RULES)


def test_a_key_that_checks_its_value_against_words_or_bounds_has_facts() -> None:
    facts = collect()["options"]

    for key in sorted(_KEYS - {"level"}):  # level is a picker, not an option
        for probe in ("zz-not-a-word", 10**9, ["zz-not-a-word"]):
            try:
                config_from_table({key: probe})
            except ConfigError as error:
                if any(marker in str(error) for marker in ("one of", "a number", "only:")):
                    assert key in facts, f"{key} checks its value but metadata.py gives no facts for it"


def test_the_keys_without_facts_are_the_ones_that_take_free_text() -> None:
    facts = collect()["options"]

    assert _KEYS - set(facts) == {
        "disable",
        "enable",
        "exclude",
        "guard-roots",
        "level",
        "named-argument-ignore",
        "receiver-roots",
        "report-only",
        "source-roots",
    }


def test_write_refuses_outside_a_checkout(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    target = tmp_path / "metadata.json"
    monkeypatch.setattr(metadata, "METADATA_PATH", target)

    assert metadata.main(["--write"]) == 2
    assert "needs a checkout" in capsys.readouterr().err
    assert not target.exists()
