"""Calls whose positional arguments a class or a replacement can observe."""

from __future__ import annotations

import ast
import sys
import textwrap

from pathlib import Path
from types import ModuleType
from unittest.mock import patch as patch_module

import pytest

from nickelony_stanza import Config, fix, lint
from nickelony_stanza.analysis.projects import Projects
from nickelony_stanza.cli import run
from nickelony_stanza.flake8_plugin import StanzaChecker
from tests.helpers import run_module

_RULES = Config.create("none", enable=["ZA3501", "ZA3502"])


def _module(root: Path, monkeypatch: pytest.MonkeyPatch, name: str, text: str) -> None:
    """Gives the resolver and the interpreter the same fixture without importing project files."""
    (root / f"{name}.py").write_text(text, encoding="utf-8")
    module = ModuleType(name)
    monkeypatch.setitem(sys.modules, name, module)
    exec(compile(text, f"{name}.py", "exec", dont_inherit=True), vars(module))


def _check(text: str, expected: str, path: Path | None = None) -> None:
    before = run_module(text)["result"]
    fixed = fix(text, _RULES, path=path).text

    assert run_module(fixed)["result"] == before
    assert fixed == expected
    assert lint(fixed, _RULES, path=path) == []


@pytest.mark.parametrize(
    ("field", "named"),

    [
        ("pad: int = option()", False),
        ("pad: int = hidden", False),
        ("pad: int = 3\n    if True: pad = hidden", False),
        ("pad: int\n    pad, _ = hidden, None", False),
        ("pad: Fixed = 3", False),
        ("(pad): int = 3", True),
        ("pad: ClassVar[int] = 3", True),
        ("pad: int = field(default=3, kw_only=True)", True),
        ("pad: int = field(default=3, init=False)", True),
    ],
)
def test_a_dataclass_keeps_each_value_in_its_field(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, field: str, named: bool
) -> None:
    models = f"""\
from dataclasses import dataclass, field
from typing import ClassVar
def option():
    return field(default=3, kw_only=True)
hidden = field(default=3, init=False)
Fixed = ClassVar[int]
@dataclass
class Size:
    {field}
    w: int = 0
    h: int = 0
    x: int = 0
    y: int = 0
"""

    _module(tmp_path, monkeypatch, "models", models)

    text = "from models import Size\ns = Size(1, 2, 3, 4)\nresult = (s.pad, s.w, s.h, s.x, s.y)\n"
    expected = text.replace("1, 2, 3, 4", "w=1, h=2, x=3, y=4") if named else text

    assert run_module(text)["result"] == (3, 1, 2, 3, 4)
    _check(text, expected, tmp_path / "main.py")


@pytest.mark.parametrize(
    ("definition", "observed"),

    [
        (
            "from dataclasses import dataclass\n@dataclass\nclass Failure(Exception):\n    reason: str\n    retry: bool\n",
            "args",
        ),

        (
            "class Failure(ValueError):\n    def __init__(self, reason, retry):\n        self.seen = self.args\n        super().__init__(reason)\n",
            "seen",
        ),
    ],
)
def test_exception_arguments_stay_positional_in_every_host(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, definition: str, observed: str
) -> None:
    monkeypatch.chdir(tmp_path)
    Path("pyproject.toml").write_text('[tool.stanza]\nlevel = "stanza"\n', encoding="utf-8")
    _module(tmp_path, monkeypatch, "models", definition)

    path = tmp_path / "main.py"
    text = f'from models import Failure\n\nresult = Failure("missing", True).{observed}\n'

    path.write_text(text, encoding="utf-8")

    assert run_module(text)["result"] == ("missing", True)
    _check(text, text, path)

    monkeypatch.setattr("nickelony_stanza.flake8_plugin._load_default_config", lambda: Config.create("stanza"))
    checker = StanzaChecker(ast.parse(text), text.splitlines(keepends=True), str(path))
    assert not any(message.startswith("ZA35") for _, _, message, _ in checker.run())

    for command in (["check"], ["fix"], ["format", "--formatter", "none"]):
        assert run([*command, str(path)]) == 0
        assert path.read_text(encoding="utf-8") == text


