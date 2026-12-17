"""Opt-in initialization, receiver and unpacking groups."""

from __future__ import annotations

import pytest

from nickelony_stanza import Config, Options, fix
from nickelony_stanza.config import ConfigError, config_from_table
from tests.helpers import fix_with


def test_a_standalone_initialization_keeps_its_first_receiver_call() -> None:
    source = "def f():\n    log()\n\n    item = Item()\n\n    item.first()\n    item.second()\n"
    expected = source.replace("    item = Item()\n\n", "    item = Item()\n")

    assert fix_with(source, "ZA3062") == expected
    assert fix_with(expected, "ZA3062") == expected


@pytest.mark.parametrize("prefix", ["    log()\n", ""])
def test_initializations_respect_their_upper_stanza_boundary(prefix: str) -> None:
    source = "def f():\n" + prefix + "    item = Item()\n\n    item.first()\n    finish()\n"
    expected = source if prefix else source.replace("    item = Item()\n\n", "    item = Item()\n")

    assert fix_with(source, "ZA3062") == expected


@pytest.mark.parametrize("above", ["", "\n", "    # note\n"])
def test_an_initialization_below_a_function_docstring_opens_the_body(above: str) -> None:
    docstring = '    """Doc."""\n'
    source = f"def f():\n{docstring}{above}    item = Item()\n\n    item.first()\n    finish()\n"
    expected = source.replace("    item = Item()\n\n", "    item = Item()\n")

    assert fix_with(source, "ZA3062") == expected


def test_an_initialization_below_a_class_docstring_stays_a_member_of_the_class() -> None:
    source = 'class A:\n    """Doc."""\n    item = Item()\n\n    item.first()\n'
    assert fix_with(source, "ZA3062") == source


@pytest.mark.parametrize(
    "call",

    [
        "item.open().first()",
        "item.open().open().first()",
        "await item.load().json()",
        "(await item.load()).json()",
        "await (await item.load())",
        "(await (await item.load())).json()",
        "item.assert_ready()",
    ],
)
def test_a_single_line_chain_from_the_bound_name_joins_its_initialization(call: str) -> None:
    source = "async def f():\n    log()\n\n    item = Item()\n\n    " + call + "\n    finish()\n"
    expected = source.replace("    item = Item()\n\n", "    item = Item()\n")

    assert fix_with(source, "ZA3062") == expected
    assert fix_with(expected, "ZA3062") == expected


@pytest.mark.parametrize(
    "call",

    [
        "other.first()",
        "item.child.first()",
        "item.first(\n        1,\n    )",
        "# note\n    item.first()",
        "item.open(\n        1,\n    ).first()",
        "item.open() \\\n        .first()",
        "item[0].first()",
        "item.child.open().first()",
        "item.expect().to_equal(5)",
        "(await item.open()).assert_ready()",
        "(await item.expect()).first()",
        "(await item.open()).first().expect()",
    ],
)
def test_unrelated_or_multiline_calls_keep_the_gap(call: str) -> None:
    source = "async def f():\n    log()\n\n    item = Item()\n\n    " + call + "\n    finish()\n"
    assert fix_with(source, "ZA3062") == source


@pytest.mark.parametrize(
    ("name", "call", "joins"),

    [
        ("item", "item.check()", True),
        ("item", "item.check().first()", False),
        ("item", "item.open().check()", False),
        ("expect", "expect.open().first()", True),
        ("check", "check.open().first()", True),
    ],
)
def test_a_chain_keeps_its_gap_when_a_called_name_is_an_assertion_or_guard_root(
    name: str, call: str, joins: bool
) -> None:
    source = f"def f():\n    log()\n\n    {name} = Item()\n\n    {call}\n    finish()\n"
    expected = source.replace(" = Item()\n\n", " = Item()\n") if joins else source

    assert fix_with(source, "ZA3062", options=Options(guard_roots=("check",))) == expected


