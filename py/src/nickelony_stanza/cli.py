"""The `stanza-py` command: `check` reports what the rules ask for, `fix` writes it, `format` formats first."""

from __future__ import annotations

import argparse
import difflib
import sys

from collections.abc import Sequence
from dataclasses import dataclass, replace
from pathlib import Path
from typing import TextIO

from nickelony_stanza import __version__
from nickelony_stanza.analysis.document import Document, read_document
from nickelony_stanza.analysis.module_index import MAX_PROJECT_BYTES, MAX_PROJECT_FILES
from nickelony_stanza.analysis.projects import Projects
from nickelony_stanza.analysis.shapes import Reason
from nickelony_stanza.atomic_write import FileSnapshot, write_atomically
from nickelony_stanza.config import LAST_WORDS, Config, ConfigError, load_config
from nickelony_stanza.engine import FixError, fix, lint
from nickelony_stanza.formatter import FORMATTERS, Formatter, FormatterError, find_formatter
from nickelony_stanza.paths import collect_files
from nickelony_stanza.pipeline import run_pipeline
from nickelony_stanza.reset import reset_blank_lines
from nickelony_stanza.rules import ALL_RULES
from nickelony_stanza.rules.base import LEVELS

EXIT_CLEAN = 0
EXIT_FINDINGS = 1
EXIT_ERROR = 2


def _count(number: int, noun: str) -> str:
    return f"{number} {noun}" if number == 1 else f"{number} {noun}s"


def _split(values: Sequence[str]) -> list[str]:
    return [item.strip() for value in values for item in value.split(",") if item.strip()]


def _create_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        prog="stanza-py", description="Lay out Python code, edit region markers and name call arguments."
    )

    parser.add_argument("--version", action="version", version=f"stanza-py {__version__}")
    commands = parser.add_subparsers(dest="command", required=True)

    for name, help_text in (
        ("check", "Report findings of enabled rules. Exit with 1 for any unsilenced finding."),
        ("fix", "Apply the fixes of enabled rules except those set to report-only."),

        (
            "format",

            "Run the formatter and the fix until the text settles. "
            "With last-word stanza the fix runs last, and with formatter the formatter does.",
        ),
    ):
        command = commands.add_parser(name, help=help_text, description=help_text)

        command.add_argument("paths", nargs="*", default=["."], help="Files, directories, or - for standard input.")
        command.add_argument("--config", type=Path, help="A pyproject.toml with a [tool.stanza] table.")
        command.add_argument("--level", choices=list(LEVELS), help="The preset to start from.")

        command.add_argument(
            "--last-word",
            choices=list(LAST_WORDS),
            help="Who keeps the blank lines a formatter removes. The default is the last-word key, else stanza.",
        )

        command.add_argument(
            "--enable", action="append", default=[], metavar="RULES", help="Rules to add, by code or name."
        )

        command.add_argument(
            "--disable",
            action="append",
            default=[],
            metavar="RULES",
            help="Rules to remove, by code or name.",
        )

        command.add_argument(
            "--exclude",
            action="append",
            default=[],
            metavar="GLOB",
            help="Skip this glob and each comma-separated part. Repeat for more globs.",
        )

        command.add_argument(
            "--stdin-filename",
            metavar="PATH",
            help="The path of the file standard input holds, so the rules resolve its calls against its project.",
        )

        if name == "check":
            command.add_argument("--diff", action="store_true", help="Show the fix of each file as a diff.")

        if name == "format":
            command.add_argument(
                "--check", action="store_true", help="Write nothing. Exit with 1 when a file would change."
            )

            command.add_argument(
                "--reset",
                action="store_true",
                help="Drop blank lines, but keep one beside a comment-only line or between imports. Not with --check.",
            )

            command.add_argument(
                "--formatter",
                choices=list(FORMATTERS),
                help="The formatter to run first. The default is the formatter key, else auto.",
            )

    commands.add_parser("rules", help="List the rules with their levels.")

    return parser


def _load(args: argparse.Namespace) -> tuple[Config, Path]:
    """Loads the configuration of a run, and names the directory the formatter detection starts from."""
    config, pyproject = load_config(args.config, Path.cwd())

    config = config.override(args.level, _split(args.enable), _split(args.disable), args.last_word)

    # Keep a comma in a file name without dropping the protection of a comma-separated list.
    exclusions = dict.fromkeys([*args.exclude, *_split(args.exclude)])
    config = replace(config, exclude=(*config.exclude, *exclusions))

    if getattr(args, "formatter", None):
        config = replace(config, formatter=args.formatter)

    return config, _project_directory(pyproject, args.paths)


