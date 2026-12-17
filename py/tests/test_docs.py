"""The documentation stays true: every example runs against its rule, and the tables list the rules that exist."""

from __future__ import annotations

import json
import re

from dataclasses import asdict
from pathlib import Path

import pytest

from nickelony_stanza import Config, Options, fix
from nickelony_stanza.cli import run
from nickelony_stanza.config import _KEYS
from nickelony_stanza.rules import ALL_RULES, OWNER_ORDER, rules_of_level
from nickelony_stanza.rules.base import LEVELS, Rule
from tests.helpers import fix_with
from tests.test_binding import write_tree

ROOT = Path(__file__).parent.parent
PAGES = ROOT.parent / "docs" / "python" / "rules"
FENCE = "```"

# The rules that keep a run read the runs of the rules that group it, so their examples run with one of those enabled.
COMPANIONS = {"ZA3055": ("ZA3004",), "ZA3056": ("ZA3017",)}

EXAMPLE_OPTIONS = {
    "ZA3057": Options(guard_roots=("check_order",)),
    "ZA3010": Options(receiver_roots=("*",), receiver_comparison="path"),
    "ZA3064": Options(receiver_roots=("*",), receiver_comparison="path"),
}

# The keys that hold a long list of patterns, which the page states in a sentence of its own.
PATTERN_KEYS = ("assertion-roots", "subscription-roots")


def _page(rule: Rule) -> str:
    return (PAGES / f"{rule.code}-{rule.name}.md").read_text(encoding="utf-8")


def _examples(page: str) -> list[tuple[str, str]]:
    examples = []

    for match in re.finditer(rf"{FENCE}python\n(.*?)\n{FENCE}", page, flags=re.DOTALL):
        before, rest = re.split(r"\n{2,3}# After(?: - [^\n]+)?\n", match.group(1))
        after, *unchanged = re.split(r"\n\n# Unchanged[^\n]*\n", rest)

        assert all(text.strip() for text in unchanged), f"An Unchanged example is empty in:\n{match.group(1)}"

        examples.append((re.sub(r"^# Before(?: - [^\n]+)?\n", "", before) + "\n", after + "\n"))
        examples.extend((text + "\n", text + "\n") for text in unchanged)

    return examples


def test_there_is_one_page_for_each_rule_and_a_rule_for_each_page() -> None:
    pages = sorted(path.stem for path in PAGES.glob("*.md"))
    assert pages == sorted(f"{rule.code}-{rule.name}" for rule in ALL_RULES)


@pytest.mark.parametrize("rule", ALL_RULES, ids=lambda rule: rule.code)
def test_every_example_of_a_page_is_the_real_fix_of_its_rule(rule: Rule) -> None:
    examples = _examples(_page(rule))

    assert examples

    for before, after in examples:
        rules = (rule.code, *COMPANIONS.get(rule.code, ()))

        assert fix_with(before, *rules, options=EXAMPLE_OPTIONS.get(rule.code)) == after
        assert fix_with(after, *rules, options=EXAMPLE_OPTIONS.get(rule.code)) == after


def _is_python_only(rule: Rule) -> bool:
    """Tells whether a rule takes a code of `ZA38xx`, which the rules with no C# counterpart hold."""
    return 3800 <= int(rule.code[2:]) <= 3899


@pytest.mark.parametrize("rule", ALL_RULES, ids=lambda rule: rule.code)
def test_a_page_names_its_title_its_level_and_its_counterparts(rule: Rule) -> None:
    page = _page(rule)
    csharp = f"ZA{int(rule.code[2:]) - 3000:04d}"

    assert page.startswith(f"# {rule.code} - {rule.name}\n\n**Level: {rule.level}.**\n")
    assert "## JS counterpart\n\n" in page

    if rule.level == "recommended":
        assert "](https://" in page

    if _is_python_only(rule):
        assert "## C# counterpart\n\nNone." in page
    else:
        assert f"## C# counterpart\n\n[{csharp} - " in page
        assert f"](../../csharp/rules/{csharp}-" in page


