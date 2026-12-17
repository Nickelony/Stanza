"""A project import must keep the same call signature when a script runs."""

from __future__ import annotations

import subprocess
import sys

from pathlib import Path

import pytest

from nickelony_stanza import Config, Options, Projects, fix, lint
from nickelony_stanza.analysis.binding import Reason, SourceIndex
from nickelony_stanza.analysis.document import read_document
from tests.helpers import config_for
from tests.test_binding import write_tree

_DRAW = "def draw(width, height): return width, height\n"
_OTHER = "def new(x, smooth): return x, smooth\n"
_CALL = "from util import draw\nprint(draw(7, False))\n"


@pytest.fixture(params=["ZA3501", "ZA3502"])
def naming(request: pytest.FixtureRequest) -> tuple[Config, str]:
    config = config_for([request.param], Options(named_argument_min_arguments=2))
    return config, "width=7, height=False" if request.param == "ZA3501" else "7, height=False"


def _run(path: Path, text: str) -> str:
    path.write_text(text, encoding="utf-8")

    result = subprocess.run(
        [sys.executable, "-E", "-S", "-B", str(path)], capture_output=True, text=True, check=True, cwd=path.parent
    )

    return result.stdout.strip()


_MODELS = "class Group:\n    @staticmethod\n    def draw(width, height): return width, height\n"

_PATCHES = [
    ("models.Group", "patch('models.Group')"),
    ("models.Group", "patch('models.Group.draw')"),
    ("bridge.Item", "patch('bridge.Item')"),
    ("bridge.Item", "patch.object(bridge, 'Item')"),
]


@pytest.mark.parametrize(("target", "operation"), _PATCHES)
def test_a_mock_observes_the_positional_arguments_of_a_method(
    tmp_path: Path, naming: tuple[Config, str], target: str, operation: str
) -> None:
    config, named = naming

    write_tree(tmp_path, {"models.py": _MODELS, "bridge.py": "from models import Group as Item\n"})

    path = tmp_path / "demo.py"
    header = "import models, bridge\nfrom unittest.mock import patch\n"
    call = f"{target}.draw(7, False)\n"
    plain = header + call
    patched = header + f"with {operation}:\n    {call}    {target}.draw.assert_called_once_with(7, False)\n"
    projects = Projects()

    for text in (plain, patched, plain):
        expected = text.replace("7, False", named) if text == plain else text
        fixed = fix(text, config, path=path, projects=projects).text

        if text == patched:
            _run(path, fixed)

        assert fixed == expected


_OWNERS = [
    (_MODELS, "Group"),
    ("import models\n", "models"),
    ("import models as other\n", "other"),
    ("from models import Group\n", "Group"),
    ("from models import Group as Item\n", "Item"),
    (_MODELS + "Item = Group\n", "Item"),
]


@pytest.mark.parametrize(("binding", "owner"), _OWNERS)
def test_a_patch_can_replace_the_first_name_of_a_call(
    tmp_path: Path, naming: tuple[Config, str], binding: str, owner: str
) -> None:
    config, named = naming

    path = tmp_path / "renderer.py"
    text = binding + f"unrelated = 1\ndef run(): return {owner}.draw(7, False)\n"
    header = "import renderer\nfrom unittest.mock import patch\n"

    for target in ("unrelated", owner):
        trial = header + f"with patch.object(renderer, '{target}') as fake:\n    renderer.run()\n"

        if target == owner:
            trial += "    fake.draw.assert_called_once_with(7, False)\n"

        write_tree(tmp_path, {"models.py": _DRAW + _MODELS, "renderer.py": text, "trial.py": trial})

        fixed = fix(text, config, path=path).text
        assert fixed == (text if target == owner else text.replace("7, False", named))

        write_tree(tmp_path, {"renderer.py": fixed})
        _run(tmp_path / "trial.py", trial)


def test_a_star_import_can_bind_a_mock_in_place_of_the_method_owner(tmp_path: Path, naming: tuple[Config, str]) -> None:
    config, named = naming

    path = tmp_path / "demo.py"
    plain = "from models import *\nGroup.draw(7, False)\n"

    patched = (
        "from unittest.mock import patch\n"
        "mock = patch('models.Group').start()\n" + plain + "mock.draw.assert_called_once_with(7, False)\n"
    )

    write_tree(tmp_path, {"models.py": _MODELS})

    assert fix(plain, config, path=path).text == plain.replace("7, False", named)

    fixed = fix(patched, config, path=path).text

    _run(path, fixed)
    assert fixed == patched