_ENTRY = "class Entry:\n    def __init__(self, key, active): self.value = (key, active)\n"


@pytest.mark.parametrize("local", [False, True])
@pytest.mark.parametrize(
    "body",

    [
        "Entry.__init__ = replacement\nresult = Entry(5, True).value\n",
        "with patch.object(Entry, '__init__', replacement):\n    result = Entry(5, True).value\n",
        "with patch('models.Entry.__init__', return_value=None) as called:\n    Entry(5, True)\n    called.assert_called_once_with(5, True)\n    result = called.call_args\n",
    ],
)
def test_a_replaced_constructor_keeps_its_positional_arguments(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, local: bool, body: str
) -> None:
    if local:
        header = _ENTRY
        body = body.replace("patch('models.Entry.__init__'", "patch.object(Entry, '__init__'")
    else:
        _module(tmp_path, monkeypatch, "models", _ENTRY)
        header = "from models import Entry\n"

    text = (
        "from unittest.mock import patch\n"
        + header
        + "def replacement(self, key, ready): self.value = (key, ready)\n"
        + body
    )

    text += "class Other:\n    def __init__(self, key, active): pass\nOther(5, True)\n"
    _check(text, text.replace("Other(5, True)", "Other(5, active=True)"), tmp_path / "main.py")


