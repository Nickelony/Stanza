"""Value returns, the names they share with a line and the rules that own their gaps."""

from __future__ import annotations

import sys

from pathlib import Path

import pytest

from nickelony_stanza import Options
from nickelony_stanza.cli import run
from nickelony_stanza.config import ConfigError, config_from_table
from nickelony_stanza.options import ReturnGaps
from tests.helpers import findings_with, fix_with, function_of, write_file

MODES = ("multiline-or-unrelated", "unrelated")

LINES = [
    ("audit()", "result", True),
    ("audit()", "None", True),
    ("result = load()", "result", False),
    ("result, *rest = load()", "rest", False),
    ("result: Item = load()", "Item", True),
    ("result: int", "result", True),
    ("result.x: int", "result", False),
    ("obj[result]: int", "result", False),
    ("check(result)", "result.value", False),
    ("result.normalize()", "result", False),
    ("result = load(); audit()", "result", False),
    ("audit(); log()", "result", True),
    ("check(other.result)", "result", True),
    ("other.result.normalize()", "self.result", True),
    ("import pkg.submodule", "pkg", False),
    ("from pkg import item as result", "result", False),
    ("check(result)", "other.result", True),
    ("self.audit()", "self.result", True),
    ("check(order.id)", "order.total", True),
    ("check(order.id)", "order.identifier", True),
    ("check(order.id)", "order.id", False),
    ("check(order)", "order.total", False),
    ("check(order.total)", "order", False),
    ("check(order.customer)", "order.customer.id", False),
    ("check(order.customer.id)", "order.customer", False),
    ("check(order.customer.id)", "order.customer.name", True),
    ("order.id = 4", "order.total", True),
    ("order.id = 4", "order.id", False),
    ("self.audit(self.result)", "self.result", False),
    ("self.audit(self.other)", "self.result", True),
    ("self.audit()", "self.audit", False),
    ("check(order.id, order)", "order.total", False),
    ("data[order.id] = 4", "order.id", False),
    ("data[order.id] = 4", "order.total", True),
    ("check(order.id)", "data[order.id]", False),
    ("check(order.id)", "data[order.total]", True),
    ("check(order.id)", "order.get().id", True),
    ("check(order.id)", "lambda: order.total", True),
    ("check(order.id)", "lambda order: order.id", True),
    ("check(order.id)", "lambda: order.id", False),
    ("check(order.id)", "[order.id for order in items]", True),
    ("self.result.normalize()", "self.result", False),
    ("use(lambda result: result)", "result", True),
    ("use(lambda: result)", "result", False),
    ("use([result for result in items])", "result", True),
    ("use(result)", "[result for result in items]", True),
    ("use(result)", "[x for x in result]", False),
    ("use(result)", "lambda result: result", True),
    ("use(result)", "lambda: result", False),
    ("check(result := load())", "result", False),
    ("use(result)", "(result := load())", True),
    ("audit()", "True", True),
]

CALLS = [
    ("result.refresh()\nresult.normalize()\nreturn (result)", True),
    ("await result.refresh()\nresult.normalize()\nreturn result", True),
    ("result.refresh()\nresult.normalize()\nreturn result.value", False),
    ("result.refresh()\nother.normalize()\nreturn result", False),
    ("result.refresh()\nresult.child.normalize()\nreturn result", False),
    ("result.refresh().save()\nresult.normalize()\nreturn result", False),
    ("result.refresh(\n    data\n)\nresult.normalize()\nreturn result", False),
    ("result = Item()\nresult.refresh()\nresult.normalize()\nreturn result", False),
    ("self.result.refresh()\nself.result.normalize()\nreturn self.result", False),
    ("result.refresh()\nresult.normalize()\nreturn", False),
]


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize(("statement", "value", "split"), LINES)
def test_a_lone_line_must_share_a_value_with_the_return(
    mode: ReturnGaps, statement: str, value: str, split: bool
) -> None:
    source = function_of(f"start()\n\n{statement}\nreturn {value}")
    expected = source.replace("    return", "\n    return") if split else source

    assert fix_with(source, "ZA3013") == source
    assert fix_with(source, "ZA3013", options=Options(return_gaps=mode)) == expected
    assert fix_with(expected, "ZA3013", options=Options(return_gaps=mode)) == expected


@pytest.mark.skipif(sys.version_info < (3, 12), reason="Type statements require Python 3.12.")
@pytest.mark.parametrize("mode", MODES)
def test_a_type_parameter_shadows_the_name_only_inside_the_alias(mode: ReturnGaps) -> None:
    options = Options(return_gaps=mode)
    captured = function_of("start()\n\ntype A = list[result]\nreturn result")
    shadowed = captured.replace("type A", "type A[result]")

    assert fix_with(captured, "ZA3013", options=options) == captured
    assert fix_with(shadowed, "ZA3013", options=options) == shadowed.replace("    return", "\n    return")