@pytest.mark.parametrize(
    ("decorator", "field"),

    [
        ("@dataclass", "draw: Callable"),
        ("@dataclass(slots=True)", "draw: Callable"),
        ("@dataclass", "if True: draw: Callable"),
    ],
)
def test_a_dataclass_field_can_hide_an_inherited_method(
    tmp_path: Path, naming: tuple[Config, str], decorator: str, field: str
) -> None:
    config, named = naming

    path = tmp_path / "demo.py"
    projects = Projects()

    header = f"""\
from dataclasses import dataclass
from typing import Callable, ClassVar
class Group:
    def draw(self, width, height): return width, height
    def run(self): return self.draw(7, False)
{_OTHER}{decorator}
class Child(Group):
"""

    plain = header + "    draw: ClassVar[Callable]\n    color: int = 0\nprint(Child().run())\n"
    shadowed = header + f"    {field}\nprint(Child(draw=new).run())\n"

    for text in (plain, shadowed, plain):
        expected = text.replace("7, False", named) if text == plain else text
        fixed = fix(text, config, path=path, projects=projects).text

        assert _run(path, text) == _run(path, fixed) == "(7, False)"
        assert fixed == expected
        assert fix(fixed, config, path=path, projects=projects).passes == 0


@pytest.mark.parametrize(
    ("declarations", "slotted"),

    [
        ("@dataclass\nclass Mid(Base):\n    draw: Callable", False),
        ("@dataclass(slots=True)\nclass Mid(Base):\n    draw: Callable", True),
        ("@dataclass\nclass Parent(Base):\n    draw: Callable\n@dataclass(slots=True)\nclass Mid(Parent): pass", True),
    ],
)
def test_super_reads_a_slot_but_skips_an_ordinary_instance_field(
    tmp_path: Path, naming: tuple[Config, str], declarations: str, slotted: bool
) -> None:
    config, named = naming

    path = tmp_path / "demo.py"

    text = f"""\
from dataclasses import dataclass
from typing import Callable
{_OTHER}class Base:
    def draw(self, width, height): return 'base', width, height
{declarations}
class Child(Mid):
    def run(self): return super().draw(7, False)
print(Child(draw=new).run())
"""

    fixed = fix(text, config, path=path).text

    assert _run(path, text) == _run(path, fixed) == ("(7, False)" if slotted else "('base', 7, False)")
    assert fixed == (text if slotted else text.replace("7, False", named))
    assert fix(fixed, config, path=path).passes == 0


@pytest.mark.parametrize("imported", ["*", "draw"])
def test_a_module_can_export_its_own_function_after_a_star_import_from_math(
    tmp_path: Path, naming: tuple[Config, str], imported: str
) -> None:
    config, named = naming

    path = tmp_path / "demo.py"
    text = f"from util import {imported}\nprint(draw(7, False))\n"

    write_tree(tmp_path, {"util.py": "from math import *\n" + _DRAW})

    fixed = fix(text, config, path=path).text

    assert fixed == text.replace("7, False", named)
    assert _run(path, fixed) == "(7, False)"


@pytest.mark.parametrize(("module", "script"), [("textwrap", "demo"), ("helper", "tools.demo")])
def test_a_shadowed_module_can_export_a_hook_that_hides_the_facade_function(
    tmp_path: Path, naming: tuple[Config, str], module: str, script: str
) -> None:
    config, _ = naming

    path = tmp_path / (script.replace(".", "/") + ".py")
    text = "from util import *\nprint(pow(7, False))\n"
    facade = f"from {module} import *\n" + _DRAW.replace("draw", "pow")

    hook = """\
__all__ = ['__getattr__']
def __getattr__(name):
    if name == '__all__': return []
    raise AttributeError(name)
"""

    files = {"pyproject.toml": "", f"{module}.py": hook, "util.py": facade}

    if script == "tools.demo":
        files["tools/helper.py"] = ""

    write_tree(tmp_path, files)
    path.write_text(text, encoding="utf-8")

    fixed = fix(text, config, path=path).text

    for source in (text, fixed):
        path.write_text(source, encoding="utf-8")

        result = subprocess.run(
            [sys.executable, "-E", "-S", "-B", "-m", script], capture_output=True, text=True, check=True, cwd=tmp_path
        )

        assert result.stdout.strip() == "1"

    assert fixed == text