def test_a_patch_on_an_intermediate_import_name_reaches_the_caller(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    _module(tmp_path, monkeypatch, "models", _ENTRY)
    _module(tmp_path, monkeypatch, "bridge", "from models import Entry as Item\n")

    text = """\
from unittest.mock import patch
double = patch("bridge.Item")
called = double.start()
from bridge import Item as Row
double.stop()
Row(5, True)
called.assert_called_once_with(5, True)
result = called.call_args
"""

    _check(text, text, tmp_path / "main.py")


def test_a_class_subscription_can_return_another_callable() -> None:
    text = """\
class Base:
    def __class_getitem__(cls, item):
        return lambda key, ready: (key, ready)
class Entry(Base):
    def __init__(self, key, active): pass
result = Entry[int](5, True)
Entry(5, True)
"""

    _check(text, text.replace("\nEntry(5, True)", "\nEntry(5, active=True)"))


@pytest.mark.parametrize(
    ("method", "call"),

    [
        ("def __new__(cls):", "Entry()"),
        ("def __class_getitem__(cls, key):", "Entry[int]"),
        ("@classmethod\n    def create(cls):", "Entry.create()"),
    ],
)
def test_an_implicit_class_receiver_reads_an_unbound_method(method: str, call: str) -> None:
    text = f"""\
class Entry:
    def draw(self, active, extra=False): return (self, active, extra)
    {method}
        return cls.draw(5, True)
result = {call}
"""

    _check(text, text.replace("draw(5, True)", "draw(5, active=True)"))


@pytest.mark.parametrize(
    "body",

    [
        "C = Parent\nreturn super(C, self).draw(5, True)",
        "def change():\n    nonlocal self\n    self = Base()\nchange()\nreturn self.draw(5, True)",
    ],
)
def test_a_shadowed_class_or_reassigned_receiver_changes_the_method(body: str) -> None:
    text = (
        """\
class Base:
    def draw(self, key, ready): return (key, ready)
class Parent(Base):
    def draw(self, key, active): return (key, active)
class C(Parent):
    def run(self):
"""
        + textwrap.indent(body, "        ")
        + "\nresult = C().run()\n"
    )

    _check(text, text)


@pytest.mark.parametrize("stub", [False, True])
@pytest.mark.parametrize("via", ["markers", "bridge", "repeated"])
def test_an_imported_type_alias_can_remove_a_field(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, via: str, stub: bool
) -> None:
    if stub:
        (tmp_path / "markers.pyi").write_text("from typing import ClassVar\nFixed = ClassVar[int]\n", encoding="utf-8")

    _module(tmp_path, monkeypatch, "markers", "from typing import ClassVar\nFixed = ClassVar[int]\n")
    _module(tmp_path, monkeypatch, "bridge", "from markers import Fixed\n")
    _module(tmp_path, monkeypatch, "repeated", "from markers import Fixed\nfrom markers import Fixed\n")

    models = f"""\
from dataclasses import dataclass
from {via} import Fixed
@dataclass
class Entry:
    pad: Fixed = 3
    key: int = 0
    active: bool = False
"""

    _module(tmp_path, monkeypatch, "models", models)
    text = "from models import Entry\nresult = Entry(5, True).active\n"
    _check(text, text, tmp_path / "main.py")


@pytest.mark.parametrize(
    "patch",

    [
        "with patch('bridge.Item.__init__', replacement):",
        "from unittest.mock import patch as mock_patch\nwith mock_patch.object(Entry, '__init__', replacement):",
        "from unittest.mock import patch as mock_patch\nwith mock_patch('models.Entry.__init__', replacement):",
        "with patch(new=replacement, create=False, target='models.Entry.__init__'):",
        "with patch.multiple(Entry, __init__=replacement):",
        "p = patch.object\nwith p(Entry, '__init__', replacement):",
        "p = patch.multiple\nwith p(Entry, __init__=replacement):",
        "p = patch\nreplace = p.multiple\nwith replace(Entry, __init__=replacement):",
        "import bridge\nbridge.p = patch.object\nwith bridge.p(Entry, '__init__', replacement):",
        "p = patch\nwith p.object(Entry, '__init__', replacement):",
        "with patch.multiple(Entry, **{'__init__': replacement}):",
        "import bridge\nbridge.K = Entry\nwith patch.object(bridge.K, '__init__', replacement):",
        "Alias = Entry\nwith patch.object(Alias, '__init__', replacement):",
        "with patch.object(attribute='__init__', target=Entry, new=replacement):",
        "from models import Entry as Alias\nwith patch.object(Alias, '__init__', replacement):",
    ],
)
def test_a_subclass_inherits_a_replaced_initializer(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, patch: str
) -> None:
    _module(tmp_path, monkeypatch, "models", _ENTRY)
    _module(tmp_path, monkeypatch, "bridge", "from models import Entry as Item\n")

    text = f"""\
from unittest.mock import patch
from models import Entry
class Child(Entry): pass
def replacement(self, key, ready): self.value = (key, ready)
{patch}
    result = Child(5, True).value
"""

    _check(text, text, tmp_path / "main.py")


def test_an_inner_write_to_a_different_self_leaves_the_method_bound() -> None:
    text = """\
class Entry:
    def draw(self, key, active): return (key, active)
    def run(self):
        def outer(self):
            def change():
                nonlocal self
                self = None
            change()
        outer(None)
        return self.draw(5, True)
result = Entry().run()
"""

    _check(text, text.replace("draw(5, True)", "draw(5, active=True)"))


@pytest.mark.parametrize(
    ("base", "annotation", "postponed", "fields"),

    [
        ("field(default=3, kw_only=True)", "int", False, None),
        ("option()", "int", False, None),
        ("3\nBase.pad = hidden", "int", False, None),
        ("3\nimport builtins\nbuiltins.setattr(Base, 'pad', hidden)", "int", False, None),
        ("3\nsetattr(Base, 'pad', hidden)", "int", False, None),
        ("3", "int", False, "pad=1, w=2, h=3, x=4"),
        ("3", '"ClassVar[int]"', True, "pad=1, w=2, h=3, x=4"),
        ("3", '"ClassVar[int]"', False, "w=1, h=2, x=3, y=4"),
        ("3", "ClassVar[int]", True, "w=1, h=2, x=3, y=4"),
        ("3", "bridge.ClassVar[int]", True, None),
        ("3", '"bridge.ClassVar[int]"', False, None),
        ("3", '"(ClassVar[int])"', False, None),
        ("3", "ClassVar[int] | None", True, None),
        ("3", "int | None", True, "pad=1, w=2, h=3, x=4"),
        ("3", "typing.ClassVar[int]", True, "w=1, h=2, x=3, y=4"),
        ("3", '"typing.ClassVar[int]"', False, "w=1, h=2, x=3, y=4"),
        ("3", "bridge.ClassVar[int]", False, "w=1, h=2, x=3, y=4"),
        ("3", "(ClassVar[int] if True else int)", False, None),
        ("3", "(ClassVar[int], int)[0]", False, None),
        ("3", "__CV", False, None),
    ],
)
def test_a_generated_constructor_checks_inherited_defaults_and_evaluated_annotations(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, base: str, annotation: str, postponed: bool, fields: str | None
) -> None:
    _module(tmp_path, monkeypatch, "bridge", "from typing import ClassVar\n")

    future = "from __future__ import annotations\n" if postponed else ""

    models = f"""\
{future}import bridge
import typing
from dataclasses import dataclass, field
from typing import ClassVar, ClassVar as __CV
_Size__CV = int
def option(): return field(default=3, kw_only=True)
hidden = option()
class Base:
    pad = {base}
@dataclass
class Size(Base):
    pad: {annotation}
    w: int = 0
    h: int = 0
    x: int = 0
    y: int = 0
"""

    _module(tmp_path, monkeypatch, "models", models)
    text = "from models import Size\ns = Size(1, 2, 3, 4)\nresult = (s.pad, s.w, s.h, s.x, s.y)\n"
    _check(text, text.replace("1, 2, 3, 4", fields) if fields else text, tmp_path / "main.py")


@pytest.mark.parametrize(
    ("target", "named"),

    [
        ("patch.object(Base, 'pad', hidden)", False),
        ("patch('models.Base.pad', hidden)", False),
        ("patch.multiple(Base, pad=hidden)", False),
        ("p(Base, 'pad', hidden)", False),
        ("patch.object(Base, 'extra', hidden)", True),
    ],
)
def test_a_patch_can_change_which_inherited_fields_take_positional_arguments(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, target: str, named: bool
) -> None:
    models = f"""\
from dataclasses import dataclass, field
from unittest.mock import patch
class Base:
    pad = 3
    extra = 0
hidden = field(default=3, kw_only=True)
p = patch.object
manager = {target}
manager.start()
@dataclass
class Size(Base):
    pad: int
    w: int = 0
    h: int = 0
    x: int = 0
    y: int = 0
manager.stop()
"""

    _module(tmp_path, monkeypatch, "models", models)
    text = "from models import Size\ns = Size(1, 2, 3, 4)\nresult = (s.pad, s.w, s.h, s.x, s.y)\n"
    assert run_module(text)["result"] == ((1, 2, 3, 4, 0) if named else (3, 1, 2, 3, 4))
    expected = text.replace("1, 2, 3, 4", "pad=1, w=2, h=3, x=4") if named else text
    _check(text, expected, tmp_path / "main.py")


def test_a_patch_from_outside_the_roots_applies_to_each_import_only_for_its_caller(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    root = tmp_path / "src"
    root.mkdir()
    monkeypatch.syspath_prepend(str(root))

    _module(root, monkeypatch, "models", _ENTRY)
    _module(root, monkeypatch, "bridge", "from models import Entry as Item\n")

    (root / "facade.py").write_text("from bridge import Item as Row\n", encoding="utf-8")

    text = """\
from unittest.mock import patch
double = patch("bridge.Item")
called = double.start()
from facade import Row as R
double.stop()
R(5, True)
called.assert_called_once_with(5, True)
"""

    clean = "from facade import Row as R\nR(5, True)\n"
    projects = Projects([root])
    path = tmp_path / "patched.py"
    other = tmp_path / "other.py"

    path.write_text(text, encoding="utf-8")
    other.write_text(clean, encoding="utf-8")

    for code in (text, fix(text, _RULES, path=path, projects=projects).text):
        with patch_module.dict(sys.modules):
            run_module(code)

    assert not lint(text, _RULES, path=path, projects=projects)
    assert fix(clean, _RULES, path=other, projects=projects).text == clean.replace("True", "active=True")


@pytest.mark.parametrize("receiver", ["Entry[int]", "Child"])
def test_a_patched_subscription_changes_a_class_qualifier_or_base(receiver: str) -> None:
    text = f"""\
class Entry:
    @staticmethod
    def draw(key, active): return (key, active)
class Other:
    @staticmethod
    def draw(key, ready): return (key, ready)
Entry.__class_getitem__ = classmethod(lambda cls, t: Other)
class Child(Entry[int]): pass
result = {receiver}.draw(5, True)
Entry.draw(5, True)
"""

    _check(text, text.replace("\nEntry.draw(5, True)", "\nEntry.draw(5, active=True)"))


def test_a_patched_base_does_not_change_another_callers_cached_order(tmp_path: Path) -> None:
    root = tmp_path / "src"
    root.mkdir()

    models = """\
from typing import Generic, TypeVar
T = TypeVar("T")
class Entry(Generic[T]):
    @staticmethod
    def draw(key, active): return key, active
"""

    (root / "models.py").write_text(models, encoding="utf-8")
    (root / "child.py").write_text("from models import Entry\nclass Child(Entry[int]): pass\n", encoding="utf-8")

    clean = "from child import Child\nChild.draw(5, True)\n"
    patched = "from models import Entry\nEntry.__class_getitem__ = replacement\n" + clean
    projects = Projects([root])

    for stem, text in [("clean", clean), ("patched", patched), ("clean", clean)]:
        path = tmp_path / f"{stem}.py"
        path.write_text(text, encoding="utf-8")
        findings = lint(text, _RULES, path=path, projects=projects)
        assert [finding.code for finding in findings] == (["ZA3502"] if text == clean else [])


def _check_pair(root: Path, first: str | None, second: str) -> None:
    text = "from models import Size\nresult = vars(Size(1, 2, 3, 4)), vars(Size(1, True))\n"
    expected = text.replace("1, 2, 3, 4", first).replace("True", second + "=True") if first else text

    _check(text, expected, root / "main.py")


@pytest.mark.parametrize("reverse", [False, True])
@pytest.mark.parametrize(
    "override",
    ["int = field(default=0, kw_only=True)", "int = field(default=0, init=False)", "ClassVar[int] = 0", "int = 0"],
)
def test_a_diamond_includes_the_fields_each_branch_inherits(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, override: str, reverse: bool
) -> None:
    models = f"""\
from dataclasses import dataclass, field
from typing import ClassVar
@dataclass
class Base:
    flags: int = 0
@dataclass
class Left(Base):
    width: int = 0
@dataclass
class Right(Base):
    flags: {override}
    height: int = 0
@dataclass
class Size({"Right, Left" if reverse else "Left, Right"}):
    dx: int = 0
    dy: int = 0
"""

    _module(tmp_path, monkeypatch, "models", models)

    if not reverse:
        _check_pair(tmp_path, "flags=1, height=2, width=3, dx=4", "height")
    elif override == "int = 0":
        _check_pair(tmp_path, "flags=1, width=2, height=3, dx=4", "width")
    else:
        _check_pair(tmp_path, "width=1, height=2, dx=3, dy=4", "height")


def test_private_dataclass_fields_stay_distinct_and_positional(tmp_path: Path, monkeypatch: pytest.MonkeyPatch) -> None:
    models = """\
from dataclasses import dataclass
@dataclass
class Base:
    __secret: int = 0
@dataclass
class Size(Base):
    __secret: int = 0
    w: int = 0
    h: int = 0
    x: int = 0
"""

    _module(tmp_path, monkeypatch, "models", models)
    text = "from models import Size\nresult = vars(Size(1, 2, 3, 4)), vars(Size(1, 2, True))\n"
    _check(text, text.replace("3, 4", "w=3, h=4").replace("True", "w=True"), tmp_path / "main.py")


@pytest.mark.parametrize(
    ("imports", "late", "named"),

    [
        ("", "from typing import ClassVar", False),
        ("from typing import ClassVar\nfrom shadow import *", "", False),
        ("from markers import ClassVar", "", False),
        ("from plain import *\nfrom shadow import *", "", False),
        ("from plain import *", "", True),
        ("from typing import ClassVar", "from shadow import *", True),
        ("from typing import ClassVar", "", True),
        ("from shadow import *\nfrom typing import ClassVar", "", True),
    ],
)
def test_a_marker_must_be_known_when_the_class_is_decorated(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, imports: str, late: str, named: bool
) -> None:
    _module(tmp_path, monkeypatch, "shadow", "ClassVar = int\n")
    _module(tmp_path, monkeypatch, "plain", "from typing import ClassVar\n")
    _module(tmp_path, monkeypatch, "markers", "from typing import ClassVar\n")

    (tmp_path / "markers.pyi").write_text("from typing import ClassVar as ClassVar\n", encoding="utf-8")

    models = f"""\
from dataclasses import dataclass
{imports}
@dataclass
class Size:
    pad: 'ClassVar[int]' = 3
    w: int = 0
    h: int = 0
    x: int = 0
    y: int = 0
{late}
"""

    _module(tmp_path, monkeypatch, "models", models)
    _check_pair(tmp_path, "w=1, h=2, x=3, y=4" if named else None, "h")


@pytest.mark.parametrize("marker", ["\uff23lassVar", "typing.\uff23lassVar", "\uff54yping.ClassVar"])
def test_a_string_marker_keeps_its_spelling(tmp_path: Path, monkeypatch: pytest.MonkeyPatch, marker: str) -> None:
    models = f"""\
import typing
from typing import ClassVar
from dataclasses import dataclass
@dataclass
class Size:
    pad: '{marker}[int]' = 10
    w: int = 0
    h: int = 0
    x: int = 0
    y: int = 0
"""

    _module(tmp_path, monkeypatch, "models", models)
    _check_pair(tmp_path, None, "h")

    _module(tmp_path, monkeypatch, "models", "from __future__ import annotations\n" + models)
    _check_pair(tmp_path, "pad=1, w=2, h=3, x=4", "w")


@pytest.mark.parametrize("imported", ["from markers import Marker", "from markers import *", "Marker = markers.Marker"])
@pytest.mark.parametrize("write", ["markers.Marker = int", "setattr(markers, 'Marker', int)", "markers.Unknown = int"])
@pytest.mark.parametrize("via", ["models", "bridge", "patcher"])
def test_an_imported_marker_can_be_replaced_before_decoration(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, imported: str, write: str, via: str
) -> None:
    _module(tmp_path, monkeypatch, "markers", "from typing import ClassVar as Marker\n")

    if via == "patcher":
        _module(tmp_path, monkeypatch, "patcher", f"import markers\n{write}\n")

    imports = f"import markers\n{'import patcher' if via == 'patcher' else write}\n{imported}"

    if via == "bridge":
        _module(tmp_path, monkeypatch, "bridge", imports + "\n")
        imports = "from bridge import Marker as Flag"

    models = f"""\
from dataclasses import dataclass
{imports}
@dataclass
class Size:
    pad: '{"Flag" if via == "bridge" else "Marker"}[int]' = 3
    w: int = 0
    h: int = 0
    x: int = 0
    y: int = 0
"""

    _module(tmp_path, monkeypatch, "models", models)
    _check_pair(tmp_path, "w=1, h=2, x=3, y=4" if "Unknown" in write else None, "h")


def test_a_marker_write_outside_the_roots_affects_only_its_caller(tmp_path: Path) -> None:
    root = tmp_path / "src"
    root.mkdir()
    (root / "markers.py").write_text("from typing import ClassVar as Marker\n", encoding="utf-8")

    models = """\
from dataclasses import dataclass
from markers import *
@dataclass
class Size:
    pad: 'Marker[int]' = 3
    w: int = 0
    h: int = 0
"""

    (root / "models.py").write_text(models, encoding="utf-8")

    projects = Projects([root])
    clean = "from models import Size\nSize(1, True)\n"
    patched = "import markers\nmarkers.Marker = int\n" + clean

    for stem, text in [("clean", clean), ("patched", patched), ("clean", clean)]:
        path = tmp_path / f"{stem}.py"
        path.write_text(text, encoding="utf-8")
        expected = clean.replace("True", "h=True") if text == clean else patched
        assert fix(text, _RULES, path=path, projects=projects).text == expected


@pytest.mark.parametrize(
    "write",

    [
        "Base.pad = hidden",
        "setattr(Base, 'pad', hidden)",
        "manager = patch.object(Base, 'pad', hidden)\nmanager.start()",
        "Base.extra = hidden",
    ],
)
def test_a_third_module_can_replace_an_inherited_default(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch, write: str
) -> None:
    _module(tmp_path, monkeypatch, "base", "class Base:\n    pad = 3\n")

    bridge = f"""\
from base import Base
from dataclasses import field
from unittest.mock import patch
hidden = field(default=3, kw_only=True)
{write}
"""

    _module(tmp_path, monkeypatch, "bridge", bridge)

    models = """\
from dataclasses import dataclass
from bridge import Base
@dataclass
class Size(Base):
    pad: int
    w: int = 0
    h: int = 0
    x: int = 0
    y: int = 0
"""

    try:
        _module(tmp_path, monkeypatch, "models", models)
        _check_pair(tmp_path, "pad=1, w=2, h=3, x=4" if "extra" in write else None, "w")
    finally:
        if "manager" in write:
            vars(sys.modules["bridge"])["manager"].stop()


def test_an_edit_to_an_intermediate_module_invalidates_inherited_defaults(tmp_path: Path) -> None:
    root = tmp_path / "src"
    root.mkdir()

    projects = Projects([root])
    clean = "from base import Base\n"
    patched = clean + "from dataclasses import field\nBase.pad = field(default=3, kw_only=True)\n"

    models = """\
from dataclasses import dataclass
from bridge import Base
@dataclass
class Size(Base):
    pad: int
    w: int = 0
    h: int = 0
"""

    (root / "base.py").write_text("class Base:\n    pad = 3\n", encoding="utf-8")
    (root / "models.py").write_text(models, encoding="utf-8")
    (root / "bridge.py").write_text(clean, encoding="utf-8")

    text = "from models import Size\nSize(1, True)\n"
    call = tmp_path / "caller.py"

    call.write_text(text, encoding="utf-8")
    other = tmp_path / "other.py"
    other.write_text(patched + text, encoding="utf-8")

    for version in (clean, patched, clean):
        lint(version, _RULES, path=root / "bridge.py", projects=projects)
        assert fix(patched + text, _RULES, path=other, projects=projects).text == patched + text
        expected = text if version == patched else text.replace("True", "w=True")
        assert fix(text, _RULES, path=call, projects=projects).text == expected


def test_a_marker_beside_a_script_can_hide_a_class_variable(tmp_path: Path) -> None:
    (tmp_path / "pyproject.toml").write_text("", encoding="utf-8")
    (tmp_path / "tools").mkdir()
    (tmp_path / "tools" / "flags.py").write_text("Marker = list\n", encoding="utf-8")
    (tmp_path / "flags.py").write_text("from typing import ClassVar as Marker\n", encoding="utf-8")

    models = """\
from dataclasses import dataclass
from flags import Marker
@dataclass
class Size:
    pad: Marker[int] = 3
    w: int = 0
    h: int = 0
"""

    (tmp_path / "models.py").write_text(models, encoding="utf-8")

    text = "from models import Size\nSize(1, True)\n"
    main = tmp_path / "main.py"
    script = tmp_path / "tools" / "script.py"

    main.write_text(text, encoding="utf-8")
    script.write_text(text, encoding="utf-8")
    projects = Projects()

    for path in (main, script, main):
        expected = text if path == script else text.replace("True", "h=True")
        assert fix(text, _RULES, path=path, projects=projects).text == expected


def test_a_receiver_needs_a_direct_class_even_after_a_reparse(tmp_path: Path) -> None:
    body = "class Worker:\n    def draw(self, a, b, c, d): pass\n    def run(self): self.draw(1, 2, 3, 4)\n"
    path = tmp_path / "main.py"

    path.write_text(body, encoding="utf-8")

    projects = Projects([tmp_path])
    config = Config.create("none", enable=["ZA3501"])

    assert len(lint(body, config, path=path, projects=projects)) == 1
    assert len(lint("\n\n" + body, config, path=path, projects=projects)) == 1

    conditional = "if True:\n" + textwrap.indent(body, "    ")
    assert lint(conditional, config, path=path, projects=projects) == []