@pytest.mark.parametrize(
    ("call", "joins"),

    [
        ("item.that()", True),
        ("item.a().that()", False),
        ("item.that().a()", False),
        ("item.a().b()", True),
    ],
)
def test_a_dotted_root_pattern_matches_the_path_up_to_a_link_of_the_chain(call: str, joins: bool) -> None:
    source = f"def f():\n    log()\n\n    item = Item()\n\n    {call}\n    finish()\n"
    expected = source.replace(" = Item()\n\n", " = Item()\n") if joins else source

    assert fix_with(source, "ZA3062", options=Options(assertion_roots=("*.that",))) == expected


@pytest.mark.parametrize(
    "call",
    ["(await item.a()).should()", "(await (await item.a())).should()", "await (await item.a().should())"],
)
@pytest.mark.parametrize("root", ["should", "item.a.should"])
def test_awaits_in_a_chain_preserve_assertion_and_guard_roots(call: str, root: str) -> None:
    source = f"async def f():\n    item = Item()\n    {call}\n    assert ready\n    finish()\n"
    expected = source.replace("Item()\n", "Item()\n\n").replace("ready\n", "ready\n\n")
    assertions = Options(assertion_roots=(root,))
    guards = Options(guard_roots=(root,))

    assert fix_with(source, "ZA3005", options=assertions) == expected
    assert fix_with(expected, "ZA3062", options=assertions) == expected
    assert fix_with(expected, "ZA3062", options=guards) == expected

    guard = f"async def f():\n    {call}\n    done()\n    finish()\n"
    assert fix_with(guard, "ZA3012", options=guards) == guard.replace("    done()", "\n    done()")


def test_receiver_roots_join_sync_and_awaited_calls_in_one_run() -> None:
    source = "async def f(self, cart):\n    log()\n    self.db.add(cart)\n\n    await self.db.flush()\n    await self.db.refresh(cart)\n    finish()\n"

    expected = source.replace("    self.db.add(cart)\n\n", "\n    self.db.add(cart)\n").replace(
        "    finish()", "\n    finish()"
    )

    assert fix_with(source, "ZA3004", "ZA3006", "ZA3055", options=Options(receiver_roots=("self.db",))) == expected


def test_receiver_roots_preserve_different_meaningful_roots() -> None:
    source = "async def f():\n    self.db.add(x)\n    await self.cache.flush()\n    await self.cache.refresh(x)\n    finish()\n"

    expected = source.replace("    await self.cache.flush()", "\n    await self.cache.flush()").replace(
        "    finish()", "\n    finish()"
    )

    assert fix_with(source, "ZA3004", "ZA3006", options=Options(receiver_roots=("*",))) == expected


@pytest.mark.parametrize("rule", ["ZA3002", "ZA3003"])
def test_unpacking_declarations_form_a_separate_run_unless_merged(rule: str) -> None:
    source = "first, set_first = load()\nsecond, set_second = load()\ncount = 12\nname = 'test'\n"
    expected = source.replace("count = 12", "\ncount = 12")

    assert fix_with(source, rule, "ZA3055", options=Options(declaration_shapes="split")) == expected
    assert fix_with(source, rule, "ZA3055") == expected
    assert fix_with(source, rule, "ZA3055", options=Options(declaration_shapes="merge")) == source


def test_grouping_options_are_loaded_from_configuration() -> None:
    options = config_from_table({"receiver-roots": ["*.db"], "declaration-shapes": "merge"}).options

    assert options.receiver_roots == ("*.db",)
    assert options.declaration_shapes == "merge"

    with pytest.raises(ConfigError):
        config_from_table({"declaration-shapes": "invalid"})


def test_an_awaited_factory_initialization_keeps_its_call() -> None:
    source = "async def f():\n    log()\n\n    item = await make_item()\n\n    await item.start()\n    finish()\n"
    expected = source.replace("    item = await make_item()\n\n", "    item = await make_item()\n")

    assert fix_with(source, "ZA3062") == expected


