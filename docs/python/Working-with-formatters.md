# Working with formatters

Black and `ruff format` own some blank lines and leave the rest as written.
Python Stanza writes the blank lines they leave free and the parameter names of calls, which they never write.
A few rules of the `stanza` level write a blank line that a formatter or an import sorter removes,
and the [`last-word`](#who-has-the-last-word) key says which of the two keeps it.

A *formatter* here is Black or `ruff format`, the `formatter` key picks the one that `stanza-py format` runs,
and the C# analyzers make the same choice with [`StanzaFormatter`](../csharp/Presets.md)
and [`stanza-format --layout`](../csharp/Format-command-reference.md#layout).

## Run order

Only the round trip is order-free for the rules that lay out blank lines: a file that one tool has settled stays as written when the other runs.
The round trip suite fixes a corpus and formats the result, then formats the corpus and fixes the result, and expects no change in either case.

In a hook chain, run the formatter first and `stanza-py fix` second, so the last tool has seen the final layout.
When a call rule is enabled, the chain depends on `last-word`, as the [next section](#names-and-line-width) says:
under `"stanza"` the fix still runs last, and under `"formatter"` the formatter does.

The two orders can still end in different texts when a rule removes a blank line.
A formatter can join a statement onto one line, as Black does with a backslash continuation,
and a blank line that a rule wrote beside the multi-line statement then stands beside a single-line statement.
The next run of `ZA3055` or `ZA3052` removes it, so those rules want the formatter to run first.

## Names and line width

A name that a call rule writes can push a line past the width the formatter keeps, and the formatter then wraps the call and keeps the names.
A fix that runs after the formatter can leave such a line.
`stanza-py format` settles it under either `last-word` value, so a hook chain can run it alone.

- Under `last-word = "stanza"`, while `ZA3501` or `ZA3502` is enabled, a chain runs the formatter, `fix`, the formatter and `fix` again.
  The formatter wraps a call that a name widened, and the fix writes back its lines.
- Under `"stanza"` the chain runs no `--check` of the formatter, because the formatter would remove the lines the element and import rules write.
- Under `last-word = "formatter"`, the chain runs the formatter once more after `fix` whenever `ZA3501` or `ZA3502` is enabled.

## Who has the last word

Black and `ruff format` remove every blank line inside brackets,
and isort and Ruff `I001` remove the blank line between an `import` line and a `from` line of one section.
These rules write such a line:

- [`ZA3141`](rules/ZA3141-separate-multi-line-collection-elements.md), [`ZA3151`](rules/ZA3151-separate-multi-line-arguments.md)
  and [`ZA3161`](rules/ZA3161-separate-multi-line-parameters.md), the separating halves of the element pairs;
- [`ZA3020`](rules/ZA3020-separate-import-groups.md), which separates the imports of different kinds.

They are in the `stanza` level, and the `last-word` key of `[tool.stanza]`, or `--last-word`, says who keeps their lines:

| Value | The rules | `stanza-py format` | CI gate |
| --- | --- | --- | --- |
| `"stanza"`, the default | Stay on. | Ends with the rules, which write back the lines the formatter removed. | `stanza-py format --check`, not `black --check` or `ruff format --check`, which fail on those lines. |
| `"formatter"` | Off, and the tight half of each element pair, such as [`ZA3142`](rules/ZA3142-keep-multi-line-collection-elements-together.md), is on in its place. | Ends with the formatter, as it always did. | Any of them: no run of the formatter reverts a fix. |

- Pick `"stanza"` when `stanza-py format` is the only formatting step the team runs,
  and turn off format-on-save, which drops the lines until the next run.
- Pick `"formatter"` when Black or `ruff format` also runs on its own, in an editor, a hook or CI.
- Pick `"formatter"` too when only isort or Ruff `I001` runs on its own,
  unless `lines-between-types = 1` makes it keep the line `ZA3020` writes.
- The value changes only the `stanza` level, because no lower level holds `ZA3020` or the separating element rules.
  A rule named in `enable` stays on under either value, and a rule named in `disable` stays off.
- `ZA3020` has no tight half, so `"formatter"` only turns it off.
- The other rules agree with the formatters, so both values keep them,
  such as [`ZA3051`](rules/ZA3051-collapse-extra-blank-lines.md), [`ZA3701`](rules/ZA3701-keep-decorator-with-definition.md)
  and the single-line element rules.
- The C# analyzers make the same choice with the `StanzaFormatter` property, whose `stanza-format` value is `"stanza"`
  and whose `csharpier` value is `"formatter"`.

## The format command

`stanza-py format` runs the formatter and the rules in that order,
then runs the two again to see whether the result settles:

```text
stanza-py format src tests
stanza-py format --check src tests
```

1. It formats the text of each file with the formatter that [detection](#detecting-the-formatter) finds, or that `--formatter` or the `formatter` key names.
2. It fixes the formatted text with the enabled rules.
3. Under `last-word = "stanza"`, it formats and fixes the result again, and the result is settled when that round gives the same text.
   Otherwise it takes the new text and runs one more round, as when a name widened a line.
4. Under `last-word = "formatter"`, it formats the fixed text once more, and the result is settled when that run changes nothing.
   Otherwise it fixes the formatted text and formats it a last time, and the result is settled when that run changes nothing.
5. It writes the file when the result differs from the file.

- A settled file gives itself back when `format` runs on it again, so a second `format` writes nothing.
  Under `"stanza"` the formatter alone may still remove the lines that the rules write back, and the check ignores them.
- An unsettled file is one where another round still changes what the rules wrote.
  The command still writes the fixed text, names the file on standard error, and exits with 1.
- Run the command once more after an unsettled file. If the file stays unsettled, disable the rule or change the formatter setting it disagrees with.
- `--check` runs the same steps in memory and writes nothing.
  It names each file it would change and each file that is unsettled, and exits with 1 for either.
- The formatter is found on the path, else as a module of the interpreter that runs `stanza-py`.
  A run that finds no formatter, or whose formatter is not installed, ends with 2 before it reads a file.
- Neither search looks in the current directory, so a checkout cannot plant a program or a module that `format` then runs.
- A formatter that refuses a file exits with 2 after the other files are handled.
- The formatter reads its own configuration for the path of each file, such as `[tool.ruff]` or `[tool.black]`.
- Black and Ruff ignore ordinary exclusions such as Ruff's `extend-exclude` because the command sends each file through standard input.
- With `force-exclude`, the formatter leaves the layout alone but Stanza still applies its fixes.
  On Windows, Black can return CRLF in place of LF, and the command writes those line endings even when no rule applies.
  To skip both steps for `target.py`, set `exclude = ["target.py"]` in `[tool.stanza]`.
- `--formatter none` and `formatter = "none"` skip the formatter steps, so the command then behaves as `fix`.
- The command formats each file through standard input, at most three times.

### Reset

`stanza-py format --reset` runs the [reset](../Terms.md#reset) over each file before step 1:

```text
stanza-py format --reset src
```

- The imports it keeps a blank line between are import statements of one body,
  as [`ZA3020`](rules/ZA3020-separate-import-groups.md) cannot tell the groups an import sorter writes.
- The reset keeps blank lines inside strings, including expressions in f-strings and template strings.
  A debug field such as `f"{x=}"` prints the text of its expression.
  If the reset changes the syntax tree, the command skips the file before invoking the formatter and exits with 2.
- The reset keeps every blank line inside a [formatter region](../../py/docs/Quirks.md#comments).
  The suppression rules can still change the padding at its edges afterward.
- The formatter runs afterward, so it writes back the blank lines it forces around a function or a class.

## Detecting the formatter

The `formatter` key defaults to `auto`, which takes the first of these that holds:

1. Ruff, when the project configures it with a `[tool.ruff]` table in `pyproject.toml`, a `ruff.toml` or a `.ruff.toml`.
2. Black, when the project configures it with a `[tool.black]` table.
3. Ruff when it is installed, else Black when it is installed.
4. Nothing: the command exits with 2 and says to configure a formatter, install one, or pass `--formatter none`.

- The search starts at the directory of the Stanza configuration file, else at the directory of the first path,
  and climbs through the parents.
- The nearest directory that configures either formatter decides, and Ruff wins inside it.
- A configured formatter that is not installed ends the run with 2, because the project asked for it.
  It does not fall back to the other formatter.
- `ruff`, `black` and `none` skip the search, and `--formatter` replaces the key.

```text
$ stanza-py format src    # pyproject.toml holds a [tool.black] table, and Ruff is installed too
formatted src/app.py
1 file formatted, 0 unsettled.

$ stanza-py format src    # nothing configured, nothing installed
stanza-py: error: no formatter found: the project configures neither Ruff nor Black, and neither is installed. Configure one with [tool.ruff] or [tool.black], install ruff or black, or run with --formatter none.
```

## Gaps a formatter forces

The formatter writes these gaps whatever the file says.
Most rules leave them, and the table names each rule that asks for or removes a blank line there.

| Gap | The formatter writes | Rule |
| --- | --- | --- |
| Above and below a `def` or `class`, a decorator and a block that ends in one | Two blank lines at the top level, one in a body | None. [`ZA3051`](rules/ZA3051-collapse-extra-blank-lines.md) keeps two at the top level. |
| Below a decorator | No blank line | [`ZA3701`](rules/ZA3701-keep-decorator-with-definition.md) removes them too. |
| Between two elements of a list, two arguments or two parameters | No blank line | The single-line element rules remove them too, and the multi-line element rules write one, which `last-word` settles. |
| Between the methods of a class, and between an attribute and a method | One blank line | None. |
| Below the module docstring | Exactly one blank line | [`ZA3022`](rules/ZA3022-separate-file-header.md) asks for one. |
| Below a class docstring | One blank line, with a Black exception below | [`ZA3802`](rules/ZA3802-separate-class-docstring.md) asks for one. |
| Below a run of imports, when a statement follows at the same depth | One blank line, and Ruff keeps a second one | [`ZA3019`](rules/ZA3019-separate-import-section.md) asks for one. |
| Between a block that ends in a function or class and the `elif`, `else`, `except` or `finally` that continues it | One blank line | None. |
| Between a `case` clause that ends in a function or class and the next clause | One blank line from Black, and none from Ruff | [`ZA3111`](rules/ZA3111-separate-multi-line-cases.md) adds it where it is missing, and [`ZA3112`](rules/ZA3112-keep-multi-line-cases-together.md) leaves it. |
| Between the header of a block that is no function or class, such as an `if` or a `try`, and a function or class that opens it | One blank line | None. |
| Any run of blank lines | At most two at the top level and one in a body | [`ZA3051`](rules/ZA3051-collapse-extra-blank-lines.md) keeps one, or two beside a top-level definition. |

- A gap beside a function or class includes the gap below a block whose last statement is one, such as an `if` that ends in a nested `def`.
- Overload stubs, as in `@overload` followed by `def f(a: int) -> int: ...`, keep the zero or two blank lines the file had.
  They are definitions, so the rules leave them.
- `ZA3022` and `ZA3019` ask for the blank line the formatter forces anyway, so they matter for a project that runs no formatter.
- Black can leave out the blank line after a class docstring in parentheses or one made of adjacent string literals.
  It keeps the line that `ZA3802` adds.

## Gaps the formatters leave free

Black and Ruff keep one blank line between statements in a body and add none, so every other gap belongs to the rules:

- between two statements of a function, a loop, a `with` block, a `try` clause, a `match` case or a module,
  none of which is a definition or an import;
- between the last statement of a block and the `elif`, `else`, `except` or `finally` that continues it,
  which [`ZA3201`](rules/ZA3201-separate-clause-keywords.md) may add and [`ZA3202`](rules/ZA3202-keep-clause-keywords-adjacent.md) may remove;
- between two `case` clauses of a `match` statement, which [`ZA3111`](rules/ZA3111-separate-multi-line-cases.md) may add
  and [`ZA3112`](rules/ZA3112-keep-multi-line-cases-together.md) and [`ZA3113`](rules/ZA3113-keep-single-line-cases-together.md) may remove;
- between a function docstring and the statement below it, which [`ZA3905`](rules/ZA3905-keep-docstring-with-body.md) may remove,
  as pydocstyle `D202` asks, and [`ZA3801`](rules/ZA3801-separate-docstring-from-body.md) may add;
- between the two statements that follow a docstring, which [`ZA3054`](rules/ZA3054-keep-two-units-together.md) may remove;
- between a block header and the first line of its body, which [`ZA3203`](rules/ZA3203-remove-block-padding.md) may remove:
  `ruff format` removes it under every header but `def`, Black keeps it under every header, and both remove it above a function or class docstring;
- between a comment and the statement it leads, which no rule touches, but for the comments of the file header,
  where [`ZA3022`](rules/ZA3022-separate-file-header.md) adds one.

## Gaps the rules leave for another reason

- A region between `# fmt: off` and `# fmt: on` keeps the blank lines between its statements, as the [quirks](../../py/docs/Quirks.md#comments) say.
  Only the lines beside its two comments are judged: [`ZA3403`](rules/ZA3403-separate-suppression-blocks.md) writes the ones outside them,
  and the ones directly inside them go to [`ZA3404`](rules/ZA3404-remove-suppression-block-padding.md) under `tight`
  and to `ZA3403` under `padded`.
- `ZA3054` skips a container that holds an import, a definition, a shebang or a module or class docstring, because the formatter forces the gap there.
  Without that skip, the rule would remove a blank line the formatter writes back.

## Other tools

- pycodestyle `E301` to `E306` ask for the blank lines around definitions, which the formatters already write.
  `E303` rejects more than two blank lines at the top level and more than one in a body, and the rules never write more than one.
- `isort` and Ruff `I001` order and group the imports, and write the blank lines between their sections.
  `ZA3019` owns the blank line below the last import of a run, and [`ZA3020`](rules/ZA3020-separate-import-groups.md)
  writes one between two imports of different kinds, which the sorters keep only with `lines-between-types = 1`.
- Tools that rewrite code, such as `autoflake`, run before the rules, and the rules never move a statement.

The tests run Black 26 and Ruff 0.17 with their default style and a line length of 88.
