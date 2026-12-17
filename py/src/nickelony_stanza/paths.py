"""Finds the Python files a run reads: the paths it is given, minus the directories and globs it skips."""

from __future__ import annotations

import os
import re
import stat
import sys

from collections.abc import Callable, Iterator, Sequence
from pathlib import Path, PurePosixPath

SKIPPED_DIRECTORIES = frozenset(
    {".git", ".hg", ".svn", ".venv", "venv", "__pycache__", "node_modules", ".tox", ".nox", ".mypy_cache"}
    | {".ruff_cache", ".pytest_cache", "build", "dist", ".eggs"}
)


def _translate_glob(pattern: str, flags: int = 0) -> re.Pattern[str]:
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

    return re.compile("".join(parts), flags)


def _exclusion(patterns: Sequence[str]) -> Callable[[Path], bool]:
    """Compiles the globs once, into a test of whether one matches a path, a directory above it, or any part of it."""
    if not patterns:
        return lambda _: False

    working = Path.cwd().resolve()
    compiled: list[tuple[re.Pattern[str], bool]] = []
    anchored: list[re.Pattern[str]] = []
    flags = re.IGNORECASE if os.name == "nt" else 0

    for pattern in patterns:
        pattern = pattern.replace(os.sep, "/")

        if pattern.startswith(("./", "../")) or Path(pattern).is_absolute():
            absolute = Path(os.path.normpath(working / pattern))
            anchored.append(_translate_glob(absolute.as_posix().removesuffix("/**"), flags))

            if (written := Path(pattern)).is_absolute() and "\0" not in pattern:
                prefix = next((p for p in (written, *written.parents) if not re.search("[*?]", str(p))), written)
                real = Path(os.path.realpath(prefix))

                if real != prefix and not re.search("[*?]", str(real)):
                    resolved = Path(os.path.normpath(real / written.relative_to(prefix)))
                    anchored.append(_translate_glob(resolved.as_posix().removesuffix("/**"), flags))
        else:
            normalized = pattern.rstrip("/").removesuffix("/**")
            compiled.append((_translate_glob(normalized), "/" not in normalized))

    def matches_name(relative: PurePosixPath) -> bool:
        if anchored:
            absolute = Path(os.path.normpath(working / relative))
            if any(regex.fullmatch(name.as_posix()) for name in (absolute, *absolute.parents) for regex in anchored):
                return True

        # The working directory has no name relative to itself. Its printed dot would match a hidden file glob.
        if not relative.parts:
            return False

        candidates = [str(relative), *(str(parent) for parent in relative.parents if str(parent) != ".")]

        return any(
            any(regex.fullmatch(candidate) for candidate in candidates)
            or (any_part and any(regex.fullmatch(part) for part in relative.parts))
            for regex, any_part in compiled
        )

    def matches(path: Path) -> bool:
        # On POSIX a parent step after a link takes the parent of its target.
        # Collapse parent steps only in the name tested against globs, keeping external paths as given.
        target = path.resolve()

        if ".." in path.parts:
            absolute = Path(os.path.normpath(working / path))

            if absolute.is_relative_to(working):
                path = absolute if path.is_absolute() else absolute.relative_to(working)

        try:
            resolved = PurePosixPath(target.relative_to(working).as_posix())
        except ValueError:
            resolved = PurePosixPath(path.as_posix())

        if matches_name(resolved):
            return True

        # A link can be excluded by its own name even when its target is kept.
        if path.is_absolute() and path.is_relative_to(working):
            path = path.relative_to(working)

        name = PurePosixPath(path.as_posix())
        return name != resolved and matches_name(name)

    return matches


def is_excluded(path: Path, patterns: Sequence[str]) -> bool:
    """Tells whether a glob matches a path from the working directory, or a directory above it."""
    return _exclusion(patterns)(path)


def is_skipped_directory(name: str) -> bool:
    """Tells whether a directory is one a scan skips."""
    return name in SKIPPED_DIRECTORIES or name.endswith(".egg-info")


def is_junction(path: Path) -> bool:
    """Checks the Windows mount point tag, which also works before Python 3.12."""
    return sys.platform == "win32" and path.lstat().st_reparse_tag == stat.IO_REPARSE_TAG_MOUNT_POINT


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
    if excluded(root):
        return []

    found: list[Path] = []
    onerror = _raise if errors is None else errors.append

    def descend(child: Path) -> bool:
        try:
            return not is_junction(child) and not excluded(child)
        except OSError as error:
            onerror(error)
            return False

    for directory, subdirectories, names in os.walk(root, onerror=onerror):
        subdirectories[:] = [
            name for name in subdirectories if not is_skipped_directory(name) and descend(Path(directory, name))
        ]

        found.extend(Path(directory, name) for name in names if name.endswith(".py"))

    return sorted(path for path in found if not excluded(path))


def is_stub(path: Path) -> bool:
    return os.path.normcase(path.suffix) == ".pyi"


def collect_files(paths: Sequence[str], exclude: Sequence[str], errors: list[OSError] | None = None) -> Iterator[Path]:
    """
    Lists the Python files the paths name: a file as given, a directory by its `.py` files.

    A directory the walk cannot open adds its error to `errors` and the walk goes on; without that list it raises.
    """
    for argument in paths:
        path = Path(argument)

        if path.is_dir():
            yield from _walk_python_files(path, exclude, errors)
        elif not path.exists():
            raise FileNotFoundError(argument)
        elif is_stub(path):
            print(f"{path}: skipped, because stub files are out of scope", file=sys.stderr)
        elif not is_excluded(path, exclude):
            yield path