def test_an_upper_comment_keeps_the_initialization_gap() -> None:
    source = "def f():\n    log()\n\n    # item\n    item = Item()\n\n    item.start()\n    finish()\n"
    assert fix_with(source, "ZA3062") == source


def test_a_kept_declaration_run_can_remove_the_initialization_anchor() -> None:
    source = "def f():\n    count = 1\n\n    item = Item()\n\n    item.start()\n    finish()\n"
    expected = source.replace("    count = 1\n\n", "    count = 1\n")

    assert fix_with(source, "ZA3062", "ZA3002", "ZA3055") == expected
    assert fix_with(expected, "ZA3062", "ZA3002", "ZA3055") == expected


@pytest.mark.parametrize("roots", [("*",), ("self.db",), ("db",)])
def test_receiver_grouping_uses_the_first_root_after_self(roots: tuple[str, ...]) -> None:
    source = "async def f(self):\n    log()\n    self.db.items.add(x)\n\n    await self.db.flush()\n    finish()\n"

    expected = source.replace("    self.db.items.add(x)\n\n", "\n    self.db.items.add(x)\n").replace(
        "    finish()", "\n    finish()"
    )

    assert fix_with(source, "ZA3004", "ZA3006", "ZA3055", options=Options(receiver_roots=roots)) == expected


def test_direct_self_calls_have_no_concrete_receiver_root() -> None:
    source = "async def f(self):\n    self.add(x)\n    await self.flush()\n    await self.refresh(x)\n    finish()\n"

    expected = source.replace("    await self.flush()", "\n    await self.flush()").replace(
        "    finish()", "\n    finish()"
    )

    assert fix_with(source, "ZA3004", "ZA3006", options=Options(receiver_roots=("*",))) == expected


def test_an_initialization_whose_displaced_border_holds_its_anchor_joins_in_one_pass() -> None:
    source = "def f():\n    a = 1\n\n    b = 2\n\n    item = Item()\n\n    item.start()\n    if x:\n        use(x)\n"
    config = Config.create("none", enable=["ZA3001", "ZA3002", "ZA3052", "ZA3062"])
    expected = source.replace("Item()\n\n", "Item()\n").replace("    if x:", "\n    if x:")
    result = fix(source, config)

    assert result.text == expected
    assert result.passes == 1
    assert fix(result.text, config).passes == 0


def test_a_planned_upper_border_can_start_an_initialization_stanza() -> None:
    source = "def f():\n    log()\n    if x:\n        use(x)\n    item = Item()\n\n    item.start()\n    finish()\n"
    config = Config.create("none", enable=["ZA3001", "ZA3062"])
    expected = "def f():\n    log()\n\n    if x:\n        use(x)\n\n    item = Item()\n    item.start()\n    finish()\n"
    result = fix(source, config)

    assert result.text == expected
    assert result.passes == 1
    assert fix(result.text, config).passes == 0


@pytest.mark.parametrize("silenced", [False, True])
def test_a_noqa_leaves_an_initialization_apart_from_its_call(silenced: bool) -> None:
    comment = "  # noqa: ZA3062" if silenced else ""
    source = f"def f():\n    log()\n\n    item = Item()\n\n    item.start(){comment}\n    finish()\n"

    assert fix_with(source, "ZA3062") == (source if silenced else source.replace("Item()\n\n", "Item()\n"))


@pytest.mark.parametrize("receiver_keeper", [False, True])
def test_an_initialization_joins_its_call_in_the_pass_that_gathers_nothing_above_it(receiver_keeper: bool) -> None:
    source = "def f(sid):\n    audit()\n\n    svc = Service(sid)\n\n    svc.start()\n\n    svc.run()\n"
    rules = ["ZA3062", *(["ZA3064"] if receiver_keeper else [])]
    config = Config.create("stanza", enable=rules, options=Options(receiver_roots=("*",)))
    expected = source.replace("Service(sid)\n\n", "Service(sid)\n")

    if receiver_keeper:
        expected = expected.replace("start()\n\n", "start()\n")

    result = fix(source, config)

    assert result.text == expected
    assert result.passes == 1
