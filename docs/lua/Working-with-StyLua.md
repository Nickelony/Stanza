# Working with StyLua

StyLua formats each line, and Stanza's gap rules change only blank lines.
Lua's region rules can [remove empty regions](rules/remove-empty-regions.md)
or [copy the `--#region` name to `--#endregion`](rules/name-closing-region-marker.md).

A *formatter* here is StyLua, the `formatter` key picks the one that `stanza-lua format` runs,
and [`stanza-py`](../python/Working-with-formatters.md) makes the same choice with its own `formatter` key.

## Run order

In a hook chain, run StyLua first and `stanza-lua fix` second, so the last tool has seen the final layout.
Run that way, the pair leaves nothing for either tool: StyLua keeps every blank line the fix writes, and a second fix finds nothing.

The exceptions are blank lines that StyLua removes and only an opt-in rule writes:
one between the arguments of a call, from [`separate-multi-line-arguments`](rules/separate-multi-line-arguments.md),
and one above `else` or `elseif`, from [`separate-clause-keywords`](rules/separate-clause-keywords.md).

StyLua alone may still rewrite a file it formatted a moment before, so a second StyLua run tests StyLua, not the rules.

## The format command

`stanza-lua format` runs StyLua and then the rules, in the order and with the exit codes that
[the Rust page](../rust/Working-with-rustfmt.md#the-format-command) describes for `rustfmt`.

```text
stanza-lua format src
stanza-lua format --check src
```

- The text goes to StyLua through standard input and comes back through standard output.
- The command passes `--stdin-filepath` with the path of the file and `--search-parent-directories`,
  so StyLua reads the `stylua.toml` or `.stylua.toml` that governs the file.
- The command also passes `--respect-ignores`, so a file that `.styluaignore` names stays as StyLua finds it, and the rules still run on it.
- A byte order mark stays out of StyLua's way and stays in the file.
- Stanza [checks the line endings](Configuration.md#line-endings) before running StyLua.
  StyLua's `line_endings` setting controls the output and defaults to LF.

### Reset

`stanza-lua format --reset` runs the [reset](../Terms.md#reset) over each file before StyLua runs:

```text
stanza-lua format --reset src
```

- The imports it keeps a blank line between are the top-level `require` imports,
  as [`separate-import-section`](rules/separate-import-section.md) reads them, and no rule tells their groups apart.
- What StyLua ignores keeps its blank lines, as it does [under the rules](#what-stylua-keeps-and-the-rules-honor).
- By default, a reset removes the blank line below a shebang.
  The Stanza level enables [`separate-file-header`](rules/separate-file-header.md), which restores it.

## Detecting the formatter

Set `formatter = "stylua"` to require StyLua. If the command cannot find it, it exits with 2 before reading a file.

The [shared formatter settings](../rust/Working-with-rustfmt.md#detecting-the-formatter) explain how `auto`,
`none` and `--formatter` work and which directories the command searches.

Check `--syntax` in `stylua --help`. `All` covers only the dialects built into that copy of StyLua.
The default Cargo build supports Lua 5.1. For Lua 5.2 to 5.4, LuaJIT and Luau, build StyLua with `--features lua54,luajit,luau`.
If StyLua rejects a file that Stanza reads, `format` exits with 2 and leaves the file unchanged.
Set `formatter = "none"` to run the rules without StyLua.

## Gaps StyLua writes

No rule asks for a blank line at these gaps, and only the rules below remove one, because StyLua writes them whatever the file says.

| Gap | StyLua writes | Rule |
| --- | --- | --- |
| Any run of blank lines | At most one | [`collapse-extra-blank-lines`](rules/collapse-extra-blank-lines.md) cuts it to one where StyLua does not run. |
| Between a block's opener and its first statement | None | [`remove-block-padding`](rules/remove-block-padding.md) removes it where StyLua does not run. |
| Between a block's last statement and its closer | None, except above `until`, where it keeps one | [`remove-block-padding`](rules/remove-block-padding.md) removes it, and leaves the one above `until`. |
| Between a block of comments and its closer | None | [`remove-block-padding`](rules/remove-block-padding.md) removes it. The blank line below the opener stays. |

## Gaps StyLua leaves free

StyLua keeps one blank line between statements and between the fields of a table, and adds none, so every other gap belongs to the rules.
A rule that adds a blank line writes it where StyLua keeps it, and a rule that removes one leaves a gap StyLua keeps as it is:

- between statements, where the `separate-` rules may add a line;
- between a doc comment and its statement, which [`keep-doc-comment-with-declaration`](rules/keep-doc-comment-with-declaration.md) empties;
- between single-line fields or arguments, which [`keep-single-line-elements-together`](rules/keep-single-line-elements-together.md) empties;
- inside a `stylua: ignore` block, which [`remove-suppression-block-padding`](rules/remove-suppression-block-padding.md) empties.

StyLua drops every blank line between the arguments of a call, so a blank line there lasts only where StyLua does not run.

With `block_newline_gaps = "Preserve"`, StyLua keeps the blank lines at the start and end of a block,
and `remove-block-padding` still removes them, so StyLua never writes them back.
That setting also keeps the blank line [`separate-clause-keywords`](rules/separate-clause-keywords.md) writes above `elseif` and `else`,
which the default `"Never"` removes.

## What StyLua keeps and the rules honor

StyLua comments tell the rules which statements and table fields to leave alone.

- A statement or table field preceded by `-- stylua: ignore` keeps the lines inside it, including nested functions and tables.
  The rules still judge the gap above it.
- From `-- stylua: ignore start` to `-- stylua: ignore end`, the rules keep the lines inside and between the ignored statements or fields.
  Without an end comment, the range covers the rest of the block or table.
- The gaps between the comments and the first and last ignored fields can still lose extra blank lines.
  For a block of statements, [`separate-suppression-blocks`](rules/separate-suppression-blocks.md)
  and [`remove-suppression-block-padding`](rules/remove-suppression-block-padding.md) read the paired comments.
- A block of comments inside an ignored region keeps its padding.
- A Luau definitions file, named `*.d.lua` or `*.d.luau`, declares types and holds no Lua code.
  The run skips it and says so on standard error: `types.d.lua: skipped, because a Luau definitions file declares types and holds no Lua code`.

Luacheck and selene lint the code and write no blank lines, so they never conflict with the rules.
