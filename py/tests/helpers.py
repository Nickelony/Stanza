"""Shared helpers: fixing text with chosen rules, formatting with Black and Ruff, and mutating a file's blank lines."""

from __future__ import annotations

import ast
import errno
import io
import os
import random
import subprocess
import sys
import tokenize

from collections.abc import Iterable, Iterator
from dataclasses import dataclass, replace
from functools import cache
from pathlib import Path
from typing import Any, Literal

import pytest

from nickelony_stanza import Config, Options, fix, lint
from nickelony_stanza.analysis.source import SourceFile
from nickelony_stanza.engine import Finding, apply_edits
from nickelony_stanza.rules import ALL_RULES, CALL_RULES

CORPUS = Path(__file__).parent / "corpus"
SCRIPTS = Path(sys.executable).parent
OPT_IN = [rule.code for rule in ALL_RULES if rule.level == "opt-in"]

# The levels, and the Stanza level with every opt-in rule in three ways:
# with the tight half of each pair, with the separating half of the clause and docstring pairs,
# and with both halves of every pair.
CONFIGS = {
    "minimal": Config.create("minimal"),
    "recommended": Config.create("recommended"),
    "stanza": Config.create("stanza"),
    "everything": Config.create("stanza", enable=[code for code in OPT_IN if code not in ("ZA3201", "ZA3801")]),
    "everything separating": Config.create("stanza", enable=OPT_IN),
    "everything both halves": Config.create("stanza", enable=[*OPT_IN, "ZA3111", "ZA3202", "ZA3905"]),
}

# The settings that change how the relationship rules group statements; a formatter owns none of those gaps,
# so the tests of how a fix settles run them on every corpus file and the formatter tests on one.
OPTION_VARIANTS = {
    "receiver roots": Options(receiver_roots=("*",)),
    "receiver paths": Options(receiver_roots=("*",), receiver_comparison="path", declaration_shapes="merge"),
    "named receivers": Options(receiver_roots=("db",), receiver_comparison="path", declaration_shapes="merge"),
}

SETTLING_CONFIGS = {
    **CONFIGS,

    **{
        f"everything {name}": replace(CONFIGS["everything"], options=options)
        for name, options in OPTION_VARIANTS.items()
    },
}


def without_call_rules(config: Config) -> Config:
    """Leaves the call rules out of a configuration, for a check that a formatter keeps every line as the fix wrote it."""
    return replace(config, rules=tuple(rule for rule in config.rules if rule not in CALL_RULES))


def with_the_formatter_last(config: Config) -> Config:
    """Gives a configuration the last word of the formatter, which swaps each rule the formatter undoes for its tight half."""
    return Config.create(
        config.level,
        enable=config.enable,
        disable=config.disable,
        options=config.options,
        report_only=config.report_only,
        last_word="formatter",
    )


def config_for(rules: Iterable[str], options: Options | None = None) -> Config:
    """Builds a configuration that enables exactly the given rules."""
    return Config.create("none", enable=list(rules), options=options)


def fix_with(text: str, *rules: str, options: Options | None = None) -> str:
    """Fixes a text with exactly the given rules."""
    return fix(text, config_for(rules, options)).text


def findings_with(text: str, *rules: str, options: Options | None = None) -> list[Finding]:
    """Lists the findings of exactly the given rules."""
    return lint(text, config_for(rules, options))


def function_of(body: str, parameters: str = "") -> str:
    """Wraps a body in a function, indenting each line that is not blank."""
    return f"def f({parameters}):\n" + "".join("    " + line + "\n" if line else "\n" for line in body.splitlines())


# A keeper and a body where the keeper joins the gap above the unit right above a jump, so the jump rule reads that join.
JUMP_KEEPERS = [
    ("ZA3060", "value = get()\n\nassert value is not None\nreturn value"),
    ("ZA3062", "value = Item()\n\nvalue.start()\nreturn value"),
    ("ZA3064", "db.first()\n\ndb.second()\nreturn db"),
    ("ZA3061", "value = get()\n\nnext_value = use(value)\nreturn next_value"),
]


def run_module(text: str) -> dict[str, Any]:
    """Runs a text as a module and returns its namespace, so a test can compare what a fix leaves the program doing."""
    namespace: dict[str, Any] = {"__name__": "generated"}
    exec(compile(text, "generated.py", "exec", dont_inherit=True), namespace)

    return namespace


def apply_each_finding(text: str, config: Config) -> list[str]:
    """Applies each finding of a text on its own, and returns the text each one writes."""
    source = SourceFile(text)
    return [apply_edits(source, [finding]) for finding in lint(text, config)]


def fix_in_steps(text: str, config: Config, mode: str, rounds: int = 4) -> str:
    """
    Applies findings one round at a time, then lints again, for at most `rounds` rounds.

    A round applies the first finding, the last one, the findings of the first code, or all of them.
    """
    for _ in range(rounds):
        findings = lint(text, config)
        if not findings:
            break

        if mode == "first":
            chosen = findings[:1]
        elif mode == "last":
            chosen = findings[-1:]
        elif mode == "code":
            chosen = [finding for finding in findings if finding.code == findings[0].code]
        else:
            chosen = findings

        text = apply_edits(SourceFile(text), chosen)

    return text


def write_file(directory: Path, name: str, text: str | bytes) -> Path:
    """Writes a text or bytes to a file of a directory byte for byte, so no newline translation changes it."""
    path = directory / name
    path.write_bytes(text if isinstance(text, bytes) else text.encode())

    return path