def test_a_code_is_a_csharp_code_plus_3000_with_a_page_or_is_python_only() -> None:
    csharp_pages = ROOT.parent / "docs" / "csharp" / "rules"

    for rule in ALL_RULES:
        if not _is_python_only(rule):
            number = int(rule.code[2:]) - 3000
            assert list(csharp_pages.glob(f"ZA{number:04d}-*.md")), f"{rule.code} has no C# counterpart page"

    assert not list(csharp_pages.glob("ZA08*.md")), "ZA08xx stays unused so that ZA38xx can hold the Python-only rules"


def test_the_js_counterparts_point_at_rules_that_exist() -> None:
    js_pages = {path.stem for path in (ROOT.parent / "docs" / "js" / "rules").glob("*.md")}

    for rule in ALL_RULES:
        for name in re.findall(r"\.\./js/rules/([\w-]+)\.md", _page(rule)):
            assert name in js_pages


def test_a_js_rule_of_the_same_name_is_linked_and_a_page_without_a_link_says_none() -> None:
    js_pages = {path.stem for path in (ROOT.parent / "docs" / "js" / "rules").glob("*.md")}

    for rule in ALL_RULES:
        section = _page(rule).partition("## JS counterpart")[2].strip()
        linked = re.findall(r"\.\./js/rules/([\w-]+)\.md", section)

        if rule.name in js_pages:
            assert rule.name in linked, f"{rule.code} does not link the JS rule of its name"

        if not linked:
            assert section.startswith("None."), f"{rule.code} names no JS rule and does not say none"


def test_the_readme_lists_each_rule_with_its_level_and_its_csharp_code() -> None:
    readme = (ROOT / "README.md").read_text(encoding="utf-8")

    for rule in ALL_RULES:
        csharp = f"ZA{int(rule.code[2:]) - 3000:04d}"
        row = next(line for line in readme.splitlines() if line.startswith(f"| [`{rule.code}`]"))

        assert f"`{rule.name}`" in row
        assert f"| {rule.level} |" in row
        assert row.endswith("| None |" if _is_python_only(rule) else f"| `{csharp}` |")
        assert f"docs/python/rules/{rule.code}-{rule.name}.md" in row

    assert sum(1 for line in readme.splitlines() if re.match(r"\| \[`ZA3\d+`\]", line)) == len(ALL_RULES)


def test_the_rule_map_lists_each_rule_and_the_owner_order() -> None:
    rule_map = (ROOT / "docs" / "Rule-map.md").read_text(encoding="utf-8")

    for rule in ALL_RULES:
        assert f"rules/{rule.code}-{rule.name}.md" in rule_map
        assert f"| {rule.level} |" in next(line for line in rule_map.splitlines() if f"[`{rule.code}`]" in line)

    order = re.findall(r"^\d+\. `(ZA\d+)` `([\w-]+)`$", rule_map, flags=re.MULTILINE)

    assert order == [(rule.code, rule.name) for rule in OWNER_ORDER]


def _csharp_titles() -> dict[str, str]:
    """Reads the title of each C# rule from the `# <code> - <title>` heading of its page under `docs/csharp/rules`."""
    titles = {}

    for path in (ROOT.parent / "docs" / "csharp" / "rules").glob("*.md"):
        heading = re.match(r"# (ZA\d{4}) - (.+)", path.read_text(encoding="utf-8"))

        assert heading is not None, f"{path.name} has no heading of a code and a title"
        titles[heading.group(1)] = heading.group(2)

    return titles


def test_the_rule_map_names_the_csharp_counterpart_of_each_rule_by_the_title_of_its_page() -> None:
    rule_map = (ROOT / "docs" / "Rule-map.md").read_text(encoding="utf-8")
    titles = _csharp_titles()

    for rule in ALL_RULES:
        if not _is_python_only(rule):
            csharp = f"ZA{int(rule.code[2:]) - 3000:04d}"
            row = next(line for line in rule_map.splitlines() if f"[`{rule.code}`]" in line)

            assert row.startswith(f"| `{csharp}` {titles[csharp]} | "), (
                f"{rule.code} names {csharp} apart from its page"
            )


# The words of a C# title that the rule map swaps for the Python construct.
CONSTRUCT_SWAPS = (
    ("switch sections", "cases"),
    ("file-scoped namespace", "file header"),
    ("event subscription", "subscription"),
    ("brace", "block"),
    ("documentation comment with declaration", "docstring with body"),
    ("region directive", "region-marker"),
    ("directive block", "suppression-block"),
    ("attribute with declaration", "decorator with definition"),
)

