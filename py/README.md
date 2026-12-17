# Python Stanza

*Where code becomes poetry.*

Rules that lay out the blank lines of Python code and name the arguments of its calls, the sibling of the [Stanza C# analyzers](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Analyzers/README.md)
and of [JS Stanza](https://github.com/Nickelony/Stanza/blob/main/js/eslint-plugin/README.md).
The rules set each [stanza](https://github.com/Nickelony/Stanza/blob/main/docs/Terms.md) apart from its neighbors.

Black and `ruff format` set the blank lines around functions and classes and after imports.
Python Stanza adds the blank lines they leave out, removes a few kinds of padding,
and names the arguments of the calls whose callee it can read from source.
Gap rules change only blank lines.
Region rules can [name a closing marker](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3405-name-closing-region-marker.md)
or [remove empty regions](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3407-remove-empty-regions.md).

The package is not published yet.

## Install

From the repository root, install the package in your project's Python environment.

```text
python -m pip install ./py
```

The distribution is `nickelony-stanza`, the module is `nickelony_stanza` and the command is `stanza-py`.
It needs Python 3.10 or later and has no dependency that compiles: it reads a file with the standard `ast` and `tokenize` modules.

If your editor runs flake8, install Python Stanza in the same environment.
Add `--enable-extensions=ZA3` to the editor's flake8 arguments or
[enable the plugin for the project](https://github.com/Nickelony/Stanza/blob/main/docs/python/Configuration.md#flake8-and-pre-commit).

## Use

Run these commands from a Python project with `src` and `tests` directories.

```text
stanza-py check src tests
stanza-py fix src tests
stanza-py format --formatter none src tests
```

`check` prints one line per finding and exits with 1 when there are any, `fix` writes the files,
and all exit with 2 on an error, such as a file that does not parse or a directory they cannot open.
A successful fix can leave [report-only findings](https://github.com/Nickelony/Stanza/blob/main/docs/python/Configuration.md#command-line).
For example, an empty region alone makes this check exit with 1.

```sh
printf '# region X\n# endregion X\n' | stanza-py check --level stanza -
```

The basic install includes no formatter, so `--formatter none` runs the fix alone.
To format before fixing, install the project's formatter, Ruff or Black, and omit `--formatter none`.
Under the default `last-word = "stanza"`, it formats and fixes the result again to check that it settles.
Under `last-word = "formatter"`, it runs the formatter last, so the formatter keeps the final say.
The [formatter page](https://github.com/Nickelony/Stanza/blob/main/docs/python/Working-with-formatters.md#the-format-command) says how it finds the formatter.

The default `recommended` level keeps a function docstring with its body.

```python
# Before
def read_order(order_id):
    """Reads an order."""

    return load(order_id)


# After
def read_order(order_id):
    """Reads an order."""
    return load(order_id)
```

At the `stanza` level, [`ZA3501`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3501-name-call-arguments.md) turns `draw(640, 480, True, "image.png")`
into `draw(width=640, height=480, smooth=True, path="image.png")` when it reads the definition of `draw` from source.

## Presets

| Preset | Rules |
| --- | --- |
| `none` | Enables no rule. |
| `minimal` | Applies the blank-line cap and adds a blank line below a class docstring. Removes padding below a decorator, below a block header, before a clause keyword and between single-line list elements. |
| `recommended` | Minimal, plus a blank line after imports and no blank line between a function docstring and its body. This is the default. |
| `stanza` | Recommended, plus the file header, region markers, closing region marker names, empty regions and suppression blocks. Stanza groups runs and members, keeps a guard with its binding and lays out multi-line constructs and two-unit bodies. It separates multi-line case clauses and keeps single-line case clauses together. It adds await, yield, assignment, guard, jump, comment, type, subscription, base call, import group and separating element rules, and rules that gather loose runs and name call arguments. |

An opt-in rule belongs to no preset, and `enable` adds it.

## Rules

A rule page shows the fix of its rule alone, with any options and companion rules the page names.
A level runs its other rules too, and they may write more.

Each rule owns its gaps: when several rules ask for one blank line, the first enabled rule in the [owner order](https://github.com/Nickelony/Stanza/blob/main/py/docs/Rule-map.md#one-owner-per-gap) reports it.
A call goes to the first call rule that names it, as the [rule map](https://github.com/Nickelony/Stanza/blob/main/py/docs/Rule-map.md#one-owner-per-call) says.
The [rule map](https://github.com/Nickelony/Stanza/blob/main/py/docs/Rule-map.md) says which C# rules Python leaves to Black, Ruff and pycodestyle, and the [quirks](https://github.com/Nickelony/Stanza/blob/main/py/docs/Quirks.md) list the syntax the rules take care with.

### Layout

#### Blank lines

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`ZA3001`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3001-separate-multi-line-constructs.md) `separate-multi-line-constructs` | stanza | Separates a statement that spans several lines from its neighbors. | `ZA0001` |
| [`ZA3012`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3012-separate-guard-clauses.md) `separate-guard-clauses` | stanza | Separates the guard clauses that open a block. | `ZA0012` |
| [`ZA3013`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3013-separate-jump-statements.md) `separate-jump-statements` | stanza | Separates a `return`, `raise`, `break` or `continue` from a stanza above it. | `ZA0013` |
| [`ZA3014`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3014-separate-base-call.md) `separate-base-call` | stanza | Separates a `super()` call that opens or closes a function body. | `ZA0014` |
| [`ZA3016`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3016-separate-commented-siblings.md) `separate-commented-siblings` | stanza | Separates a comment that leads a single-line statement. | `ZA0016` |
| [`ZA3023`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3023-separate-checked-stanzas.md) `separate-checked-stanzas` | opt-in | Separates a guard chain and the bindings it checks from neighboring statements. | `ZA0023` |
| [`ZA3024`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3024-separate-narrowing-assertion-stanzas.md) `separate-narrowing-assertion-stanzas` | opt-in | Separates a chain of narrowing assertions and the bindings it checks from the statement above. | `ZA0024` |
| [`ZA3051`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3051-collapse-extra-blank-lines.md) `collapse-extra-blank-lines` | minimal | Removes the blank lines of a run past one, or past two beside a top-level definition. | `ZA0051` |

#### Runs

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`ZA3002`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3002-separate-declaration-runs.md) `separate-declaration-runs` | stanza | Separates a run of declarations of one kind. | `ZA0002` |
| [`ZA3003`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3003-separate-same-type-declaration-runs.md) `separate-same-type-declaration-runs` | stanza | Separates a run of declarations of one type. | `ZA0003` |
| [`ZA3004`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3004-separate-invocation-runs.md) `separate-invocation-runs` | stanza | Separates a run of calls of one helper. | `ZA0004` |
| [`ZA3005`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3005-separate-assertion-runs.md) `separate-assertion-runs` | stanza | Separates a run of assertions. | `ZA0005` |
| [`ZA3006`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3006-separate-await-runs.md) `separate-await-runs` | stanza | Separates a run of await statements. | `ZA0006` |
| [`ZA3007`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3007-separate-yield-runs.md) `separate-yield-runs` | stanza | Separates a run of yield statements. | `ZA0007` |
| [`ZA3008`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3008-separate-subscription-runs.md) `separate-subscription-runs` | stanza | Separates a run of event subscriptions such as `signal.connect(...)`. | `ZA0008` |
| [`ZA3009`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3009-separate-assignment-runs.md) `separate-assignment-runs` | stanza | Separates a run of attribute, item and augmented assignments. | `ZA0009` |
| [`ZA3010`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3010-separate-receiver-groups.md) `separate-receiver-groups` | opt-in | Separates selected direct receiver groups by root or owner path. | `ZA0010` |
| [`ZA3017`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3017-separate-member-groups.md) `separate-member-groups` | stanza | Separates runs of fields and attributes. | `ZA0017` |

#### Imports and headers

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`ZA3019`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3019-separate-import-section.md) `separate-import-section` | recommended | Separates a run of imports from the statement below it. | `ZA0019` |
| [`ZA3020`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3020-separate-import-groups.md) `separate-import-groups` | stanza | Separates two imports of different kinds: `from __future__`, `import`, `from` and relative `from`. | `ZA0020` |
| [`ZA3022`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3022-separate-file-header.md) `separate-file-header` | stanza | Separates the shebang, the encoding line, the comments that open the file and the module docstring from the code. | `ZA0022` |

#### Keepers

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`ZA3052`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3052-gather-loose-statements.md) `gather-loose-statements` | stanza | Removes the blank lines of a loose run of statements that is too long. | `ZA0052` |
| [`ZA3053`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3053-gather-loose-members.md) `gather-loose-members` | stanza | Removes the blank lines of a loose run of class members that is too long. | `ZA0053` |
| [`ZA3054`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3054-keep-two-units-together.md) `keep-two-units-together` | stanza | Removes the blank line between the only two single-line units of a container. | `ZA0054` |
| [`ZA3055`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3055-keep-statement-runs-together.md) `keep-statement-runs-together` | opt-in | Removes the blank lines inside a run of statements that a grouping rule reads as one. | `ZA0055` |
| [`ZA3056`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3056-keep-member-runs-together.md) `keep-member-runs-together` | opt-in | Removes the blank lines inside a run of fields or attributes that `ZA3017` reads as one. | `ZA0056` |
| [`ZA3057`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3057-keep-guard-clauses-together.md) `keep-guard-clauses-together` | opt-in | Removes the blank lines between neighboring guard clauses. | `ZA0057` |
| [`ZA3058`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3058-keep-guard-with-binding.md) `keep-guard-with-binding` | stanza | Removes the blank line between a binding and the guard clause that tests it. | `ZA0058` |
| [`ZA3059`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3059-keep-jump-with-binding.md) `keep-jump-with-binding` | opt-in | Removes the blank line between a lone binding and the return or raise that uses it. | `ZA0059` |
| [`ZA3060`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3060-keep-assertion-with-binding.md) `keep-assertion-with-binding` | opt-in | Removes the blank line between a statement that binds a name and the assert that narrows its type. | `ZA0060` |
| [`ZA3061`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3061-keep-dependent-bindings-together.md) `keep-dependent-bindings-together` | opt-in | Removes the blank lines between consecutive single-line bindings that each read the name bound above. | `ZA0061` |
| [`ZA3062`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3062-keep-initialization-with-calls.md) `keep-initialization-with-calls` | opt-in | Removes the blank line between a standalone initialization and the single-line call or call chain on that name directly below it. | `ZA0062` |
| [`ZA3063`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3063-keep-accumulator-with-loop.md) `keep-accumulator-with-loop` | opt-in | Removes the blank line between a binding that seeds a name and the loop that builds it. | `ZA0063` |
| [`ZA3064`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3064-keep-receiver-groups-together.md) `keep-receiver-groups-together` | opt-in | Removes the blank lines inside a group of direct operations on a selected receiver, except between sections. | `ZA0064` |

#### List elements

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`ZA3111`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3111-separate-multi-line-cases.md) `separate-multi-line-cases` | stanza | Separates two `case` clauses when either spans several lines. | `ZA0111` |
| [`ZA3112`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3112-keep-multi-line-cases-together.md) `keep-multi-line-cases-together` | opt-in | Removes the blank line between two `case` clauses when either spans several lines. | `ZA0112` |
| [`ZA3113`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3113-keep-single-line-cases-together.md) `keep-single-line-cases-together` | stanza | Removes the blank line between two `case` clauses that each span one line. | `ZA0113` |
| [`ZA3141`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3141-separate-multi-line-collection-elements.md) `separate-multi-line-collection-elements` | stanza | Separates two elements of a list, a tuple, a set or a dict when either spans several lines. | `ZA0141` |
| [`ZA3142`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3142-keep-multi-line-collection-elements-together.md) `keep-multi-line-collection-elements-together` | opt-in | Removes the blank line between two elements when either spans several lines. | `ZA0142` |
| [`ZA3143`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3143-keep-single-line-collection-elements-together.md) `keep-single-line-collection-elements-together` | minimal | Removes the blank line between two single-line elements of a list, a tuple, a set or a dict. | `ZA0143` |
| [`ZA3151`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3151-separate-multi-line-arguments.md) `separate-multi-line-arguments` | stanza | Separates two arguments when either spans several lines. | `ZA0151` |
| [`ZA3152`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3152-keep-multi-line-arguments-together.md) `keep-multi-line-arguments-together` | opt-in | Removes the blank line between two arguments when either spans several lines. | `ZA0152` |
| [`ZA3153`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3153-keep-single-line-arguments-together.md) `keep-single-line-arguments-together` | minimal | Removes the blank line between two single-line arguments. | `ZA0153` |
| [`ZA3161`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3161-separate-multi-line-parameters.md) `separate-multi-line-parameters` | stanza | Separates two parameters when either spans several lines. | `ZA0161` |
| [`ZA3162`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3162-keep-multi-line-parameters-together.md) `keep-multi-line-parameters-together` | opt-in | Removes the blank line between two parameters when either spans several lines. | `ZA0162` |
| [`ZA3163`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3163-keep-single-line-parameters-together.md) `keep-single-line-parameters-together` | minimal | Removes the blank line between two single-line parameters. | `ZA0163` |

#### Clauses and blocks

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`ZA3201`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3201-separate-clause-keywords.md) `separate-clause-keywords` | opt-in | Separates an `elif`, `else`, `except` or `finally` from the block above it. | `ZA0201` |
| [`ZA3202`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3202-keep-clause-keywords-adjacent.md) `keep-clause-keywords-adjacent` | minimal | Removes the blank line before an `elif`, `else`, `except` or `finally`. | `ZA0202` |
| [`ZA3203`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3203-remove-block-padding.md) `remove-block-padding` | minimal | Removes the blank lines between a block header and the first line of its body. | `ZA0203` |

#### Directives

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`ZA3401`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3401-separate-region-markers.md) `separate-region-markers` | stanza | Separates a `# region` or `# endregion` comment from the code beside it. | `ZA0401` |
| [`ZA3403`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3403-separate-suppression-blocks.md) `separate-suppression-blocks` | stanza | Separates a `# fmt: off` or `# pylint: disable` block from the code beside it. | `ZA0403` |
| [`ZA3404`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3404-remove-suppression-block-padding.md) `remove-suppression-block-padding` | stanza | Removes the blank lines inside a tight suppression block. | `ZA0404` |
| [`ZA3405`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3405-name-closing-region-marker.md) `name-closing-region-marker` | stanza | Copies the name of a `# region` comment to its `# endregion` comment. | `ZA0405` |
| [`ZA3407`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3407-remove-empty-regions.md) `remove-empty-regions` | stanza | Removes a region that holds nothing, with its two markers. | `ZA0407` |

#### Attributes and decorators

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`ZA3701`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3701-keep-decorator-with-definition.md) `keep-decorator-with-definition` | minimal | Removes the blank lines below a decorator. | `ZA0701` |

#### Documentation comments and docstrings

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`ZA3905`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3905-keep-docstring-with-body.md) `keep-docstring-with-body` | recommended | Removes the blank lines between a function docstring and the first statement of its body. | `ZA0905` |
| [`ZA3801`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3801-separate-docstring-from-body.md) `separate-docstring-from-body` | opt-in | Separates a function docstring from the first statement of its body. | None |
| [`ZA3802`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3802-separate-class-docstring.md) `separate-class-docstring` | minimal | Adds a blank line below a class docstring. | None |