def deny_reading(monkeypatch: pytest.MonkeyPatch, kind: Literal["directory", "file"], name: str) -> None:
    """Makes the directories of a name unreadable to `os.scandir`, or its files to `Path.open`, as a permission error does."""
    if kind == "directory":
        scandir = os.scandir

        def deny_directory(path: str | os.PathLike[str]) -> Iterator[os.DirEntry[str]]:
            if Path(path).name == name:
                raise PermissionError(errno.EACCES, "Permission denied", str(path))

            return scandir(path)

        monkeypatch.setattr(os, "scandir", deny_directory)
        return

    open_file = Path.open

    def deny_file(self: Path, *args: Any, **kwargs: Any) -> Any:
        if self.name == name:
            raise PermissionError(errno.EACCES, "Permission denied", str(self))

        return open_file(self, *args, **kwargs)

    monkeypatch.setattr(Path, "open", deny_file)


@cache
def run_formatter(tool: str, text: str) -> str | None:
    """
    Formats a text with Black or Ruff, or returns None when the tool refuses it.

    The tools give one output for one input, so each formats a text once for the session, whichever preset reads it.
    """
    if tool == "black":
        command = [str(SCRIPTS / "black"), "-q", "--line-length", "88", "-"]
    else:
        command = [str(SCRIPTS / "ruff"), "format", "--isolated", "--line-length", "88", "-"]

    result = subprocess.run(command, input=text.encode(), capture_output=True, check=False)
    return result.stdout.decode() if result.returncode == 0 else None


def _same_node(before: object, after: object) -> bool:
    """Compares two nodes, letting a call of the second move a tail of positional arguments into leading keywords."""
    if isinstance(before, list) and isinstance(after, list):
        return len(before) == len(after) and all(
            _same_node(one, other) for one, other in zip(before, after, strict=True)
        )

    if not isinstance(before, ast.AST) or type(before) is not type(after):
        # `1 == True` and `1 == 1.0`, so a value compares by its type too, as `ast.dump` does.
        return type(before) is type(after) and before == after

    if isinstance(before, ast.Call) and isinstance(after, ast.Call):
        kept = len(after.args)
        moved = len(before.args) - kept
        named = after.keywords[: max(moved, 0)]
        if moved < 0 or len(after.keywords) != moved + len(before.keywords) or any(k.arg is None for k in named):
            return False

        values = [keyword.value for keyword in named]

        return _same_node(
            [before.func, *before.args, *before.keywords], [after.func, *after.args, *values, *after.keywords[moved:]]
        )

    return all(_same_node(getattr(before, name, None), getattr(after, name, None)) for name in before._fields)


def same_tree_ignoring_keyword_names(first: str, second: str, config: Config | None = None) -> bool:
    """
    Tells whether two texts parse to the same syntax tree, letting a call rule's inserted keyword names differ.

    Under a configuration that enables a call rule, a call of the second text may pass a tail of its positional
    arguments by name instead, which is the one change those rules make, and the check never asks which names it wrote.
    A test that needs the names right compiles and runs the fixed text, or compares the text it expects.
    """
    before, after = ast.parse(first), ast.parse(second)

    if config is None or not any(rule in CALL_RULES for rule in config.rules):
        return ast.dump(before) == ast.dump(after)

    return _same_node(before, after)


def corpus_files() -> list[Path]:
    """Lists the corpus files."""
    return sorted(CORPUS.glob("*.py"))


def _string_lines(text: str) -> set[int]:
    """Collects the lines inside a multi-line string token, which a mutation must not touch."""
    inside: set[int] = set()
    starts: list[int] = []

    fstring_start = getattr(tokenize, "FSTRING_START", -1)
    fstring_end = getattr(tokenize, "FSTRING_END", -1)

    for token in tokenize.generate_tokens(io.StringIO(text).readline):
        if token.type == tokenize.STRING:
            inside.update(range(token.start[0] + 1, token.end[0]))
        elif token.type == fstring_start:
            starts.append(token.start[0])
        elif token.type == fstring_end:
            inside.update(range(starts.pop() + 1, token.end[0]))

    return inside


def _logical_line_ends(text: str) -> list[int]:
    return [
        token.end[0] for token in tokenize.generate_tokens(io.StringIO(text).readline) if token.type == tokenize.NEWLINE
    ]


def drop_blank_lines(text: str, seed: int) -> str:
    """Drops about half of the blank lines outside strings."""
    generator = random.Random(seed)
    protected = _string_lines(text)
    lines = text.split("\n")

    return "\n".join(
        line
        for number, line in enumerate(lines, start=1)
        if line.strip() or number in protected or generator.random() < 0.5
    )


def add_blank_lines(text: str, seed: int) -> str:
    """Adds a blank line after about a fifth of the logical lines."""
    generator = random.Random(seed)
    ends = {number for number in _logical_line_ends(text) if generator.random() < 0.2}
    lines = text.split("\n")

    result: list[str] = []

    for number, line in enumerate(lines, start=1):
        result.append(line)

        if number in ends:
            result.append("")

    return "\n".join(result)


@dataclass(frozen=True)
class Case:
    """A text a rule fixes, or leaves alone when `after` is None."""

    id: str
    rules: tuple[str, ...]
    before: str
    after: str | None = None
    options: Options | None = None


def case(id: str, rule: str, before: str, after: str | None = None, options: Options | None = None) -> Case:
    """Builds a case of one rule."""
    return Case(id, (rule,), before, after, options)


def check_case(item: Case) -> None:
    """Checks that the rules write the text after, and that the text after is clean."""
    expected = item.before if item.after is None else item.after

    assert fix_with(item.before, *item.rules, options=item.options) == expected
    assert fix_with(expected, *item.rules, options=item.options) == expected
