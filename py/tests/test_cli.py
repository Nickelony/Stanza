"""The command line, the configuration, the silencing comments and the flake8 plugin."""

from __future__ import annotations

import ast
import io
import os
import subprocess
import sys

from collections.abc import Iterator
from pathlib import Path

import pytest

from nickelony_stanza import Config, ConfigError, Options, fix, flake8_plugin, lint
from nickelony_stanza.analysis import module_index
from nickelony_stanza.cli import run
from nickelony_stanza.config import config_from_table, load_config
from nickelony_stanza.paths import collect_files
from tests.helpers import SCRIPTS, deny_reading, write_file

BEFORE = "import os\nrun()\n"
AFTER = "import os\n\nrun()\n"
WINDOWS_GLOBS = [".\\gen\\", "gen\\"] if sys.platform == "win32" else []


def test_check_exits_with_one_when_a_file_has_findings(tmp_path: Path, capsys: pytest.CaptureFixture[str]) -> None:
    path = write_file(tmp_path, "a.py", BEFORE)

    assert run(["check", "--level", "recommended", str(path)]) == 1
    assert "ZA3019" in capsys.readouterr().out
    assert path.read_text() == BEFORE


def test_check_exits_with_zero_when_the_files_are_clean(tmp_path: Path) -> None:
    path = write_file(tmp_path, "a.py", AFTER)
    assert run(["check", str(path)]) == 0


def test_check_shows_a_diff(tmp_path: Path, capsys: pytest.CaptureFixture[str]) -> None:
    path = write_file(tmp_path, "a.py", BEFORE)

    run(["check", "--diff", str(path)])

    assert "+\n" in capsys.readouterr().out


def test_fix_writes_the_file_and_a_second_run_changes_nothing(tmp_path: Path) -> None:
    path = write_file(tmp_path, "a.py", BEFORE)

    assert run(["fix", str(path)]) == 0
    assert path.read_text() == AFTER

    stamp = path.stat().st_mtime_ns

    assert run(["fix", str(path)]) == 0
    assert path.stat().st_mtime_ns == stamp


@pytest.mark.parametrize(("command", "verb"), [(["fix"], "fixed"), (["format", "--formatter", "none"], "formatted")])
@pytest.mark.parametrize("stdin_first", [False, True])
def test_mixed_writes_reserve_stdout_for_the_program(
    tmp_path: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsysbinary: pytest.CaptureFixture[bytes],
    command: list[str],
    verb: str,
    stdin_first: bool,
) -> None:
    path = write_file(tmp_path, "a.py", BEFORE)
    paths = ["-", str(path)] if stdin_first else [str(path), "-"]
    data = b"# coding: latin-1\r\nimport os\r\nname = 'caf\xe9'\r\n"

    monkeypatch.setattr(sys, "stdin", io.TextIOWrapper(io.BytesIO(data)))

    assert run([*command, "--level", "recommended", *paths]) == 0

    captured = capsysbinary.readouterr()

    assert captured.out == data.replace(b"os\r\n", b"os\r\n\r\n")
    assert f"{verb} {path}".encode() in captured.err
    assert path.read_bytes() == AFTER.encode()


def test_fix_keeps_the_encoding_the_bom_and_the_line_endings(tmp_path: Path) -> None:
    latin = write_file(
        tmp_path,
        "latin.py",
        "# -*- coding: latin-1 -*-\nimport os\nname = 'caf\xe9'\n".encode("latin-1"),
    )

    bom = write_file(tmp_path, "bom.py", b"\xef\xbb\xbf" + BEFORE.encode())
    crlf = write_file(tmp_path, "crlf.py", BEFORE.replace("\n", "\r\n"))

    assert run(["fix", str(tmp_path)]) == 0
    assert latin.read_bytes().decode("latin-1").endswith("import os\n\nname = 'caf\xe9'\n")
    assert bom.read_bytes() == b"\xef\xbb\xbf" + AFTER.encode()
    assert crlf.read_bytes() == AFTER.replace("\n", "\r\n").encode()