def test_a_readable_module_can_reexport_a_hook_through_a_computed_export_list(
    tmp_path: Path, naming: tuple[Config, str]
) -> None:
    config, _ = naming

    text = "from util import *\nprint(draw(7, False))\n"
    helper = "from math import *\n__all__ = list(['sin'])\n"

    write_tree(tmp_path, {"helpers.py": helper, "util.py": "from helpers import *\n" + _DRAW})

    assert fix(text, config, path=tmp_path / "demo.py").text == text


@pytest.mark.parametrize(
    ("exports", "shadows"),

    [
        ("__all__ = []\n__all__.append('draw')", True),
        ("__all__ = list(['draw'])", True),
        ("__all__ = ['draw']", True),
        ("__all__ = ['new']", False),
        ("__all__ = []", False),
        ("", False),
    ],
)
def test_a_star_import_can_export_a_dynamic_attribute(
    tmp_path: Path, naming: tuple[Config, str], exports: str, shadows: bool
) -> None:
    config, named = naming

    path = tmp_path / "demo.py"
    hook = "def __getattr__(name):\n    if name == 'draw': return new\n    raise AttributeError(name)\n"

    write_tree(tmp_path, {"override.py": _OTHER + hook + exports + "\n"})

    text = _DRAW + "from override import *\nprint(draw(7, False))\n"
    fixed = fix(text, config, path=path).text

    assert _run(path, text) == _run(path, fixed) == "(7, False)"
    assert fixed == (text if shadows else text.replace("7, False", named))
    assert fix(fixed, config, path=path).passes == 0


@pytest.mark.parametrize(
    "body",

    [
        "from helpers import *\n__all__ = list(['draw'])",
        "from helpers import *",
        "from helpers import __getattr__",
        "",
    ],
)
def test_a_dynamic_export_can_come_from_a_hook_or_a_star_import(
    tmp_path: Path, naming: tuple[Config, str], body: str
) -> None:
    config, _ = naming

    path = tmp_path / "demo.py"

    hook = """\
def __getattr__(name):
    if name == '__all__': return ['draw']
    if name == 'draw': return new
    raise AttributeError(name)
"""

    helper = _OTHER + hook + "__all__ = ['__getattr__']\n"

    write_tree(tmp_path, {"helpers.py": helper, "override.py": _OTHER + (body or hook) + "\n"})

    text = _DRAW + "from override import *\nprint(draw(7, False))\n"
    fixed = fix(text, config, path=path).text

    assert _run(path, text) == _run(path, fixed) == "(7, False)"
    assert fixed == text


_WRITES = [
    (False, "import util\n", "util.draw = new"),
    (False, "import util\ngroup = util\n", "group.draw = new"),
    (False, "import util as lib\ngroup = lib\n", "setattr(group, 'draw', new)"),
    (False, "import util\ngroup = util\nalias = group\n", "alias.draw = new"),
    (True, "value = globals().get('draw')\n", "globals()['draw'] = new"),
    (True, "value = globals().get('draw')\n", "globals().update(draw=new)"),
]


@pytest.mark.parametrize(("wildcard", "header", "change"), _WRITES)
def test_a_write_can_replace_an_imported_function(
    tmp_path: Path, naming: tuple[Config, str], wildcard: bool, header: str, change: str
) -> None:
    config, named = naming

    text = _CALL.replace("print", "from override import *\nprint") if wildcard else "import override\n" + _CALL
    plain = header + _OTHER
    patched = plain + change + "\n"
    path = tmp_path / "demo.py"
    projects = Projects()

    write_tree(tmp_path, {"demo.py": text, "util.py": _DRAW, "override.py": plain})

    for source in (plain, patched, plain):
        write_tree(tmp_path, {"override.py": source})
        lint(source, config, path=tmp_path / "override.py", projects=projects)

        expected = text.replace("7, False", named) if source == plain else text
        fixed = fix(text, config, path=path, projects=projects).text

        if source == patched:
            assert _run(path, fixed) == "(7, False)"

        assert fixed == expected
        assert fix(text, config, path=path).text == expected


@pytest.mark.parametrize("suffix", [".PY", ".Py"])
def test_the_import_suffix_follows_the_platform_but_the_stem_keeps_its_case(
    tmp_path: Path, naming: tuple[Config, str], suffix: str
) -> None:
    config, named = naming

    files = {"pyproject.toml": "", "util.py": _DRAW, "tools/__init__.py": "", "tools/demo.py": _CALL}
    path = tmp_path / "tools" / "demo.py"

    write_tree(tmp_path, {**files, f"tools/Util{suffix}": _OTHER + "draw = new\n"})

    assert fix(_CALL, config, path=path).text == _CALL.replace("7, False", named)

    (path.parent / f"Util{suffix}").rename(path.parent / f"util{suffix}")
    fixed = fix(_CALL, config, path=path).text

    if sys.platform == "win32":
        assert _run(path, fixed) == "(7, False)"
        assert fixed == _CALL
    else:
        assert fixed == _CALL.replace("7, False", named)