def _project_directory(pyproject: Path | None, paths: Sequence[str]) -> Path:
    """The directory of the Stanza configuration file, else the one that holds the first path."""
    if pyproject is not None:
        return pyproject.resolve().parent

    first = next((Path(path).resolve() for path in paths if path != "-"), Path.cwd())

    return first if first.is_dir() else first.parent


# The notes a run prints once when a project scan stopped at its caps or could not read a directory or a file,
# which leaves every call of the project unnamed.
_SCAN_NOTES = {
    Reason.SCAN_TOO_LARGE: (
        f"stanza-py: note: the project holds more than {MAX_PROJECT_FILES} files or {MAX_PROJECT_BYTES // 1_000_000} "
        "MB of source, so the call rules left every call alone; name the project directories with source-roots."
    ),
    Reason.SCAN_INCOMPLETE: (
        "stanza-py: note: the project scan could not read a directory or a source file, so the call rules left every "
        "call alone; make the project readable or name its directories with source-roots."
    ),
}


@dataclass(frozen=True)
class _Target:
    """A file a run reads, or standard input with no snapshot, and the path its calls resolve against."""

    label: str
    original: FileSnapshot | None
    source: Path | None


def _print_rules() -> int:
    for rule in ALL_RULES:
        print(f"{rule.code}  {rule.level:<11} {rule.name:<32} {rule.description}")

    return EXIT_CLEAN


def _check_document(target: _Target, document: Document, config: Config, projects: Projects, *, show_diff: bool) -> int:
    label, path = target.label, target.source
    findings = lint(document.text, config, path=path, projects=projects)

    for finding in findings:
        print(f"{label}:{finding.line}:{finding.column}: {finding.code} {finding.message} ({finding.rule.name})")

    if findings and show_diff:
        fixed = fix(document.text, config, path=path, projects=projects).text

        sys.stdout.writelines(
            difflib.unified_diff(document.text.splitlines(True), fixed.splitlines(True), f"a/{label}", f"b/{label}")
        )

    return len(findings)


def _report_only_lines(target: _Target, text: str, config: Config, projects: Projects) -> list[str]:
    """Lists the findings of the `report-only` rules that a text still has, written as `check` writes them."""
    if not config.report_only:
        return []

    findings = lint(text, config, path=target.source, projects=projects)

    return [
        f"{target.label}:{finding.line}:{finding.column}: {finding.code} {finding.message} ({finding.rule.name})"
        for finding in findings
        if finding.code in config.report_only
    ]


def _format_document(
    target: _Target,
    document: Document,
    config: Config,
    formatter: Formatter | None,
    projects: Projects,
    *,
    check: bool,
    reset: bool,
    reported: list[str],
    status: TextIO,
) -> tuple[bool, bool]:
    """Runs the formatter and the fix over a document, and tells whether it changed and whether it stayed unsettled."""
    label, original = target.label, target.original

    filename = label if original else str(target.source or "stdin.py")
    source = replace(document, text=reset_blank_lines(document.text)) if reset else document
    result = run_pipeline(source, config, formatter, filename, path=target.source, projects=projects)
    changed = result.text != document.text

    reported.extend(_report_only_lines(target, result.text, config, projects))

    if changed or original is None:
        data = document.encode(result.text)

        if check:
            if original is not None:
                print(f"would format {label}", file=status)
        elif original is None:
            sys.stdout.buffer.write(data)
            sys.stdout.buffer.flush()
        else:
            write_atomically(original, data)
            print(f"formatted {label}", file=status)

    if not result.is_settled:
        name = formatter.name if formatter else "the formatter"

        print(
            f"{label}: unsettled: {name} changes what the rules wrote. Run the command again. "
            "If this repeats, disable the rule or change the formatter setting it disagrees with.",

            file=sys.stderr,
        )

    return changed, not result.is_settled