# The rules that take the name of a JS rule which the rule map of JS Stanza lists among the names that break the steps.
INHERITED_NAMING_EXCEPTIONS = {
    "ZA3052": "drops a run of, as gather-loose-statements does",
    "ZA3053": "drops a run of, as gather-loose-members does",
    "ZA3054": "drops of a container, as keep-two-units-together does",
    "ZA3060": "drops narrowing, as keep-assertion-with-binding does",
}

# The rules that the rule map of this package lists among the names that break the steps.
OWN_NAMING_EXCEPTIONS = {
    "ZA3502": "drops of a call, which name-call-arguments beside it already says",
}


def _derive_name(title: str) -> str:
    """Turns a C# title into a rule name by the naming steps of JS Stanza, each marked with its number."""
    # 1: the articles and its are dropped.
    dropped = {"a", "an", "the", "its"}
    verb, *rest = title.lower().split(" ")

    # The object of the verb ends where the second unit of a pair or the closing word of a keep rule starts.
    end = next((index for index, word in enumerate(rest) if word in {"with", "together", "adjacent"}), len(rest))
    words_of_object, tail = rest[:end], rest[end:]

    # 3 and 4: an object that the title brings in with a or an becomes plural, unless the title names a pair.
    plural = tail[:1] != ["with"] and words_of_object[:1] in (["a"], ["an"])
    of = words_of_object.index("of") if "of" in words_of_object else len(words_of_object)
    head = [word for word in words_of_object[:of] if word not in dropped]
    after = [word for word in words_of_object[of + 1 :] if word not in dropped]

    if plural:
        head[-1] += "s"

    # 2: the noun after of becomes singular.
    if after:
        after[-1] = after[-1].removesuffix("s")

    # 2: the noun after of leads the object, and the closing words follow it.
    words = " ".join([verb, *after, *head, *(word for word in tail if word not in dropped)])

    # 5: a construct that Python lacks.
    for source, target in CONSTRUCT_SWAPS:
        words = re.sub(rf"\b{source}\b", target, words, count=1)

    return words.replace(" ", "-")


def test_each_rule_takes_its_name_by_the_naming_steps_or_is_listed_among_the_names_that_break_them() -> None:
    titles = _csharp_titles()

    for rule in ALL_RULES:
        if not _is_python_only(rule):
            derived = _derive_name(titles[f"ZA{int(rule.code[2:]) - 3000:04d}"])

            if rule.code in INHERITED_NAMING_EXCEPTIONS.keys() | OWN_NAMING_EXCEPTIONS.keys():
                assert rule.name != derived, f"{rule.code} follows the steps, so it breaks none"
            else:
                assert rule.name == derived, f"{rule.code} breaks the naming steps without a reason in the rule map"


def test_the_rule_map_lists_the_python_names_that_break_the_naming_steps() -> None:
    rule_map = (ROOT / "docs" / "Rule-map.md").read_text(encoding="utf-8")
    listed = re.findall(r"`(ZA3\d+)` is `[\w-]+` and breaks the steps", rule_map)

    assert listed == list(OWN_NAMING_EXCEPTIONS)


def _defaults() -> dict[str, object]:
    """Reads the default of every key of `[tool.stanza]` from the code that applies it."""
    config = Config.create()

    values: dict[str, object] = {
        "level": config.level,
        "enable": list(config.enable),
        "disable": list(config.disable),
        "exclude": list(config.exclude),
        "report-only": list(config.report_only),
        "formatter": config.formatter,
        "last-word": config.last_word,
    }

    for name, value in asdict(Options()).items():
        values[name.replace("_", "-")] = list(value) if isinstance(value, tuple) else value

    return values


def _documented_default(row: str) -> object:
    return json.loads(row.split("|")[2].strip().strip("`"))


def test_the_configuration_page_documents_every_key_with_its_default() -> None:
    page = (ROOT.parent / "docs" / "python" / "Configuration.md").read_text(encoding="utf-8")
    defaults = _defaults()

    assert set(defaults) == _KEYS

    for key in _KEYS - set(PATTERN_KEYS):
        row = next(line for line in page.splitlines() if line.startswith(f"| `{key}` |"))
        assert _documented_default(row) == defaults[key], key

    for key in PATTERN_KEYS:
        sentence = re.search(rf"The default `{key}` are ([^\n]+?)\.\n", page)

        assert sentence is not None, key
        assert re.findall(r"`([^`]+)`", sentence.group(1)) == defaults[key], key