_MODULES = [
    ("override.PY", ""),
    ("override.Py", ""),
    ("override.py", "# coding: latin-1  café\n"),
    ("override.py", "# café\n# coding: latin-1\n"),
    ("override.py", "# coding: latin-1\n# café\n"),
]


@pytest.mark.parametrize(("filename", "header"), _MODULES)
def test_the_project_scans_a_replacement_in_every_importable_source(
    tmp_path: Path, naming: tuple[Config, str], filename: str, header: str
) -> None:
    config, named = naming

    text = "import override\n" + _CALL
    path = tmp_path / "demo.py"

    write_tree(tmp_path, {"demo.py": text, "util.py": _DRAW})

    for patch in ("", "util.draw = new\n"):
        source = header + "import util\n" + _OTHER + patch
        data = source.encode("latin-1")

        (tmp_path / filename).write_bytes(data)

        fixed = fix(text, config, path=path).text
        imported = sys.platform == "win32" or filename.endswith(".py")

        if imported and patch:
            assert _run(path, fixed) == "(7, False)"

        assert fixed == (text if patch and imported else text.replace("7, False", named))
        assert read_document(data).encode(source) == data


def test_a_decoding_failure_leaves_the_project_incomplete(tmp_path: Path, naming: tuple[Config, str]) -> None:
    config, _ = naming
    projects = Projects()

    write_tree(tmp_path, {"util.py": _DRAW, "demo.py": _CALL})
    (tmp_path / "override.py").write_bytes(b"# coding: unknown\nimport util\nutil.draw = new\n")

    assert fix(_CALL, config, path=tmp_path / "demo.py", projects=projects).text == _CALL
    assert projects.scan_gaps == {Reason.SCAN_INCOMPLETE}


@pytest.mark.parametrize("package", [False, True])
def test_a_new_saved_shadow_reaches_a_warm_caller(tmp_path: Path, naming: tuple[Config, str], package: bool) -> None:
    config, named = naming

    projects = Projects()
    path = tmp_path / "tools" / "demo.py"
    files = {"pyproject.toml": "", "util.py": _DRAW, "tools/demo.py": _CALL}

    if package:
        files["tools/__init__.py"] = ""

    write_tree(tmp_path, files)

    assert fix(_CALL, config, path=path, projects=projects).text == _CALL.replace("7, False", named)

    source = _OTHER + "draw = new\n"
    write_tree(tmp_path, {"tools/util.py": source})
    lint(source, config, path=path.parent / "util.py", projects=projects)

    fixed = fix(_CALL, config, path=path, projects=projects).text

    assert _run(path, fixed) == "(7, False)"
    assert fixed == fix(_CALL, config, path=path).text == _CALL


@pytest.mark.parametrize("unsaved", [False, True])
def test_a_saved_package_wins_over_a_module_in_other_indexes(
    tmp_path: Path, naming: tuple[Config, str], unsaved: bool
) -> None:
    config, named = naming

    projects = Projects()
    path = tmp_path / "tools" / "demo.py"
    package = tmp_path / "util" / "__init__.py"
    source = _OTHER + "draw = new\n"

    write_tree(tmp_path, {"pyproject.toml": "", "util.py": _DRAW, "tools/demo.py": _CALL})

    assert fix(_CALL, config, path=path, projects=projects).text == _CALL.replace("7, False", named)

    if unsaved:
        lint(source, config, path=package, projects=projects)

    write_tree(tmp_path, {"util/__init__.py": source})

    if not unsaved:
        lint(_DRAW + "x = 1\n", config, path=tmp_path / "util.py", projects=projects)
        lint(_CALL, config, path=path, projects=projects)

    lint(source, config, path=package, projects=projects)

    expected = _CALL.replace("7, False", named.replace("height", "smooth").replace("width", "x"))

    assert fix(_CALL, config, path=path, projects=projects).text == expected
    assert fix(_CALL, config, path=path).text == expected