def test_a_syntax_error_exits_with_two_and_the_other_files_are_still_fixed(
    tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    write_file(tmp_path, "bad.py", "def (:\n")
    good = write_file(tmp_path, "good.py", BEFORE)

    assert run(["fix", str(tmp_path)]) == 2
    assert "bad.py" in capsys.readouterr().err
    assert good.read_text() == AFTER


def test_a_missing_path_exits_with_two(tmp_path: Path) -> None:
    assert run(["check", str(tmp_path / "missing.py")]) == 2


def test_a_directory_scan_skips_stubs_and_the_usual_directories(tmp_path: Path) -> None:
    write_file(tmp_path, "stub.pyi", BEFORE)
    (tmp_path / ".venv").mkdir()

    skipped = write_file(tmp_path / ".venv", "lib.py", BEFORE)
    kept = write_file(tmp_path, "kept.py", BEFORE)

    assert run(["fix", str(tmp_path)]) == 0
    assert (tmp_path / "stub.pyi").read_text() == BEFORE
    assert skipped.read_text() == BEFORE
    assert kept.read_text() == AFTER


def test_a_directory_walk_skips_linked_directories_but_accepts_named_paths(tmp_path: Path) -> None:
    root = tmp_path / "inputs"
    sibling = tmp_path / "sibling"

    root.mkdir()
    sibling.mkdir()

    local = write_file(root, "local.py", BEFORE)
    outside = write_file(sibling, "outside.py", BEFORE)
    linked = root / "linked"

    for link, target in ((linked, sibling), (root / "loop", root)):
        if sys.platform == "win32":
            subprocess.run(["cmd", "/c", "mklink", "/J", str(link), str(target)], check=True)
        else:
            link.symlink_to(target, target_is_directory=True)

    assert list(collect_files([str(root)], ())) == [local]
    assert run(["fix", str(root)]) == 0
    assert local.read_text() == AFTER
    assert outside.read_text() == BEFORE

    named = linked / outside.name

    assert list(collect_files([str(linked)], ())) == [named]
    assert run(["fix", str(named)]) == 0
    assert outside.read_text() == AFTER


def test_exclude_skips_the_paths_a_glob_names(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    (tmp_path / "gen").mkdir()

    generated = write_file(tmp_path / "gen", "a.py", BEFORE)
    handwritten = write_file(tmp_path, "b.py", BEFORE)

    monkeypatch.chdir(tmp_path)

    assert run(["fix", ".", "--exclude", "gen/**"]) == 0
    assert generated.read_text() == BEFORE
    assert handwritten.read_text() == AFTER


@pytest.mark.parametrize("config", [True, False])
@pytest.mark.parametrize(
    "pattern",
    ["./gen", "./gen/**", "./gen/a.py", "../gen", "../gen/a.py", "ABS/gen", "ABS/gen/a.py", "gen/**", *WINDOWS_GLOBS],
)
def test_exclusions_respect_the_start_of_a_path(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, pattern: str, config: bool
) -> None:
    working = tmp_path / "client" if pattern.startswith("../") else tmp_path
    nested = working / "src" / "gen"

    nested.mkdir(parents=True)
    (tmp_path / "gen").mkdir()

    monkeypatch.chdir(working)

    protected = write_file(tmp_path / "gen", "a.py", BEFORE)
    other = write_file(nested, "a.py", BEFORE)
    glob = pattern.replace("ABS/", str(tmp_path) + os.sep)

    if config:
        write_file(working, "pyproject.toml", f"[tool.stanza]\nexclude = ['{glob}']\n")

    options = [] if config else ["--exclude", glob]

    assert run(["fix", ".", str(protected), *options]) == 0
    assert protected.read_text() == BEFORE
    assert other.read_text() == (BEFORE if pattern.startswith("gen") else AFTER)


@pytest.mark.parametrize("suffix", ["gen", "gen/**/*.py", "g?n/*.py", "g?n/../gen"])
def test_an_absolute_exclusion_follows_the_project_link(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, suffix: str
) -> None:
    project = tmp_path / "project"
    alias = tmp_path / "linked"

    (project / "gen").mkdir(parents=True)
    (project / "src" / "gen").mkdir(parents=True)

    try:
        alias.symlink_to(project, target_is_directory=True)
    except OSError:
        pytest.skip("this machine cannot make a symbolic link")

    monkeypatch.chdir(alias)

    protected = write_file(project / "gen", "a.py", BEFORE)
    other = write_file(project / "src" / "gen", "a.py", BEFORE)

    assert run(["fix", ".", "--exclude", str(alias / suffix)]) == 0
    assert protected.read_text() == BEFORE
    assert other.read_text() == AFTER


@pytest.mark.skipif(sys.platform == "win32", reason="Unix follows a link before a parent step")
@pytest.mark.parametrize("suffix", ["gen", "gen/**/*.py", "g?n/*.py", "g?n/../gen"])
def test_an_absolute_exclusion_keeps_the_written_path_and_the_parent_of_a_link_target(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, suffix: str
) -> None:
    project = tmp_path / "project"
    alias = tmp_path / "linked-src"

    for directory in (project / "gen", project / "src" / "gen", tmp_path / "gen"):
        directory.mkdir(parents=True)
        write_file(directory, "a.py", BEFORE)

    alias.symlink_to(project / "src", target_is_directory=True)
    monkeypatch.chdir(project)

    pattern = str(alias / ".." / suffix)

    assert list(collect_files([".", "../gen"], [pattern])) == [Path("src/gen/a.py")]


@pytest.mark.skipif(sys.platform != "win32", reason="Windows paths ignore case")
def test_an_anchored_exclusion_ignores_case_on_windows(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    monkeypatch.chdir(tmp_path)
    (tmp_path / "gen").mkdir()

    write_file(tmp_path / "gen", "a.py", BEFORE)

    assert not list(collect_files(["."], [str(tmp_path / "gen").lower()]))
    assert not list(collect_files(["."], [str(tmp_path / "gen" / "*.py").upper()]))
    assert not list(collect_files(["."], ["./GEN/*.PY"]))
    assert list(collect_files(["."], ["GEN"])) == [Path("gen/a.py")]


def test_exclude_never_opens_a_directory_whose_whole_tree_it_skips(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    for name in (
        "excluded/a.py",
        "excluded/deep/b.py",
        "src/gen/c.py",
        "src/keep.py",
        "src/vendor/lib/f.py",
        "part/x/d.py",
        "part/x/e.py",
    ):
        (tmp_path / name).parent.mkdir(parents=True, exist_ok=True)
        write_file(tmp_path, name, BEFORE)

    monkeypatch.chdir(tmp_path)

    opened: list[str] = []
    scandir = os.scandir

    def record(path: str) -> Iterator[os.DirEntry[str]]:
        opened.append(Path(path).as_posix())
        return scandir(path)

    monkeypatch.setattr(os, "scandir", record)

    files = list(collect_files([".", "excluded"], ["excluded/**", "**/gen/**", "vendor", "part/*/d.py"]))

    assert [path.as_posix() for path in files] == ["part/x/e.py", "src/keep.py"]
    assert sorted(opened) == [".", "part", "part/x", "src"]


def test_standard_input_is_fixed_to_standard_output(monkeypatch: pytest.MonkeyPatch) -> None:
    result = subprocess.run(
        [str(SCRIPTS / "stanza-py"), "fix", "-"], input=BEFORE.encode(), capture_output=True, check=False
    )

    assert result.returncode == 0
    assert result.stdout.decode() == AFTER
    assert "1 file fixed." in result.stderr.decode()


def test_the_rules_command_lists_every_rule(capsys: pytest.CaptureFixture[str]) -> None:
    assert run(["rules"]) == 0
    assert "ZA3054" in capsys.readouterr().out


def test_the_rules_command_names_the_opt_in_level(capsys: pytest.CaptureFixture[str]) -> None:
    assert run(["rules"]) == 0
    assert "ZA3112  opt-in" in capsys.readouterr().out


def test_an_opt_in_rule_is_enabled_by_name_only(tmp_path: Path) -> None:
    path = write_file(tmp_path, "a.py", "match v:\n    case 1:\n        a()\n\n    case 2:\n        b()\n")

    assert run(["check", "--level", "stanza", str(path)]) == 0
    assert run(["check", "--level", "stanza", "--enable", "keep-multi-line-cases-together", str(path)]) == 1
    assert run(["fix", "--enable", "ZA3112", str(path)]) == 0
    assert path.read_text(encoding="utf-8") == "match v:\n    case 1:\n        a()\n    case 2:\n        b()\n"


def test_the_module_runs_as_a_script(tmp_path: Path) -> None:
    path = write_file(tmp_path, "a.py", AFTER)
    assert subprocess.run([sys.executable, "-m", "nickelony_stanza", "check", str(path)], check=False).returncode == 0


def test_the_level_enable_and_disable_choose_the_rules(tmp_path: Path) -> None:
    path = write_file(tmp_path, "a.py", BEFORE)

    assert run(["check", "--level", "minimal", str(path)]) == 0
    assert run(["check", "--level", "minimal", "--enable", "separate-import-section", str(path)]) == 1
    assert run(["check", "--level", "stanza", "--disable", "ZA3019", str(path)]) == 0


def test_the_configuration_comes_from_pyproject(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    write_file(tmp_path, "pyproject.toml", '[tool.stanza]\nlevel = "minimal"\nenable = ["ZA3019"]\n')
    path = write_file(tmp_path, "a.py", BEFORE)
    monkeypatch.chdir(tmp_path)

    assert run(["check", str(path)]) == 1


def test_the_command_line_adds_to_the_rules_of_the_configuration(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    write_file(tmp_path, "pyproject.toml", '[tool.stanza]\nlevel = "minimal"\n')
    path = write_file(tmp_path, "a.py", "x = 1\nrun()\n# note\nlog(x)\n")
    monkeypatch.chdir(tmp_path)

    assert run(["check", str(path)]) == 0
    assert run(["check", str(path), "--enable", "ZA3016"]) == 1
    assert run(["check", str(path), "--enable", "ZA3016", "--disable", "ZA3016"]) == 0


def test_a_rule_the_configuration_disables_stays_off(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    write_file(tmp_path, "pyproject.toml", '[tool.stanza]\nlevel = "stanza"\ndisable = ["ZA3016"]\n')
    path = write_file(tmp_path, "a.py", "x = 1\nrun()\n# note\nlog(x)\n")
    monkeypatch.chdir(tmp_path)

    assert run(["check", str(path)]) == 0
    assert run(["check", str(path), "--enable", "ZA3016"]) == 0


@pytest.mark.parametrize("target", ["shared.toml", "pyproject.toml"])
def test_fix_refuses_a_broken_configuration_link(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str], target: str
) -> None:
    monkeypatch.chdir(tmp_path)
    path = write_file(tmp_path, "a.py", BEFORE)

    try:
        (tmp_path / "pyproject.toml").symlink_to(target)
    except OSError as error:
        pytest.skip(f"Cannot make a symbolic link: {error}")

    assert run(["fix", "a.py"]) == 2
    assert "pyproject.toml" in capsys.readouterr().err
    assert path.read_text() == BEFORE


def test_a_bad_configuration_exits_with_two(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    write_file(tmp_path, "pyproject.toml", '[tool.stanza]\nlevle = "stanza"\n')
    path = write_file(tmp_path, "a.py", BEFORE)
    monkeypatch.chdir(tmp_path)

    assert run(["check", str(path)]) == 2


def test_the_table_reads_every_key(tmp_path: Path) -> None:
    (tmp_path / "src").mkdir()

    config = config_from_table(
        {
            "level": "none",
            "enable": ["ZA3005"],
            "assertion-roots": ["verify"],
            "guard-roots": ["check"],
            "receiver-roots": ["*.db"],
            "declaration-shapes": "merge",
            "subscription-roots": ["listen"],
            "max-loose-run-size": 5,
            "exclude": ["gen/**"],
            "formatter": "black",
            "named-argument-min-arguments": 3,
            "named-argument-match": "require",
            "named-argument-literals": "bool",
            "named-argument-sources": ["project"],
            "named-argument-methods": "private",
            "named-argument-ignore": ["log.*"],
            "source-roots": ["src"],
        },

        tmp_path,
    )

    assert [rule.code for rule in config.rules] == ["ZA3005"]

    assert config.options == Options(
        ("verify",),
        ("check",),
        ("listen",),
        5,
        receiver_roots=("*.db",),
        declaration_shapes="merge",
        named_argument_min_arguments=3,
        named_argument_match="require",
        named_argument_literals="bool",
        named_argument_sources=("project",),
        named_argument_methods="private",
        named_argument_ignore=("log.*",),
        source_roots=(str((tmp_path / "src").resolve()),),
    )

    assert config.exclude == ("gen/**",)
    assert config.formatter == "black"


@pytest.mark.parametrize(
    "table",

    [
        {"level": "loud"},
        {"enable": ["ZA9999"]},
        {"enable": "ZA3001"},
        {"match-cases": True},
        {"split-declaration-kinds": True},
        {"subscription-roots": "connect"},
        {"receiver-roots": "db"},
        {"receiver-roots": [""]},
        {"receiver-roots": ["db", "  "]},
        {"receiver-comparison": "owner"},
        {"declaration-shapes": "unpack"},
        {"max-loose-run-size": -1},
        {"max-loose-run-size": 1001},
        {"max-loose-run-size": "3"},
        {"max-loose-run-size": True},
        {"level": 1},
        {"formatter": "prettier"},
        {"named-argument-min-arguments": -1},
        {"named-argument-min-arguments": 1001},
        {"named-argument-min-arguments": "4"},
        {"named-argument-min-arguments": True},
        {"named-argument-match": "always"},
        {"named-argument-literals": "all"},
        {"named-argument-literals": True},
        {"named-argument-sources": ["web"]},
        {"named-argument-sources": "project"},
        {"named-argument-methods": "public"},
        {"named-argument-ignore": "log.*"},
        {"source-roots": "src"},
        {"source-roots": [Path.cwd().anchor]},
        {"source-roots": [str(Path.home())]},
        {"source-roots": ["no-such-directory"]},
        {"source-roots": ["~"]},
        {"source-roots": ["pyproject.toml"]},
        {"formatter": 1},
        {"unknown": 1},
    ],
)
def test_the_table_refuses_what_it_cannot_read(table: dict[str, object]) -> None:
    with pytest.raises(ConfigError):
        config_from_table(table)


@pytest.mark.parametrize(
    ("text", "silenced"),

    [
        ("a = 1\nb = 2\nrun()  # noqa\n", True),
        ("a = 1\nb = 2\nrun()  # noqa: ZA3002\n", True),
        ("a = 1\nb = 2\nrun()  # noqa: ZA3\n", True),
        ("a = 1\nb = 2\nrun()  # NOQA: E501, ZA3002\n", True),
        ("a = 1\nb = 2\nrun()  # noqa: E501\n", False),
        ("a = 1\nb = 2\nrun()  # noqa: ZA3005\n", False),
        ("# flake8: noqa\na = 1\nb = 2\nrun()\n", True),
        ("# ruff: noqa: ZA3002\n\na = 1\nb = 2\nrun()\n", True),
        ("# ruff: noqa: ZA3005\n\na = 1\nb = 2\nrun()\n", False),
        ('a = 1\nb = 2\nrun("# noqa")\n', False),
    ],
)
def test_noqa_comments_silence_a_finding(text: str, silenced: bool) -> None:
    config = Config.create("recommended", enable=["ZA3001", "ZA3002"])
    codes = [finding.code for finding in lint(text, config)]

    assert ("ZA3002" not in codes) is silenced
    assert (fix(text, config).text == text) is silenced


def test_a_silenced_gap_is_not_handed_to_another_rule() -> None:
    text = "x = 1\ny = 2\nif z:  # noqa: ZA3001\n    pass\n"
    config = Config.create("recommended", enable=["ZA3001", "ZA3002"])

    assert lint(text, config) == []
    assert fix(text, config).text == text


def _flake8(path: Path, *options: str) -> subprocess.CompletedProcess[bytes]:
    return subprocess.run(
        [str(SCRIPTS / "flake8"), *options, str(path)], capture_output=True, check=False, cwd=path.parent
    )


@pytest.mark.parametrize("options", [(), ("--select", "ZA3")])
def test_flake8_leaves_stanza_off_until_enabled(tmp_path: Path, options: tuple[str, ...]) -> None:
    path = write_file(tmp_path, "a.py", "import os\nprint(os.getcwd())\n")
    result = _flake8(path, "--isolated", *options)

    assert result.returncode == 0
    assert result.stdout == b""


def test_flake8_reports_stanza_findings_alongside_its_own(tmp_path: Path) -> None:
    path = write_file(tmp_path, "a.py", BEFORE)
    default = _flake8(path, "--isolated")
    enabled = _flake8(path, "--isolated", "--enable-extensions=ZA3")

    assert default.returncode == enabled.returncode == 1
    assert b"F401" in default.stdout
    assert b"ZA3" not in default.stdout
    assert b"F401" in enabled.stdout
    assert b"ZA3019 Add a blank line" in enabled.stdout


@pytest.mark.parametrize(
    ("project", "message"),
    [(b"[tool.stanza]\nlevel = 'wat'", b"Unknown level 'wat'"), (b"\xff", b"Cannot read"), (b"[[bad", b"Cannot read")],
)
def test_flake8_reports_a_bad_project_once_only_when_enabled(tmp_path: Path, project: bytes, message: bytes) -> None:
    write_file(tmp_path, "pyproject.toml", project)

    first = write_file(tmp_path, "a.py", AFTER)
    second = write_file(tmp_path, "b.py", AFTER)

    default = _flake8(first, "--isolated", str(second))
    enabled = _flake8(first, "--isolated", "--enable-extensions=ZA3", str(second))

    assert default.returncode == 1
    assert default.stdout.count(b"F401") == 2
    assert b"stanza:" not in default.stdout
    assert default.stderr == b""
    assert enabled.returncode == 1
    assert enabled.stdout.count(b"stanza: " + message) == 1
    assert enabled.stderr == b""


def test_flake8_reads_the_extension_and_level_from_configuration(tmp_path: Path) -> None:
    write_file(tmp_path, "pyproject.toml", '[tool.stanza]\nlevel = "none"\n')
    write_file(tmp_path, ".flake8", "[flake8]\nenable-extensions = ZA3\nstanza-level = recommended\n")

    path = write_file(tmp_path, "a.py", "import os\nprint(os.getcwd())\n")
    configured = _flake8(path)
    overridden = _flake8(path, "--stanza-level", "none")

    assert configured.returncode == 1
    assert b"ZA3019 Add a blank line" in configured.stdout
    assert overridden.returncode == 0


def test_the_source_roots_are_read_from_the_directory_of_the_configuration_file(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    project, elsewhere = tmp_path / "project", tmp_path / "elsewhere"
    (project / "src").mkdir(parents=True)
    (elsewhere / "lib").mkdir(parents=True)
    monkeypatch.chdir(elsewhere)

    pyproject = write_file(project, "pyproject.toml", '[tool.stanza]\nsource-roots = ["src", "."]\n')
    config, _ = load_config(pyproject, Path.cwd())

    assert config.options.source_roots == (str((project / "src").resolve()), str(project.resolve()))

    # A root is judged from the directory of the configuration file, even where the working directory holds one.
    write_file(project, "pyproject.toml", '[tool.stanza]\nsource-roots = ["lib"]\n')

    with pytest.raises(ConfigError, match="which is not a directory"):
        load_config(pyproject, Path.cwd())


def test_a_run_whose_project_passes_the_scan_caps_notes_it_once(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    config = write_file(
        tmp_path, "pyproject.toml", "[tool.stanza]\nlevel = 'none'\nenable = ['ZA3501']\nformatter = 'none'\n"
    )

    first = write_file(tmp_path, "a.py", "def draw(a, b, c, d): ...\ndraw(1, 2, 3, 4)\n")
    second = write_file(tmp_path, "b.py", "from a import draw\ndraw(1, 2, 3, 4)\n")

    write_file(tmp_path, "c.py", "")

    arguments = ["check", "--config", str(config), str(first), str(second)]

    assert run(arguments) == 1
    assert "note" not in capsys.readouterr().err

    monkeypatch.setattr(module_index, "MAX_PROJECT_FILES", 2)

    assert run(arguments) == 0

    captured = capsys.readouterr()
    note = "stanza-py: note: the project holds more than 20000 files or 64 MB of source, so the call rules left every"

    assert captured.err.count(note) == 1
    assert captured.out == ""


@pytest.mark.parametrize("command", ["check", "fix"])
def test_a_directory_the_scan_cannot_open_exits_with_two_after_the_other_files(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str], command: str
) -> None:
    (tmp_path / "locked").mkdir()

    readable = write_file(tmp_path, "a.py", BEFORE)
    write_file(tmp_path / "locked", "b.py", BEFORE)

    deny_reading(monkeypatch, "directory", "locked")

    assert run([command, "--level", "recommended", str(tmp_path)]) == 2

    captured = capsys.readouterr()

    assert f"{tmp_path / 'locked'}: error: Permission denied" in captured.err
    assert ("ZA3019" in captured.out) if command == "check" else (readable.read_text() == AFTER)


@pytest.mark.parametrize("command", ["check", "fix"])
def test_a_root_the_scan_cannot_open_exits_with_two(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str], command: str
) -> None:
    root = tmp_path / "root"
    root.mkdir()
    write_file(root, "a.py", BEFORE)

    deny_reading(monkeypatch, "directory", "root")

    assert run([command, str(root)]) == 2

    captured = capsys.readouterr()

    assert f"{root}: error: Permission denied" in captured.err
    assert "0 file" not in captured.err


def test_a_run_whose_project_scan_cannot_read_a_directory_notes_it_once(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str]
) -> None:
    config = write_file(
        tmp_path, "pyproject.toml", "[tool.stanza]\nlevel = 'none'\nenable = ['ZA3501']\nformatter = 'none'\n"
    )

    first = write_file(tmp_path, "a.py", "def draw(a, b, c, d): ...\ndraw(1, 2, 3, 4)\n")
    second = write_file(tmp_path, "b.py", "from a import draw\ndraw(1, 2, 3, 4)\n")

    (tmp_path / "hidden").mkdir()
    write_file(tmp_path / "hidden", "c.py", "")
    deny_reading(monkeypatch, "directory", "hidden")

    assert run(["check", "--config", str(config), str(first), str(second)]) == 0

    captured = capsys.readouterr()
    note = "stanza-py: note: the project scan could not read a directory or a source file, so the call rules left every"

    assert captured.err.count(note) == 1
    assert "more than" not in captured.err
    assert captured.out == ""


def test_the_flake8_plugin_resolves_a_call_against_the_project_of_its_file(tmp_path: Path) -> None:
    write_file(tmp_path, "pyproject.toml", "[project]\nname = 'demo'\n")
    write_file(tmp_path, "shapes.py", "def draw(width, height, smooth, path): ...\n")

    path = write_file(tmp_path, "main.py", "from shapes import draw\n\ndraw(1, 2, 3, 4)\n")

    command = [
        str(SCRIPTS / "flake8"),
        "--enable-extensions=ZA3",
        "--select",
        "ZA35",
        "--stanza-level",
        "stanza",
        "--isolated",
    ]

    from_file = subprocess.run([*command, str(path)], capture_output=True, check=False, cwd=tmp_path)

    from_stdin = subprocess.run(
        [*command, "-"], input=path.read_bytes(), capture_output=True, check=False, cwd=tmp_path
    )

    assert from_file.returncode == 1
    assert "main.py:3:5: ZA3501 Name the arguments of this call." in from_file.stdout.decode()
    assert from_stdin.returncode == 0


@pytest.mark.parametrize(
    "command",

    [
        ["fix"],
        ["format", "--formatter", "none"],
        ["format", "--formatter", "none", "--reset"],
        ["format", "--formatter", "none", "--check"],
    ],
)
@pytest.mark.parametrize("stdin", [True, False])
@pytest.mark.parametrize(("prefix", "level"), [("\n\n", "recommended"), ("# region X\n# endregion X\n", "stanza")])
def test_an_activated_cookie_cannot_change_the_decoded_text(
    tmp_path: Path,
    monkeypatch: pytest.MonkeyPatch,
    capsysbinary: pytest.CaptureFixture[bytes],
    command: list[str],
    stdin: bool,
    prefix: str,
    level: str,
) -> None:
    data = (prefix + "# coding: latin-1\nx = 'caf\xe9'\n").encode()
    path = write_file(tmp_path, "a.py", data)

    monkeypatch.setattr(sys, "stdin", io.TextIOWrapper(io.BytesIO(data)))

    assert run([*command, "--level", level, "-" if stdin else str(path)]) == 2

    captured = capsysbinary.readouterr()

    assert captured.out == b""
    assert b"encoding" in captured.err
    assert ast.dump(ast.parse(path.read_bytes())) == ast.dump(ast.parse(data))
    assert path.read_bytes() == data


def test_an_activated_cookie_that_decodes_the_same_text_allows_the_fix(tmp_path: Path) -> None:
    data = "\n\n# coding: utf-8\nx = 'caf\xe9'\n".encode()
    path = write_file(tmp_path, "a.py", data)

    assert run(["fix", "--level", "recommended", str(path)]) == 0
    assert path.read_bytes() == data[1:]


def test_an_empty_region_alone_makes_check_exit_with_one(tmp_path: Path, capsys: pytest.CaptureFixture[str]) -> None:
    path = write_file(tmp_path, "a.py", "# region X\n# endregion X\n")

    assert run(["check", "--level", "stanza", str(path)]) == 1
    assert "ZA3407" in capsys.readouterr().out


@pytest.mark.parametrize("prefix", [b"\xef\xbb\xbf\n\n", b"\r\r"])
def test_an_activated_cookie_cannot_conflict_with_the_bom_or_hide_behind_a_carriage_return(
    tmp_path: Path, prefix: bytes
) -> None:
    eol = prefix[-1:]
    data = prefix + b"# coding: latin-1" + eol + b"x = 'caf\xc3\xa9'" + eol
    path = write_file(tmp_path, "a.py", data)

    assert run(["fix", "--level", "recommended", str(path)]) == 2
    assert path.read_bytes() == data


def test_an_activated_non_text_codec_leaves_the_file_alone(tmp_path: Path) -> None:
    data = b"\n\n# coding: base64\nx = 1\n"
    path = write_file(tmp_path, "a.py", data)

    assert run(["fix", "--level", "recommended", str(path)]) == 2
    assert path.read_bytes() == data


@pytest.mark.parametrize("explicit", [False, True])
def test_invalid_utf8_in_project_settings_stops_the_run_before_any_write(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, capsys: pytest.CaptureFixture[str], explicit: bool
) -> None:
    monkeypatch.chdir(tmp_path)

    config = write_file(tmp_path, "pyproject.toml", b"[tool.stanza]\n# \xff\n")
    path = write_file(tmp_path, "a.py", BEFORE)
    options = ["--config", str(config)] if explicit else []

    assert run(["fix", *options, str(path)]) == 2
    assert "Cannot read" in capsys.readouterr().err
    assert path.read_text() == BEFORE


@pytest.mark.parametrize("missing", ["absent.py", "absent.pyi"])
def test_a_missing_file_stops_the_run_before_any_write(tmp_path: Path, missing: str) -> None:
    path = write_file(tmp_path, "a.py", BEFORE)

    assert run(["fix", str(path), str(tmp_path / missing)]) == 2
    assert path.read_text() == BEFORE


def test_the_cli_and_flake8_skip_an_explicit_stub(tmp_path: Path) -> None:
    stub = write_file(tmp_path, "s.pyi", BEFORE)
    path = stub.with_name("S.PYI") if sys.platform == "win32" else stub

    assert run(["fix", str(path)]) == 0
    assert stub.read_text() == BEFORE

    options = ("--isolated", "--enable-extensions=ZA3", "--select=ZA3")

    assert _flake8(path, *options).returncode == 0
    assert _flake8(write_file(tmp_path, "a.py", BEFORE), *options).returncode == 1


@pytest.mark.parametrize("command", [["check"], ["fix"], ["format", "--formatter", "none"]])
def test_exclusions_protect_a_comma_in_a_name_and_the_paths_in_a_list(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, command: list[str]
) -> None:
    monkeypatch.chdir(tmp_path)

    names = ["sample,rev.py", "rev.py", "other.py"]
    text = "# region\n# endregion\n"
    files = [write_file(tmp_path, name, text) for name in names]
    options = ["--level", "none", "--enable", "ZA3407", "--exclude", names[0], "--exclude", names[-1]]

    assert run([*command, *options, *names]) == 0
    assert all(path.read_text() == text for path in files)

    kept = write_file(tmp_path, "kept.py", text)

    assert run(["fix", *options, "."]) == 0
    assert all(path.read_text() == text for path in files)
    assert kept.read_text() == ""


def test_an_excluded_module_can_supply_a_signature_without_becoming_a_target(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    monkeypatch.chdir(tmp_path)
    write_file(tmp_path, "pyproject.toml", "[tool.stanza]\n")
    vendor = tmp_path / "vendor"
    vendor.mkdir()
    write_file(vendor, "__init__.py", "")

    source = "def draw(x, smooth): ...\ndraw(1, True)\n"
    library = write_file(vendor, "lib.py", source)
    caller = write_file(tmp_path, "main.py", "from vendor.lib import draw\ndraw(1, True)\n")
    options = ["--exclude", "vendor/**", "--level", "none"]

    assert run(["fix", *options, "."]) == 0
    assert "smooth=" not in caller.read_text()
    assert run(["fix", *options, "--enable", "ZA3502", "."]) == 0
    assert "smooth=True" in caller.read_text()
    assert library.read_text() == source


def test_a_toml_exclusion_with_a_comma_matches_only_the_whole_name(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    monkeypatch.chdir(tmp_path)
    write_file(tmp_path, "pyproject.toml", '[tool.stanza]\nexclude = ["sample,rev.py"]\n')

    excluded = write_file(tmp_path, "sample,rev.py", BEFORE)
    kept = write_file(tmp_path, "rev.py", BEFORE)

    assert run(["fix", "."]) == 0
    assert excluded.read_text() == BEFORE
    assert kept.read_text() == AFTER


def test_a_flake8_worker_sees_edits_and_reversions_of_an_imported_signature(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    config = Config.create("none", enable=["ZA3502"])
    monkeypatch.setattr(flake8_plugin, "_load_default_config", lambda: config)
    write_file(tmp_path, "pyproject.toml", "[tool.stanza]\n")

    source = "def draw(x, smooth): pass\n"
    library = write_file(tmp_path, "shapes.py", source)
    caller = write_file(tmp_path, "main.py", "from shapes import draw\n\ndraw(1, True)\n")

    def reports(path: Path, text: str) -> bool:
        checker = flake8_plugin.StanzaChecker(ast.parse(text), text.splitlines(True), str(path))
        return any(message.startswith("ZA3502") for _, _, message, _ in checker.run())

    assert reports(caller, caller.read_text())
    assert not reports(library, "def draw(x, smooth, /): pass\n")
    assert not reports(caller, caller.read_text())
    assert not reports(library, source)
    assert reports(caller, caller.read_text())
    assert library.read_text() == source


@pytest.mark.parametrize(("pattern", "directory"), [(".*", ".cache"), ("**/.*", ".cache"), ("?", "x")])
def test_exclusions_apply_to_real_names_and_leave_the_working_directory_open(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, pattern: str, directory: str
) -> None:
    monkeypatch.chdir(tmp_path)
    ignored = tmp_path / directory
    ignored.mkdir()

    skipped = write_file(ignored, "skip.py", BEFORE)
    kept = write_file(tmp_path, "normal.py", BEFORE)
    options = ["--exclude", pattern]

    assert run(["check", *options, kept.name]) == 1
    assert run(["check", *options, "."]) == 1
    assert run(["check", *options, str(tmp_path)]) == 1
    assert run(["fix", *options, "."]) == 0
    assert kept.read_text() == AFTER
    assert skipped.read_text() == BEFORE


@pytest.mark.parametrize("pattern", [".*", "**/.*", "??", "tests/**"])
def test_exclusions_ignore_parent_steps_and_the_names_they_cancel(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, pattern: str
) -> None:
    monkeypatch.chdir(tmp_path)
    (tmp_path / "tests").mkdir()
    (tmp_path / "Src").mkdir()
    write_file(tmp_path / "Src", "normal.py", BEFORE)

    for base in (Path(), tmp_path):
        root = base / "tests" / ".." / "Src"
        file = root / "normal.py"

        assert run(["check", "--exclude", pattern, str(root)]) == 1
        assert list(collect_files([str(file)], [pattern])) == [file]
        assert list(collect_files([str(root)], ["src/**"])) == [file]
        assert not list(collect_files([str(file)], ["Src/**"]))


def test_a_directory_link_is_excluded_by_either_its_own_name_or_its_target(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    monkeypatch.chdir(tmp_path)
    target = tmp_path / "src" / "nested"
    target.mkdir(parents=True)

    write_file(target, "normal.py", BEFORE)
    write_file(target.parent, "parent.py", BEFORE)

    alias = tmp_path / "alias"

    try:
        alias.symlink_to(target, target_is_directory=True)
    except OSError:
        pytest.skip("this machine cannot make a symbolic link")

    (target / "child").mkdir()

    for name in (Path(alias.name), alias):
        for root in (str(name), str(name / "child" / "..")):
            assert not list(collect_files([root], ["alias/**"]))
            assert not list(collect_files([root], ["src/**"]))
            assert list(collect_files([root], [".*", "child/**"])) == [Path(root) / "normal.py"]

        if sys.platform != "win32":
            parent = name / ".." / "parent.py"

            assert not list(collect_files([str(parent)], ["src/**"]))
            assert list(collect_files([str(parent)], [".*"])) == [parent]


def test_a_stub_name_on_standard_input_guides_the_cli_but_skips_the_flake8_plugin(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    monkeypatch.chdir(tmp_path)
    monkeypatch.setattr(sys, "stdin", io.TextIOWrapper(io.BytesIO(BEFORE.encode())))
    assert run(["check", "--stdin-filename", "test.pyi", "-"]) == 1

    flake8 = [str(SCRIPTS / "flake8"), "--isolated", "--enable-extensions=ZA3", "--select=ZA3"]

    for name, status in (("test.pyi", 0), ("test.py", 1)):
        result = subprocess.run(
            [*flake8, "--stdin-display-name", name, "-"],
            input=BEFORE.encode(),
            capture_output=True,
            check=False,
        )

        assert result.returncode == status


def test_rules_lists_the_catalog_even_with_an_unreadable_configuration(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    monkeypatch.chdir(tmp_path)
    write_file(tmp_path, "pyproject.toml", b"\xff")

    assert run(["rules"]) == 0
    assert run(["check", "."]) == 2