@pytest.mark.parametrize(("body", "tight"), CALLS)
def test_only_direct_calls_on_the_returned_name_stay_tight(body: str, tight: bool) -> None:
    source = "async " + function_of(body)
    apart = source.replace("    return", "\n    return")

    assert fix_with(source, "ZA3013", options=Options(return_gaps="multiline-or-unrelated")) == apart

    options = Options(return_gaps="unrelated")

    assert fix_with(source, "ZA3013", options=options) == (source if tight else apart)
    assert fix_with(apart, "ZA3013", options=options) == apart


@pytest.mark.parametrize("mode", MODES)
def test_other_jumps_and_bare_returns_keep_the_length_test(mode: ReturnGaps) -> None:
    for jump in ("return", "raise Error()", "break", "continue"):
        source = "while ready:\n    start()\n\n    audit()\n    " + jump + "\n"
        assert fix_with(source, "ZA3013", options=Options(return_gaps=mode)) == source


@pytest.mark.parametrize("mode", MODES)
@pytest.mark.parametrize("prefix", ["", '"""Read the result."""\n'])
def test_only_the_pair_keeper_overrides_an_unrelated_return(mode: ReturnGaps, prefix: str) -> None:
    options = Options(return_gaps=mode)
    tight = function_of(prefix + "audit()\nreturn result", "result")
    apart = tight.replace("    return", "\n    return")

    assert fix_with(tight, "ZA3013", options=options) == apart
    assert fix_with(apart, "ZA3013", options=options) == apart
    assert fix_with(tight, "ZA3013", "ZA3054", options=options) == tight
    assert fix_with(apart, "ZA3013", "ZA3054", options=options) == tight
    assert fix_with(tight, "ZA3013") == tight

    for body in ("audit(result)\nreturn result", "audit()\nreturn", "audit()\nraise Error()"):
        source = function_of(prefix + body, "result")
        assert fix_with(source, "ZA3013", options=options) == source


def test_a_silenced_pair_keeper_leaves_the_return_to_the_jump_rule() -> None:
    options = Options(return_gaps="unrelated")
    source = function_of("audit()\nreturn result  # noqa: ZA3054")

    assert fix_with(source, "ZA3013", "ZA3054", options=options) == source.replace("    return", "\n    return")

    silenced = source.replace("ZA3054", "ZA3013")
    assert fix_with(silenced, "ZA3013", options=options) == silenced

    commented = function_of("audit()  # audited\nreturn result")
    assert fix_with(commented, "ZA3013", "ZA3054", options=options) == commented.replace("    return", "\n    return")


def test_a_comment_leads_the_return_and_a_suppression_still_wins() -> None:
    source = function_of("start()\n\naudit()\n# done\nreturn result")
    options = Options(return_gaps="unrelated")

    assert fix_with(source, "ZA3013", options=options) == source.replace("    # done", "\n    # done")

    silenced = source.replace("return result", "return result  # noqa: ZA3013")
    assert fix_with(silenced, "ZA3013", options=options) == silenced


def test_a_checked_stanza_yields_only_when_the_jump_rule_asks_for_the_gap() -> None:
    options = Options(guard_roots=("check",), return_gaps="unrelated")

    for value, owner in (("other", "ZA3013"), ("item", "ZA3023")):
        source = function_of(f"start()\n\ncheck(item)\nreturn {value}")
        findings = findings_with(source, "ZA3023", "ZA3013", options=options)

        assert [finding.code for finding in findings] == [owner]


def test_an_invocation_run_still_owns_its_lower_edge() -> None:
    source = function_of("result.add(a)\nresult.add(b)\nreturn result")
    findings = findings_with(source, "ZA3004", "ZA3013", options=Options(return_gaps="unrelated"))

    assert [finding.code for finding in findings] == ["ZA3004"]


def test_the_return_reads_through_planned_joins_in_the_first_pass() -> None:
    options = Options(return_gaps="unrelated", receiver_roots=("result",))
    calls = function_of("result.refresh()\n\nresult.normalize()\nreturn result")

    assert fix_with(calls, "ZA3013", "ZA3064", options=options) == calls.replace("\n\n", "\n")

    initialized = function_of("result = Item()\n\nresult.normalize()\nreturn result")
    findings = findings_with(initialized, "ZA3013", "ZA3062", options=options)

    assert {finding.code for finding in findings} == {"ZA3062", "ZA3013"}


@pytest.mark.parametrize("bad", ["multiline_or_unrelated", "all", 1])
def test_invalid_return_gaps_are_rejected(bad: object) -> None:
    with pytest.raises(ConfigError, match="return-gaps"):
        config_from_table({"return-gaps": bad})


def test_the_cli_keeps_the_project_option_and_honors_disable(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    monkeypatch.chdir(tmp_path)
    write_file(tmp_path, "pyproject.toml", '[tool.stanza]\nlevel = "stanza"\nreturn-gaps = "multiline-or-unrelated"\n')

    source = function_of("start()\n\naudit()\nreturn result")
    path = write_file(tmp_path, "example.py", source)

    assert run(["check", "--disable", "ZA3013", str(path)]) == 0
    assert run(["check", str(path)]) == 1
    assert run(["fix", str(path)]) == 0
    assert path.read_text() == source.replace("    return", "\n    return")
    assert run(["check", str(path)]) == 0
