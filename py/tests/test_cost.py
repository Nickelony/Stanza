"""The cost of a run: each module is parsed, scanned and given a scope table once, and each container read once."""

from __future__ import annotations

import ast
import collections

from collections.abc import Iterator, Sequence
from pathlib import Path
from typing import Any

import pytest

from nickelony_stanza import Config, Options, engine, fix, lint
from nickelony_stanza.analysis import (
    binding,
    classes,
    dependent_bindings,
    module_index,
    receivers,
    regions,
    scopes,
    session,
    syntax,
)
from nickelony_stanza.analysis.containers import create_gaps
from nickelony_stanza.analysis.elements import collect_element_containers
from nickelony_stanza.analysis.model import Unit
from nickelony_stanza.analysis.projects import Projects
from nickelony_stanza.analysis.source import SourceFile
from nickelony_stanza.rules import claims
from tests.helpers import fix_in_steps

MODULES = 120


def _module(number: int) -> str:
    """Writes a module with a class that calls its own method and a function, so a resolvable call needs the scan."""
    return (
        f"MARK = {number}\n\n\n"
        f"class Worker{number}:\n"
        "    def run(self):\n"
        "        return self.step(1, 2, 3, 4)\n\n"
        "    def step(self, a, b, c, d):\n"
        "        return helper(5, 6, 7, 8)\n\n\n"
        "def helper(a, b, c, d):\n"
        "    return a\n"
    )


@pytest.fixture
def project(tmp_path: Path) -> dict[Path, str]:
    """Writes the generated project and gives each module path with its text."""
    files = {tmp_path / f"m{number}.py": _module(number) for number in range(MODULES)}

    for path, text in files.items():
        path.write_bytes(text.encode("utf-8"))

    return files


class Counts:
    """What a run did: how often each text was parsed, and how many scope tables, scans and adopted files it took."""

    def __init__(self) -> None:
        self.parses: collections.Counter[str] = collections.Counter()
        self.tables = 0
        self.scans = 0
        self.adopts = 0


def _count(monkeypatch: pytest.MonkeyPatch) -> Counts:
    """Wraps the three functions that do the work of a module, which are the test seams of the cost."""
    counts = Counts()

    parse: Any = ast.parse

    build_scope_table = scopes.build_scope_table
    scan_module = getattr(module_index, "scan_module", None)

    def counting_parse(source: Any, *args: Any, **keywords: Any) -> Any:
        counts.parses[source] += 1
        return parse(source, *args, **keywords)

    def counting_table(*args: Any) -> Any:
        counts.tables += 1
        return build_scope_table(*args)

    def counting_scan(*args: Any) -> Any:
        counts.scans += 1
        assert scan_module is not None

        return scan_module(*args)

    adopt = module_index.SourceIndex.adopt

    def counting_adopt(*args: Any, **keywords: Any) -> Any:
        counts.adopts += 1
        return adopt(*args, **keywords)

    monkeypatch.setattr(module_index.SourceIndex, "adopt", counting_adopt)
    monkeypatch.setattr(ast, "parse", counting_parse)
    monkeypatch.setattr(module_index, "build_scope_table", counting_table)
    monkeypatch.setattr(binding, "build_scope_table", counting_table)

    # A seam that is absent counts no scan, so the test fails on the count and not on the missing name.
    monkeypatch.setattr(module_index, "scan_module", counting_scan, raising=False)

    return counts


def test_an_input_without_candidate_calls_updates_the_index_without_scanning(
    project: dict[Path, str], monkeypatch: pytest.MonkeyPatch
) -> None:
    counts = _count(monkeypatch)
    path = next(iter(project))
    projects = Projects([path.parent])
    config = Config.create("none", enable=["ZA3502"])

    for text in ("def draw(x, smooth): pass\n", "def draw(x, smooth): pass\ndraw(5, 10)\n"):
        assert lint(text, config, path=path, projects=projects) == []

    assert counts.adopts == 2
    assert counts.scans == counts.tables == 0
    assert sum(counts.parses.values()) == 2


def test_a_run_at_the_stanza_level_parses_each_module_once_and_gives_it_one_scope_table(
    project: dict[Path, str], monkeypatch: pytest.MonkeyPatch
) -> None:
    counts = _count(monkeypatch)
    projects = Projects([next(iter(project)).parent])
    config = Config.create("none", enable=["ZA3501"])
    found = sum(len(lint(text, config, path=path, projects=projects)) for path, text in project.items())

    assert found == 2 * MODULES
    assert {counts.parses[text] for text in project.values()} == {1}
    assert counts.tables == MODULES
    assert counts.scans == MODULES
    assert counts.adopts == MODULES