@pytest.mark.parametrize("sibling", [False, True])
@pytest.mark.parametrize("initializer", ["__init__.py", "__INIT__.PY", "__Init__.Py", "__INIT__.py"])
def test_a_mixed_case_package_initializer_can_take_precedence_over_a_module(
    tmp_path: Path, naming: tuple[Config, str], initializer: str, sibling: bool
) -> None:
    config, named = naming

    path = tmp_path / "tools" / "demo.py"
    projects = Projects()
    source = "def draw(x, smooth): return x, smooth\n"
    files = {"pyproject.toml": "", "tools/demo.py": _CALL, "tools/util/other.py": ""}
    suffix = ".PY" if sys.platform == "win32" else ".py"
    filename = f"tools/util{suffix}" if sibling else "util.py"

    write_tree(tmp_path, {**files, filename: _DRAW})

    assert fix(_CALL, config, path=path, projects=projects).text == _CALL.replace("7, False", named)

    package = path.parent / "util" / initializer
    package.write_text(source, encoding="utf-8")
    lint(source, config, path=package, projects=projects)

    loadable = (package.parent / "__init__.py").is_file()

    if loadable:
        replacement = named.replace("height", "smooth").replace("width", "x")
        expected = _CALL.replace("7, False", replacement) if sibling else _CALL
    else:
        expected = _CALL.replace("7, False", named)

    fresh = fix(_CALL, config, path=path).text
    warm = fix(_CALL, config, path=path, projects=projects).text

    assert (fresh, warm) == (expected, expected)

    if loadable:
        assert _run(path, warm) == "(7, False)"


@pytest.mark.parametrize("imported", ["M", "*"])
@pytest.mark.parametrize("change", ["alias.Group = Fake", "setattr(alias, 'Group', Fake)"])
def test_a_star_supplied_alias_can_replace_a_method_owner(
    tmp_path: Path, naming: tuple[Config, str], imported: str, change: str
) -> None:
    config, named = naming

    projects = Projects()
    path = tmp_path / "demo.py"
    models = _MODELS + _MODELS.replace("Group", "Other")
    fake = _MODELS.replace("Group", "Fake").replace("width", "x").replace("height", "smooth")
    header = f"from bridge import {imported}\n" + fake + "class Local: pass\n"
    text = "import models, override\nprint(models.Group.draw(7, False), models.Other.draw(7, False))\n"

    write_tree(tmp_path, {"demo.py": text, "models.py": models, "bridge.py": "import models as M\n"})

    for alias in ("Local", "M", "Local"):
        source = header + f"alias = {alias}\n{change}\n"
        write_tree(tmp_path, {"override.py": source})
        lint(source, config, path=tmp_path / "override.py", projects=projects)

        expected = text.replace("Other.draw(7, False)", f"Other.draw({named})")

        if alias == "Local":
            expected = text.replace("7, False", named)

        fresh = fix(text, config, path=path).text
        warm = fix(text, config, path=path, projects=projects).text

        assert _run(path, warm) == "(7, False) (7, False)"
        assert (fresh, warm) == (expected, expected)


@pytest.mark.parametrize("package", [False, True])
def test_a_script_probes_each_initializer_only_once(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, package: bool
) -> None:
    path = tmp_path / "tools" / "demo.py"
    directory = path.parent / "util"

    directory.mkdir(parents=True)

    if package:
        (directory / "__init__.py").write_bytes(b"")

    index = SourceIndex([tmp_path])
    probes: list[str] = []
    is_file = Path.is_file

    def counted(file: Path) -> bool:
        if file.parent == directory:
            probes.append(file.name)

        return is_file(file)

    monkeypatch.setattr(Path, "is_file", counted)

    for _ in range(12):
        assert index.script_shadows(path, "util") is package

    assert "__init__.py" in probes
    assert len(probes) == len(set(probes))


@pytest.mark.parametrize("first", ["demo.py", "tools/demo.py"])
def test_a_star_import_can_supply_a_patch_target_only_beside_one_script(
    tmp_path: Path, naming: tuple[Config, str], first: str
) -> None:
    config, named = naming

    projects = Projects()
    text = "import models, override\nmodels.Group.draw(7, False)\n"
    override = "class M: pass\nfrom bridge import *\nalias = M\nalias.Group = None\n"

    files = {
        "pyproject.toml": "",
        "demo.py": text,
        "tools/demo.py": text,
        "tools/__init__.py": "",
        "models.py": _MODELS,
        "override.py": override,
        "bridge.py": "",
        "tools/bridge.py": "import models as M\n",
    }

    write_tree(tmp_path, files)

    for script in (first, "tools/demo.py", "demo.py"):
        expected = text if script == "tools/demo.py" else text.replace("7, False", named)
        assert fix(text, config, path=tmp_path / script, projects=projects).text == expected