@pytest.mark.parametrize("rule", ALL_RULES, ids=lambda rule: rule.code)
def test_the_option_tables_of_a_page_state_the_defaults_of_the_code(rule: Rule) -> None:
    section = _page(rule).partition("## Options\n")[2].partition("\n## ")[0]
    defaults = _defaults()

    for row in re.findall(r"^\| `[\w-]+` \|.*$", section, flags=re.MULTILINE):
        key = row.split("|")[1].strip().strip("`")
        assert _documented_default(row) == defaults[key], key


def test_the_readme_example_is_the_fix_of_the_default_level() -> None:
    readme = (ROOT / "README.md").read_text(encoding="utf-8")
    examples = _examples(readme)
    config = Config.create()

    assert len(examples) == 1

    for before, after in examples:
        assert fix(before, config).text == after
        assert fix(after, config).text == after


def test_the_pre_commit_file_defines_a_hook_for_each_command() -> None:
    hooks = (ROOT / ".pre-commit-hooks.yaml").read_text(encoding="utf-8")

    for command in ("check", "fix", "format"):
        assert f"id: stanza-py-{command}" in hooks
        assert f"entry: stanza-py {command}\n  args: ['--']\n" in hooks

    example = (PAGES.parent / "Configuration.md").read_text(encoding="utf-8")

    assert "entry: stanza-py fix\n        args: ['--']\n" in example


