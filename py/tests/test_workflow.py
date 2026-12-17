"""The workflow runs on the files the tests read and selects the repository's Python gate."""

from __future__ import annotations

import re

from pathlib import Path

import pytest

ROOT = Path(__file__).parent.parent
WORKFLOW = (ROOT.parent / ".github" / "workflows" / "py.yml").read_text(encoding="utf-8").splitlines()

EXPECTED_PATHS = [
    "py/**",
    "docs/python/**",
    "docs/csharp/rules/**",
    "docs/js/rules/**",
    "verify.ps1",
    ".github/workflows/py.yml",
]


def _path_filter(event: str) -> list[str]:
    block = WORKFLOW[WORKFLOW.index(f"  {event}:") + 1 :]
    end = next(index for index, line in enumerate(block) if re.match(r" {0,2}\S", line))

    return [match.group(1) for line in block[:end] if (match := re.fullmatch(r" {6}- '([^']+)'", line))]


@pytest.mark.parametrize("event", ["push", "pull_request"])
def test_the_workflow_filters_on_the_files_the_tests_read(event: str) -> None:
    assert _path_filter(event) == EXPECTED_PATHS


def test_the_workflow_uses_the_matrix_interpreter_for_the_python_gate() -> None:
    steps = "\n".join(WORKFLOW)
    assert "--editable" not in steps

    commands = [
        'python -m pip wheel --no-deps --wheel-dir "$RUNNER_TEMP/wheels" .',
        "working-directory: ${{ runner.temp }}/wheels",
        'python -m pip install "$($wheel.FullName)[dev]"',
        "flake8 --isolated sample.py",
        "flake8 --isolated --enable-extensions=ZA3 sample.py",
        "stanza-py check sample.py",
        "./verify.ps1 -Only python -Python python",
    ]

    positions = [steps.index(command) for command in commands]

    assert positions == sorted(positions)


def test_the_matrix_starts_at_the_oldest_supported_python() -> None:
    pyproject = (ROOT / "pyproject.toml").read_text(encoding="utf-8")
    oldest = re.search(r'requires-python = ">=([\d.]+)"', pyproject)
    versions = re.search(r"python-version: \[(.+)\]", "\n".join(WORKFLOW))

    assert oldest is not None
    assert versions is not None
    assert re.findall(r"'([\d.]+)'", versions.group(1))[0] == oldest.group(1)