### Style

#### Argument names

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`ZA3501`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3501-name-call-arguments.md) `name-call-arguments` | stanza | Writes the parameter name before the arguments of a call that passes at least `named-argument-min-arguments` arguments, when the callee is read from source. | `ZA0501` |
| [`ZA3502`](https://github.com/Nickelony/Stanza/blob/main/docs/python/rules/ZA3502-name-literal-arguments.md) `name-literal-arguments` | stanza | Writes the parameter name before a `True`, `False` or `None` argument of a call, when the callee is read from source. | `ZA0502` |

## Configuration

`pyproject.toml` holds the settings, and `--level`, `--enable` and `--disable` change them for one run:

```toml
[tool.stanza]
level = "stanza"
disable = ["ZA3016"]
assertion-roots = ["assert*", "expect", "verify"]
named-argument-min-arguments = 3
exclude = ["migrations/**"]
```

Silence one finding with `# noqa: ZA3001` on the first line of the statement below the gap, or a file with `# ruff: noqa: ZA3001`.
A call finding takes its `# noqa` on the first line of the call's statement, on the line where the call starts or on the line of its `(`.
The [configuration page](https://github.com/Nickelony/Stanza/blob/main/docs/python/Configuration.md) owns every key, the command line and the pre-commit hook.

## Relation to Black and Ruff

Black and `ruff format` own the blank lines beside a function or class, after the imports and after a module or class docstring.
The rules leave the gaps beside a function or class to them.
The rules that act at the others, such as `ZA3019` below the imports, ask for or remove the same line the formatter writes,
as the [formatter page](https://github.com/Nickelony/Stanza/blob/main/docs/python/Working-with-formatters.md#gaps-a-formatter-forces) lists.

Inside brackets the formatters remove every blank line, which the multi-line element rules of the `stanza` level write,
and isort and Ruff `I001` can remove a blank line between two import groups.
The `last-word` key says who keeps those lines: `stanza`, the default, where `stanza-py format` ends with the rules,
or `formatter`, which turns those rules off.

A name can push a line past the width of the formatter, which then wraps the line and keeps the names.
The [formatter page](https://github.com/Nickelony/Stanza/blob/main/docs/python/Working-with-formatters.md) lists the gaps each tool forces and the ones left free.

## Development

Start at the repository root.

```text
cd py
python -m venv .venv
source .venv/bin/activate        # Windows: .venv\Scripts\activate
python -m pip install -e ".[dev]"
pwsh -File ../verify.ps1 -Only python
```

The gate lints the package's own code with the `stanza` preset, `ZA3055` and `ZA3056`,
minus the call rules, because the code passes its arguments by position.
The package keeps `last-word = "stanza"`,
so `stanza-py format --check` gates the layout in place of `ruff format --check`.
The suites in `tests` fix a corpus in several rule orders, round-trip it through Black and Ruff, and run every example of the rule pages.