def test_the_configuration_example_keeps_a_call_that_a_test_asserts_by_position(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    page = (PAGES.parent / "Configuration.md").read_text(encoding="utf-8")
    example = page.partition("```toml\n")[2].partition("```")[0]
    checkout = "from store import mail\n\n\ndef check_out(account):\n    mail.send(account, True)\n"

    assert example.startswith("[tool.stanza]\n")

    write_tree(
        tmp_path,

        {
            "src/store/__init__.py": "",
            "src/store/mail.py": "def send(account, urgent):\n    return account, urgent\n",
            "src/store/checkout.py": checkout,

            "tests/test_checkout.py": """
                from unittest.mock import patch

                from store.checkout import check_out


                def test_check_out():
                    with patch("store.checkout.mail") as mail:
                        check_out("alice")

                    mail.send.assert_called_once_with("alice", True)
                """,
        },
    )

    monkeypatch.chdir(tmp_path)

    def fix_with_table(table: str) -> str:
        write_tree(tmp_path, {"pyproject.toml": table, "src/store/checkout.py": checkout})
        assert run(["fix", "src", "tests"]) == 0

        return (tmp_path / "src/store/checkout.py").read_text(encoding="utf-8")

    assert fix_with_table(example) == checkout
    assert fix_with_table(f'{example}source-roots = ["src", "tests"]\n') == checkout

    # The page warns about a root that leaves the tests out, because the fix then misses the patch.
    assert "mail.send(account, urgent=True)" in fix_with_table(f'{example}source-roots = ["src"]\n')


# A text for each half of a pair: one the separating half would change and one the tight half would.
PAIR_SAMPLES: dict[tuple[str, ...], list[str]] = {
    ("ZA3201", "ZA3202"): [
        "if a:\n    x()\nelse:\n    y()\n",
        "if a:\n    x()\n\nelse:\n    y()\n",
        "if a:\n    x()\n\n# otherwise\nelse:\n    y()\n",
    ],

    ("ZA3801", "ZA3905"): [
        'def f():\n    """Doc."""\n    return 1\n',
        'def f():\n    """Doc."""\n\n    return 1\n',
    ],

    ("ZA3111", "ZA3112"): [
        "match v:\n    case 1:\n        a()\n    case 2:\n        b()\n",
        "match v:\n    case 1:\n        a()\n\n    case 2:\n        b()\n",
    ],

    ("ZA3141", "ZA3142"): [
        "x = [\n    a(\n        1,\n    ),\n    b,\n]\n",
        "x = [\n    a(\n        1,\n    ),\n\n    b,\n]\n",
    ],

    ("ZA3151", "ZA3152"): [
        "f(\n    a(\n        1,\n    ),\n    b,\n)\n",
        "f(\n    a(\n        1,\n    ),\n\n    b,\n)\n",
    ],

    ("ZA3161", "ZA3162"): [
        "def f(\n    a=g(\n        1,\n    ),\n    b=2,\n):\n    pass\n",
        "def f(\n    a=g(\n        1,\n    ),\n\n    b=2,\n):\n    pass\n",
    ],
}


def _pair_rows() -> list[tuple[tuple[str, ...], str, str]]:
    """Reads the pair table of the rule map: the halves, the default half and the owner when both are enabled."""
    rule_map = (ROOT / "docs" / "Rule-map.md").read_text(encoding="utf-8")
    section = rule_map.partition("## Pairs and their default halves\n")[2].partition("\n## ")[0]
    rows = []

    for line in section.splitlines():
        if not line.startswith("| ") or line.startswith(("| Gap", "| ---")):
            continue

        cells = [cell.strip() for cell in line.strip("|").split("|")]
        halves, default, owner = (tuple(re.findall(r"`(ZA\d{4})`", cell)) for cell in cells[1:])

        rows.append((halves, default[0], owner[0]))

    return rows


def test_the_pair_table_lists_each_pair_the_code_links_and_no_other() -> None:
    opposites = {tuple(sorted((rule.code, rule.opposite))) for rule in ALL_RULES if rule.opposite}
    documented = {halves for halves, _, _ in _pair_rows()}

    assert opposites <= documented
    assert documented == set(PAIR_SAMPLES)


def test_every_opposite_is_mutual() -> None:
    by_code = {rule.code: rule for rule in ALL_RULES}

    for rule in ALL_RULES:
        if rule.opposite:
            assert by_code[rule.opposite].opposite == rule.code


@pytest.mark.parametrize("row", _pair_rows(), ids=lambda row: "-".join(row[0]))
def test_the_pair_table_names_the_owner_the_code_picks(row: tuple[tuple[str, ...], str, str]) -> None:
    halves, _, owner = row
    other = next(code for code in halves if code != owner)

    for sample in PAIR_SAMPLES[halves]:
        assert fix_with(sample, *halves) == fix_with(sample, owner)

    assert any(fix_with(sample, other) != fix_with(sample, owner) for sample in PAIR_SAMPLES[halves])


@pytest.mark.parametrize("row", _pair_rows(), ids=lambda row: "-".join(row[0]))
def test_the_default_half_is_the_one_a_level_enables(row: tuple[tuple[str, ...], str, str]) -> None:
    halves, default, _ = row
    by_code = {rule.code: rule for rule in ALL_RULES}

    assert [code for code in halves if by_code[code].level != "opt-in"] == [default]


@pytest.mark.parametrize("row", _pair_rows(), ids=lambda row: "-".join(row[0]))
def test_the_pages_of_both_halves_link_the_pair_table(row: tuple[tuple[str, ...], str, str]) -> None:
    for rule in ALL_RULES:
        if rule.code in row[0]:
            assert "](../../../py/docs/Rule-map.md#pairs-and-their-default-halves)" in _page(rule)


def test_a_command_reports_no_conflict_when_both_halves_are_enabled(
    tmp_path: Path, capsys: pytest.CaptureFixture[str]
) -> None:
    path = tmp_path / "zoo.py"
    path.write_bytes((ROOT / "tests" / "corpus" / "syntax_zoo.py").read_bytes())

    assert run(["check", "--level", "none", "--enable", "ZA3201,ZA3202", str(path)]) == 1

    output = capsys.readouterr()
    codes = set(re.findall(r"\bZA\d{4}\b", output.out))

    assert codes == {"ZA3202"}
    assert "conflict" not in (output.out + output.err).lower()


def test_a_noqa_over_the_owner_does_not_hand_the_gap_to_the_other_half() -> None:
    text = "if a:\n    x()\n\nelse:  # noqa: ZA3202\n    y()\n"
    assert fix_with(text, "ZA3201", "ZA3202") == text


def test_no_level_holds_both_halves_of_a_pair() -> None:
    for level in LEVELS:
        codes = {rule.code for rule in rules_of_level(level)}

        for halves, _, _ in _pair_rows():
            assert not set(halves) <= codes
