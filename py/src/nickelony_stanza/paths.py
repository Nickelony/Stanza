"""Finds the Python files a run reads: the paths it is given, minus the directories and globs it skips."""

from __future__ import annotations

import os
import re
import sys
from collections.abc import Callable, Iterator, Sequence
from pathlib import Path, PurePosixPath

SKIPPED_DIRECTORIES = frozenset(
    {".git", ".hg", ".svn", ".venv", "venv", "__pycache__", "node_modules", ".tox", ".nox", ".mypy_cache"}
    | {".ruff_cache", ".pytest_cache", "build", "dist", ".eggs"}
)


def _translate_glob(pattern: str) -> re.Pattern[str]:
    parts: list[str] = []
    index = 0

    while index < len(pattern):
        if pattern.startswith("**/", index):
            parts.append("(?:.*/)?")
            index += 3
        elif pattern.startswith("**", index):
            parts.append(".*")
            index += 2
        elif pattern[index] == "*":
            parts.append("[^/]*")
            index += 1
        elif pattern[index] == "?":
            parts.append("[^/]")
            index += 1
        else:
            parts.append(re.escape(pattern[index]))
            index += 1

    return re.compile("".join(parts))


def _exclusion(patterns: Sequence[str]) -> Callable[[Path], bool]:
    """Compiles the globs once, into a test of whether one matches a path, a directory above it, or any part of it."""
    if not patterns:
        return lambda _: False

    working = Path.cwd().resolve()
    compiled: list[tuple[re.Pattern[str], bool]] = []

    for pattern in patterns:
        normalized = pattern.rstrip("/").removesuffix("/**")
        compiled.append((_translate_glob(normalized), "/" not in normalized))

    def matches(path: Path) -> bool:
        try:
            relative = PurePosixPath(path.resolve().relative_to(working).as_posix())
        except ValueError:
            relative = PurePosixPath(path.as_posix())

        candidates = [str(relative), *(str(parent) for parent in relative.parents if str(parent) != ".")]

        return any(
            any(regex.fullmatch(candidate) for candidate in candidates)
            or (any_part and any(regex.fullmatch(part) for part in relative.parts))
            for regex, any_part in compiled
        )

    return matches


def is_excluded(path: Path, patterns: Sequence[str]) -> bool:
    """Tells whether a glob matches a path from the working directory, or a directory above it."""
    return _exclusion(patterns)(path)


def is_skipped_directory(name: str) -> bool:
    """Tells whether a directory is one a scan skips."""
    return name in SKIPPED_DIRECTORIES or name.endswith(".egg-info")


def is_broad_directory(path: Path) -> bool:
    """Tells whether a directory is a filesystem or drive root or the home directory, too broad to read as a project."""
    directory = Path(os.path.normcase(os.path.abspath(path)))

    try:
        home = Path(os.path.normcase(os.path.abspath(Path.home())))
    except RuntimeError:
        home = None

    return directory == directory.parent or directory == home


def _raise(error: OSError) -> None:
    raise error


def _walk_python_files(root: Path, exclude: Sequence[str], errors: list[OSError] | None) -> list[Path]:
    """
    Lists the `.py` files of a tree, without reading a directory the scan skips or a glob excludes.

    A glob that matches a directory matches every path below it, so the walk prunes the directory and keeps the files
    it lists. A link inside an excluded directory goes with it, even one to a file the globs leave in.
    """
    excluded = _exclusion(exclude)
    found: list[Path] = []

    for directory, subdirectories, names in os.walk(root, onerror=_raise if errors is None else errors.append):
        subdirectories[:] = [
            name for name in subdirectories if not is_skipped_directory(name) and not excluded(Path(directory, name))
        ]

        found.extend(Path(directory, name) for name in names if name.endswith(".py"))

    return sorted(path for path in found if not excluded(path))


def collect_files(paths: Sequence[str], exclude: Sequence[str], errors: list[OSError] | None = None) -> Iterator[Path]:
    """
    Lists the Python files the paths name: a file as given, a directory by its `.py` files.

    A directory the walk cannot open adds its error to `errors` and the walk goes on; without that list it raises.
    """
    for argument in paths:
        path = Path(argument)

        if path.is_dir():
            yield from _walk_python_files(path, exclude, errors)
        elif path.suffix == ".pyi":
            print(f"{path}: skipped, because stub files are out of scope", file=sys.stderr)
        elif path.exists():
            if not is_excluded(path, exclude):
                yield path
        else:
            raise FileNotFoundError(argument)