def _fix_document(
    target: _Target, document: Document, config: Config, projects: Projects, reported: list[str], status: TextIO
) -> bool:
    """Fixes a document, writes the result to its file or to standard output, and tells whether it changed."""
    label, original = target.label, target.original

    result = fix(document.text, config, path=target.source, projects=projects)
    changed = result.text != document.text

    reported.extend(_report_only_lines(target, result.text, config, projects))

    if original is None:
        sys.stdout.buffer.write(document.encode(result.text))
        sys.stdout.buffer.flush()
    elif changed:
        write_atomically(original, document.encode(result.text))
        print(f"fixed {label}", file=status)

    return changed


def run(argv: Sequence[str] | None = None) -> int:
    """Runs the command line and returns its exit code."""
    args = _create_parser().parse_args(argv)
    if args.command == "rules":
        return _print_rules()

    if args.command == "format" and args.reset and args.check:
        print(
            "stanza-py: error: --reset cannot be combined with --check, "
            "as a check would have to reset a copy of each file. "
            "To enforce the reset, run 'stanza-py format --reset', then 'git diff --exit-code'.",

            file=sys.stderr,
        )

        return EXIT_ERROR

    # The directories the walk could not open, whose files the run does not handle.
    unreadable: list[OSError] = []

    try:
        config, project = _load(args)

        formatter = find_formatter(config.formatter, project) if args.command == "format" else None
        files = [Path(path) for path in collect_files([p for p in args.paths if p != "-"], config.exclude, unreadable)]
    except (ConfigError, FormatterError, FileNotFoundError) as error:
        print(f"stanza-py: error: {error}", file=sys.stderr)
        return EXIT_ERROR

    for failure in unreadable:
        print(f"{failure.filename}: error: {failure.strerror or failure}", file=sys.stderr)

    targets: list[Path | None] = list(files)
    status = sys.stderr if "-" in args.paths else sys.stdout

    if "-" in args.paths:
        targets.append(None)

    # One set of indexes serves every file of the run, so each module a file imports is parsed once.
    projects = Projects(config.options.source_roots)

    # What the run counts, and whether any file or directory failed.
    failed = bool(unreadable)
    findings = 0
    changed = 0
    unsettled = 0

    # The findings of the rules `report-only` lists, which no fix writes and no exit code counts.
    reported: list[str] = []

    for path in targets:
        label = str(path) if path is not None else args.stdin_filename or "<stdin>"

        try:
            if path is None:
                target = _Target(label, None, Path(args.stdin_filename) if args.stdin_filename else None)
                data = sys.stdin.buffer.read()
            else:
                original = FileSnapshot.read(path)
                target = _Target(label, original, path)
                data = original.data

            document = read_document(data)

            if args.command == "check":
                findings += _check_document(target, document, config, projects, show_diff=args.diff)
                continue

            if args.command == "format":
                is_changed, is_unsettled = _format_document(
                    target,
                    document,
                    config,
                    formatter,
                    projects,
                    check=args.check,
                    reset=args.reset,
                    reported=reported,
                    status=status,
                )

                changed += is_changed
                unsettled += is_unsettled

                continue

            changed += _fix_document(target, document, config, projects, reported, status)
        except (
            SyntaxError,
            OSError,
            FixError,
            FormatterError,
            ValueError,
            RecursionError,
        ) as error:
            print(f"{label}: error: {error}", file=sys.stderr)
            failed = True

    for reason, note in _SCAN_NOTES.items():
        if reason in projects.scan_gaps:
            print(note, file=sys.stderr)

    if reported:
        print("report-only: these findings are never fixed, and they do not change the exit code:", file=sys.stderr)

        for line in reported:
            print(f"  {line}", file=sys.stderr)

    if failed:
        return EXIT_ERROR

    if args.command == "check":
        print(f"{_count(findings, 'finding')} in {_count(len(targets), 'file')}.", file=sys.stderr)
        return EXIT_FINDINGS if findings else EXIT_CLEAN

    if args.command == "format":
        verb = "would change" if args.check else "formatted"
        print(f"{_count(changed, 'file')} {verb}, {unsettled} unsettled.", file=sys.stderr)

        return EXIT_FINDINGS if unsettled or (args.check and changed) else EXIT_CLEAN

    print(f"{_count(changed, 'file')} fixed.", file=sys.stderr)

    return EXIT_CLEAN


def main() -> None:
    """The entry point of the `stanza-py` script."""
    sys.exit(run())


__all__ = ["EXIT_CLEAN", "EXIT_ERROR", "EXIT_FINDINGS", "main", "run"]
