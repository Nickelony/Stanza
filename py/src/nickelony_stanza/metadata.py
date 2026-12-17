"""
The facts about the options and the rules that the configurator site reads, taken from the live objects of the tool.

`python -m nickelony_stanza.metadata` prints them as JSON, and `--write` stores them in `metadata.json`, which the site
reads instead of this source. A test holds the stored file equal to what this module reports.
"""

from __future__ import annotations

import json
import sys

from pathlib import Path
from typing import Any, get_args

from nickelony_stanza import options as option_module
from nickelony_stanza.config import _KEYS, BOUNDED_KEYS, BOUNDED_LEAST, DEFAULT_LAST_WORD, LAST_WORDS
from nickelony_stanza.formatter import DEFAULT_FORMATTER, FORMATTERS
from nickelony_stanza.rules import ALL_RULES

# The file that `--write` stores, beside the `pyproject.toml` of a checkout.
METADATA_PATH = Path(__file__).resolve().parents[2] / "metadata.json"
REGENERATE_COMMAND = "python -m nickelony_stanza.metadata --write"

# The format of the file, which the site checks before it reads anything else.
FORMAT = 1


def _words(values: tuple[str, ...], default: str) -> dict[str, Any]:
    return {"kind": "word", "default": default, "choices": list(values)}


def _option_facts() -> dict[str, dict[str, Any]]:
    """The facts of each key the tool declares more about than its name: the bounds of a number, the words of a key."""
    facts: dict[str, dict[str, Any]] = {
        key: {"kind": "number", "default": default, "min": BOUNDED_LEAST, "max": limit}
        for key, (default, limit) in BOUNDED_KEYS.items()
    }

    facts["receiver-comparison"] = _words(
        get_args(option_module.ReceiverComparison),
        option_module.DEFAULT_RECEIVER_COMPARISON,
    )

    facts["return-gaps"] = _words(
        get_args(option_module.ReturnGaps),
        option_module.DEFAULT_RETURN_GAPS,
    )

    facts["base-call-gaps"] = _words(
        get_args(option_module.BaseCallGaps),
        option_module.DEFAULT_BASE_CALL_GAPS,
    )

    facts["region-padding"] = _words(
        get_args(option_module.RegionPadding),
        option_module.DEFAULT_REGION_PADDING,
    )

    facts["suppression-block-padding"] = _words(
        get_args(option_module.SuppressionBlockPadding),
        option_module.DEFAULT_SUPPRESSION_BLOCK_PADDING,
    )

    facts["declaration-shapes"] = _words(
        get_args(option_module.DeclarationShapes),
        option_module.DEFAULT_DECLARATION_SHAPES,
    )

    facts["named-argument-match"] = _words(
        get_args(option_module.NamedArgumentMatch),
        option_module.DEFAULT_NAMED_ARGUMENT_MATCH,
    )

    facts["named-argument-literals"] = _words(
        get_args(option_module.NamedArgumentLiterals),
        option_module.DEFAULT_NAMED_ARGUMENT_LITERALS,
    )

    facts["named-argument-methods"] = _words(
        get_args(option_module.NamedArgumentMethods),
        option_module.DEFAULT_NAMED_ARGUMENT_METHODS,
    )

    facts["formatter"] = _words(FORMATTERS, DEFAULT_FORMATTER)
    facts["last-word"] = _words(LAST_WORDS, DEFAULT_LAST_WORD)

    # A list of strings whose items the tool closes to a set of words.
    facts["named-argument-sources"] = {
        "kind": "words",
        "default": list(option_module.DEFAULT_NAMED_ARGUMENT_SOURCES),
        "choices": list(option_module.NAMED_ARGUMENT_SOURCES),
    }

    # A list of strings of patterns that the tool defaults.
    facts["assertion-roots"] = {"kind": "list", "default": list(option_module.DEFAULT_ASSERTION_ROOTS)}
    facts["subscription-roots"] = {"kind": "list", "default": list(option_module.DEFAULT_SUBSCRIPTION_ROOTS)}

    return facts


def _rule_facts() -> list[dict[str, Any]]:
    return [
        {
            "code": rule.code,
            "name": rule.name,
            "level": rule.level,
            "opposite": rule.opposite,
            "role": rule.role,
            "formatter_undoes": rule.formatter_undoes,
        }
        for rule in sorted(ALL_RULES, key=lambda rule: rule.code)
    ]


def collect() -> dict[str, Any]:
    """The metadata of this tool: the keys of `[tool.stanza]`, the facts of the keys that have some, and the rules."""
    return {
        "format": FORMAT,
        "keys": sorted(_KEYS),
        "options": _option_facts(),
        "rules": _rule_facts(),
    }


def render() -> str:
    """The metadata as the JSON text of `metadata.json`: sorted by key, two spaces of indent, a final newline."""
    return json.dumps(collect(), indent=2, sort_keys=True) + "\n"


def main(argv: list[str] | None = None) -> int:
    """Prints the metadata, or with `--write` stores it in `metadata.json`."""
    arguments = sys.argv[1:] if argv is None else argv

    if arguments == ["--write"]:
        if not (METADATA_PATH.parent / "pyproject.toml").is_file():
            print(f"--write needs a checkout: there is no pyproject.toml beside {METADATA_PATH}.", file=sys.stderr)
            return 2

        METADATA_PATH.write_text(render(), encoding="utf-8", newline="\n")
        return 0

    if arguments:
        print("usage: python -m nickelony_stanza.metadata [--write]", file=sys.stderr)
        return 2

    sys.stdout.write(render())

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