def test_a_one_file_check_scans_every_module_once_and_builds_one_scope_table(
    project: dict[Path, str], monkeypatch: pytest.MonkeyPatch
) -> None:
    counts = _count(monkeypatch)
    path = next(iter(project))
    projects = Projects([path.parent])
    config = Config.create("none", enable=["ZA3501"])

    assert len(lint(project[path], config, path=path, projects=projects)) == 2
    assert {counts.parses[text] for text in project.values()} == {1}
    assert counts.tables == 1
    assert counts.scans == MODULES
    assert counts.adopts == 1


def test_files_of_other_roots_share_the_parse_and_the_scan_of_every_module(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    (tmp_path / "pyproject.toml").write_bytes(b"")
    (tmp_path / "src" / "pkg").mkdir(parents=True)
    (tmp_path / "tests").mkdir()
    (tmp_path / "scripts").mkdir()

    texts = {
        tmp_path / "src" / "pkg" / "__init__.py": "# the package\n",
        tmp_path / "src" / "pkg" / "m0.py": _module(0),
        tmp_path / "tests" / "m1.py": _module(1),
        tmp_path / "scripts" / "m2.py": _module(2),
    }

    for path, text in texts.items():
        path.write_bytes(text.encode("utf-8"))

    counts = _count(monkeypatch)
    projects = Projects()
    config = Config.create("none", enable=["ZA3501"])
    checked = [path for path in texts if path.name != "__init__.py"]
    found = sum(len(lint(texts[path], config, path=path, projects=projects)) for path in checked)

    # A file that stands in a directory of its own, which is no package, gives its index a root of its own.
    assert len({id(projects.index_for(path)) for path in checked}) == len(checked)
    assert found == 2 * len(checked)
    assert {counts.parses[text] for text in texts.values()} == {1}
    assert counts.scans == len(texts)


def test_a_project_that_refuses_every_call_builds_no_scope_table_and_resolves_no_callee(
    project: dict[Path, str], monkeypatch: pytest.MonkeyPatch
) -> None:
    root = next(iter(project)).parent
    rewrite = "handlers = {}\nhandlers['a'].__code__ = handlers['b'].__code__\n"

    (root / "rewrites.py").write_bytes(rewrite.encode("utf-8"))

    counts = _count(monkeypatch)
    projects = Projects([root])
    config = Config.create("none", enable=["ZA3501"])

    assert sum(len(lint(text, config, path=path, projects=projects)) for path, text in project.items()) == 0
    assert counts.tables == 0
    assert counts.scans == MODULES + 1


def test_creating_gaps_counts_the_preamble_once_per_container() -> None:
    visits = 0

    class Counted(list[Unit]):
        def __iter__(self) -> Iterator[Unit]:
            nonlocal visits

            for unit in super().__iter__():
                visits += 1
                yield unit

    source = SourceFile("x = 1\n" * 100)
    units = Counted(Unit(node, node.lineno, node.lineno) for node in source.tree.body)

    assert len(create_gaps(source, "module", units)) == len(units) - 1
    assert visits <= len(units)


def test_element_gaps_do_not_scan_all_paired_markers() -> None:
    visits = 0

    class Counted(frozenset[int]):
        def __or__(self, other: Any) -> Any:
            return Counted(super().__or__(other))

        def __iter__(self) -> Iterator[int]:
            nonlocal visits

            for line in super().__iter__():
                visits += 1
                yield line

    source = SourceFile("a = [\n" + "    1,\n    # region\n    2,\n    3,\n    # endregion\n" * 30 + "    4,\n]\n")
    markers = regions.read_regions(source)

    object.__setattr__(markers, "paired_lines", Counted(markers.paired_lines))

    (container,) = collect_element_containers(source)

    assert sum(gap.is_joined for gap in container.gaps) == 60
    assert visits <= len(markers.paired_lines)


def test_a_blank_line_run_reads_each_container_once_for_each_relationship_cache(
    monkeypatch: pytest.MonkeyPatch,
) -> None:
    seen: dict[str, list[int]] = {"receivers": [], "bindings": [], "checked": []}

    def counted(name: str, read: Any) -> Any:
        def counting(container: Any, *args: Any) -> Any:
            seen[name].append(id(container))
            return read(container, *args)

        return counting

    monkeypatch.setattr(session, "find_receiver_groups", counted("receivers", receivers.find_receiver_groups))

    monkeypatch.setattr(
        session, "find_dependent_binding_groups", counted("bindings", dependent_bindings.find_dependent_binding_groups)
    )

    monkeypatch.setattr(claims, "read_checked_stanza_gaps", counted("checked", claims.read_checked_stanza_gaps))

    body = "".join(f"    a{i} = use(a{i - 1})\n\n    db.child{i // 2}.save()\n" for i in range(1, 100))
    source = f"async def f(a0):\n{body}    item = Item()\n\n    item.check()\n    return item\n"

    rules = ["ZA3004", "ZA3013", "ZA3023", "ZA3024", "ZA3010", "ZA3055", "ZA3059", "ZA3062", "ZA3064", "ZA3061"]
    options = Options(receiver_roots=("db",), receiver_comparison="path", guard_roots=("check",))

    lint(source, Config.create("none", enable=rules, options=options))

    assert all(ids and len(ids) == len(set(ids)) for ids in seen.values()), seen


@pytest.mark.parametrize("operation", ["lint", "fix"])
def test_a_loose_run_builds_one_edit_for_each_gap_however_many_findings_carry_it(
    monkeypatch: pytest.MonkeyPatch, operation: str
) -> None:
    visits = 0
    constructed = 0

    applied: list[Sequence[engine.Finding]] = []

    get_attribute = engine.Edit.__getattribute__

    def counting_get_attribute(self: engine.Edit, name: str) -> Any:
        nonlocal visits

        if name == "delete":
            visits += 1

        return get_attribute(self, name)

    initialize = engine.Edit.__init__
    apply_edits = engine.apply_edits

    def counting_initialize(self: engine.Edit, *args: Any, **keywords: Any) -> None:
        nonlocal constructed
        constructed += 1

        initialize(self, *args, **keywords)

    def recording_apply(source: Any, findings: Sequence[engine.Finding]) -> str:
        applied.append(findings)
        return apply_edits(source, findings)

    monkeypatch.setattr(engine.Edit, "__getattribute__", counting_get_attribute)
    monkeypatch.setattr(engine.Edit, "__init__", counting_initialize)
    monkeypatch.setattr(engine, "apply_edits", recording_apply)

    config = Config.create("stanza")

    for statements in (200, 400, 800):
        text = "\n\n".join(f"v{number} = {number}" for number in range(statements)) + "\n"
        gaps = statements - 1
        visits = 0
        constructed = 0

        applied.clear()

        if operation == "lint":
            findings: Sequence[engine.Finding] = lint(text, config)
        else:
            assert fix(text, config).text == text.replace("\n\n", "\n")
            assert len(applied) == 1

            findings = applied[0]

        assert len(findings) == gaps
        assert {finding.code for finding in findings} == {"ZA3052"}
        assert len({id(finding.edits) for finding in findings}) == 1
        assert len(findings[0].edits) == gaps
        assert len({id(edit) for edit in findings[0].edits}) == gaps
        assert visits <= 8 * gaps
        assert constructed == gaps


@pytest.mark.parametrize("depth", [0, 24])
def test_reading_the_values_of_an_expression_visits_each_node_at_most_twice(
    monkeypatch: pytest.MonkeyPatch, depth: int
) -> None:
    text = (
        "(lambda x: (lambda y=x: [y + z for z in values]))(), "
        "[(lambda y=x: y) for item in values], lambda: (lambda y=(local := 1): local), "
        "[1 for x.value in values]"
    )

    for _ in range(depth):
        text = f"lambda: (lambda argument=({text}): argument)"

    expression = ast.parse(text, mode="eval").body

    visits: collections.Counter[int] = collections.Counter()
    children = ast.iter_child_nodes

    def counted(node: ast.AST) -> list[ast.AST]:
        if isinstance(node, ast.expr):
            visits[id(node)] += 1

        return list(children(node))

    monkeypatch.setattr(ast, "iter_child_nodes", counted)

    assert syntax.read_value_names(expression) == {"values", "x"}
    assert max(visits.values()) <= 2


def test_generated_parameters_are_read_once_per_project_version(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    size = 40

    models = "from dataclasses import dataclass\n@dataclass\nclass Size:\n" + "".join(
        f"    a{i}: int = 0\n" for i in range(size)
    )

    path = tmp_path / "models.py"

    path.write_text(models, encoding="utf-8")

    caller = "from models import Size\n" + "Size(1, 2, 3, 4)\n" * size
    main = tmp_path / "main.py"

    main.write_text(caller, encoding="utf-8")

    config = Config.create("none", enable=["ZA3501"])
    projects = Projects([tmp_path])
    reads = 0
    read = classes._read_field

    def counted(*args: Any) -> Any:
        nonlocal reads
        reads += 1

        return read(*args)

    monkeypatch.setattr(classes, "_read_field", counted)

    for version, name in [(models, "a0"), (models.replace("a0", "b0"), "b0"), (models, "a0")]:
        lint(version, config, path=path, projects=projects)
        reads = 0

        assert len(lint(caller, config, path=main, projects=projects)) == size
        assert reads == size
        assert fix(caller, config, path=main, projects=projects).text.count(f"{name}=1") == size
        assert reads == size


@pytest.mark.parametrize("first", [True, False])
def test_receiver_calls_do_not_search_the_module_per_call(monkeypatch: pytest.MonkeyPatch, first: bool) -> None:
    size = 100
    body = "x = 1\n" * size

    worker = (
        "class Worker:\n    def draw(self, a, b, c, d): pass\n    def run(self):\n"
        + "        self.draw(1, 2, 3, 4)\n" * size
    )

    text = worker + body if first else body + worker
    comparisons = 0

    def compare(left: ast.Assign, right: object) -> bool:
        nonlocal comparisons

        if isinstance(right, ast.ClassDef):
            comparisons += 1

        return left is right

    monkeypatch.setattr(ast.Assign, "__eq__", compare)

    assert len(lint(text, Config.create("none", enable=["ZA3501"]))) == size
    assert comparisons <= size


def test_an_inherited_default_needs_no_scope_table_for_unrelated_classes(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    other = "def make():\n    class Inner: pass\n    return Inner\n"
    (tmp_path / "other.py").write_bytes(other.encode("utf-8"))

    text = """\
from dataclasses import dataclass
class Base:
    pad = 3
@dataclass
class Size(Base):
    pad: int
    w: int = 0
Size(1, True)
"""

    counts = _count(monkeypatch)
    config = Config.create("none", enable=["ZA3502"])

    assert len(lint(text, config, path=tmp_path / "main.py")) == 1
    assert counts.parses[other] == 1
    assert counts.tables == 1


_FORMATTER = "# fmt: off\nwork()\n# fmt: on\n"
_NESTED = "# fmt: off\nwork()\n" + _FORMATTER
_OPEN = "# region A\n# region B\n"
_CLOSE = "# endregion B\n# endregion A\n"
_SILENCED = "# region A  # noqa: ZA3407\n# endregion A\n"

_MARKERS = [
    ("# fmt: on\nwork()\n", "# fmt: on\nwork()\n"),
    (_FORMATTER + "work()\n", f"\n{_FORMATTER}\nwork()\n"),
    (_NESTED + "work()\n", f"\n{_NESTED}\nwork()\n"),
    (f"{_OPEN}work()\n{_CLOSE}work()\n", f"\n{_OPEN}\nwork()\n\n{_CLOSE}\nwork()\n"),
    ("# region A\n# endregion A\nwork()\n", "work()\n"),
    (_SILENCED + "work()\n", f"\n{_SILENCED}\nwork()\n"),
]


@pytest.mark.parametrize(("block", "expected"), _MARKERS)
def test_gaps_do_not_rescan_the_file_markers(monkeypatch: pytest.MonkeyPatch, block: str, expected: str) -> None:
    config = Config.create("stanza")
    text = "init()\n" + block
    fixed = "init()\n" + expected

    assert fix(text, config).text == fixed
    assert fix_in_steps(text, config, "first", rounds=20) == fixed
    assert fix_in_steps(text, config, "last", rounds=20) == fixed

    visits = 0

    class Counted(tuple[Any, ...]):
        def __iter__(self) -> Iterator[Any]:
            nonlocal visits

            for entry in super().__iter__():
                visits += 1
                yield entry

    initialize = regions.Regions.__init__

    def count_reads(self: regions.Regions, **fields: Any) -> None:
        initialize(self, **fields)

        object.__setattr__(self, "markers", Counted(self.markers))
        object.__setattr__(self, "regions", Counted(self.regions))

    monkeypatch.setattr(regions.Regions, "__init__", count_reads)

    for size in (25, 50):
        visits = 0
        lint("init()\n" + block * size, config)
        assert visits <= 12 * block.count("#") * size
