"""
A flake8 plugin that reports the same findings as `stanza-py check`, for editors that run flake8.

A flake8 worker process is one run: it builds its own indexes and keeps them for every file it checks,
so the disk snapshot lasts for the run. With a call rule enabled, text supplied by flake8 updates the index.

Pass `--stdin-display-name` with a file path to resolve calls from standard input against its project.
Otherwise flake8 names the text `stdin`, and the plugin looks for installed modules on `sys.path`.
That can include the working directory with `python -m flake8` and omit it with `flake8.exe`.

A project past the caps of the project scan, or with a directory or file the scan cannot read,
leaves every call unnamed, and the plugin reports no note of it, because flake8 shows findings alone.
"""

from __future__ import annotations

import ast

from collections.abc import Iterator
from functools import cache
from pathlib import Path
from typing import Any, cast

from nickelony_stanza import __version__
from nickelony_stanza.analysis.projects import Projects
from nickelony_stanza.config import DEFAULT_LEVEL, Config, ConfigError, load_config
from nickelony_stanza.engine import lint
from nickelony_stanza.paths import is_stub
from nickelony_stanza.rules.base import LEVELS, Level

# The names flake8 gives a text it reads from standard input.
_STDIN_NAMES = frozenset({"stdin", "-", ""})


@cache
def _load_default_config() -> Config:
    config, _ = load_config(None, Path.cwd())
    return config


@cache
def _worker_projects(roots: tuple[str, ...]) -> Projects:
    """The indexes of the worker process, which every file it checks shares."""
    return Projects(roots)


class StanzaChecker:
    """Reports the blank lines and the argument names the rules ask for, with the codes `ZA3001` to `ZA3999`."""

    name = "nickelony-stanza"
    version = __version__
    off_by_default = True

    level: Level | None = None

    def __init__(self, tree: ast.AST, lines: list[str], filename: str = "stdin") -> None:
        self._tree = tree
        self._lines = lines
        self._path = None if filename in _STDIN_NAMES else Path(filename)

    @classmethod
    def add_options(cls, option_manager: Any) -> None:
        """Adds `--stanza-level`, which replaces the level of `[tool.stanza]`."""
        option_manager.add_option(
            "--stanza-level",
            default=None,
            parse_from_config=True,
            choices=list(LEVELS),
            help=f"The Stanza preset to report. The default is the level of [tool.stanza], else {DEFAULT_LEVEL}.",
        )

    @classmethod
    def parse_options(cls, options: Any) -> None:
        """Checks the project once before flake8 starts its workers."""
        try:
            _load_default_config()
        except ConfigError as error:
            from flake8.exceptions import ExecutionError  # type: ignore[import-untyped]

            raise ExecutionError(f"stanza: {error}") from error

        cls.level = options.stanza_level

    def run(self) -> Iterator[tuple[int, int, str, type[StanzaChecker]]]:
        """Yields one flake8 result for each finding of the file."""
        if self._path is not None and is_stub(self._path):
            return

        config = _load_default_config().override(self.level, (), ())
        tree = cast("ast.Module", self._tree)
        projects = _worker_projects(config.options.source_roots)

        for finding in lint("".join(self._lines), config, tree=tree, path=self._path, projects=projects):
            yield finding.line, finding.column - 1, f"{finding.code} {finding.message}", type(self)
