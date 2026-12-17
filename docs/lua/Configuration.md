# Configuration

`stanza-lua` reads the `[lua]` table of `stanza.toml` or `.stanza.toml`, and the lookup, the flags, the errors and the exit codes
are those of [`stanza-rs`](../rust/Configuration.md), which owns the shared text.
This page lists what differs for Lua.

```toml
[lua]
level = "stanza"
return-gaps = "multiline-or-unrelated"
enable = ["remove-block-padding"]
disable = ["separate-declaration-runs"]
exclude = ["vendor/**", "*.generated.lua"]
formatter = "stylua"
```

The [Lua configurator](https://nickelony.github.io/Stanza/lua/) writes the `[lua]` table.
[Editor and CI](Editor-and-CI.md) gives examples for conform.nvim, pre-commit and GitHub Actions.

## Keys

The keys are the [Rust keys](../rust/Configuration.md#keys), and only `formatter` takes other values:
`auto` takes StyLua when it is on the path, and `stylua` or `none` name it.
[`separate-jump-statements`](rules/separate-jump-statements.md#options) explains how `return-gaps` treats a return of several values.
[Working with StyLua](Working-with-StyLua.md) says what `stanza-lua format` does with it.

In Lua, `recommended` adds [a blank line after the opening imports](rules/separate-import-section.md) to the cleanup at `minimal`.
Select `stanza` for Stanza's full style. Opt-in rules need an explicit `enable` at every level.
The levels of the Lua rules are in the [rule map](../../rust/docs/Rule-map.md#mirrored).

## Receiver groups

`receiver-roots` and `receiver-comparison` choose the receivers that [`separate-receiver-groups`](rules/separate-receiver-groups.md)
and [`keep-receiver-groups-together`](rules/keep-receiver-groups-together.md) read, as the [Rust keys](../rust/Configuration.md#receiver-groups) do,
and `--receiver-roots` and `--receiver-comparison` set them for one run.

```toml
[lua]
enable = ["separate-receiver-groups", "keep-receiver-groups-together"]
receiver-roots = ["db", "cache"]
receiver-comparison = "path"
```

- An operation is a method call such as `db:save()`, or an assignment to one field or index, a compound one included,
  such as `db.name = v`, `db[k] = v` or `db.n += 1`.
- An [assertion](rules/separate-assertion-runs.md) such as `assert:check(x)` stays outside receiver groups even with `["*"]`.
- A call with a dot, as `M.f()`, calls a function of a module, so it is no operation on `M`.
- A receiver is a name and the fields after it, without the method called or the field assigned, and a leading `self` is dropped.
  A call or an index in the path makes it no receiver, and so does `self` alone.

## Command line

```text
stanza-lua check  [paths] [--config FILE] [--level L] [--enable RULES] [--disable RULES] [--exclude GLOB]
                  [--receiver-roots NAMES] [--receiver-comparison C] [--region-padding P] [--return-gaps G]
stanza-lua fix    [paths] [--config FILE] [--level L] [--enable RULES] [--disable RULES] [--exclude GLOB]
                  [--receiver-roots NAMES] [--receiver-comparison C] [--region-padding P] [--return-gaps G]
stanza-lua format [paths] [--config FILE] [--level L] [--enable RULES] [--disable RULES] [--exclude GLOB]
                  [--receiver-roots NAMES] [--receiver-comparison C] [--region-padding P] [--return-gaps G]
                  [--formatter F] [--check] [--reset]
stanza-lua rules
stanza-lua metadata [--write FILE]
stanza-lua --version
```

The [Rust page](../rust/Configuration.md#command-line) describes the arguments, the exit codes, the summary line and the `metadata` command.

- A directory walk reads every `.lua` and `.luau` file, and skips what [the Rust walk](../rust/Configuration.md#command-line) skips.
- A Luau definitions file is skipped, as [the formatter page](Working-with-StyLua.md#what-stylua-keeps-and-the-rules-honor) says.
- `--reset` runs the [reset](../Terms.md#reset) over each file before StyLua, as [Reset](Working-with-StyLua.md#reset) says.

## Line endings

A file can mix LF and CRLF line endings.
If any carriage return (CR) has no line feed (LF) immediately after it, `check`, `fix` and `format` report the line and exit with 2.
The file stays unchanged, even with `--reset`, and Stanza never sends it to StyLua.
A bare CR can end a Lua comment where the parser still sees comment text, so a fix could erase code.

## Dialects

`stanza-lua` reads a file as Lua 5.1 to 5.4, LuaJIT and Luau at once.
If that fails, it reads the file without Luau, whose type assertion looks like a label, and then as Lua 5.1 and as Luau, where `goto` is a name.
If every reading fails, the error is the one of the reading that got furthest.

The parser refuses some valid Lua. The command then reports a syntax error, exits with 2 and leaves the file unchanged.

| Refused | Write instead |
| --- | --- |
| A semicolon that ends no statement, such as a second `;` or one that opens a block | Remove the semicolon |
| A `break` above other statements of its block | `do break end` |
| A blank line after `\z` in a string | Remove the blank line |
| `goto` as a name in a file that also has a label, a `goto` statement or a LuaJIT number such as `10ULL` | Rename it |
| A first line that starts with `#` but not with `#!` | Start it with `#!`, or with `--` for a comment |

StyLua reads only [the dialects of its build](Working-with-StyLua.md#detecting-the-formatter),
so `format` can fail on a file that `check` and `fix` read.

## Silencing

- `-- stanza: ignore` and `-- stanza: ignore-file` work as the [Rust comments](../rust/Configuration.md#silencing) do, in Lua comment syntax.
- A comment that trails a closing `end`, `else` or `elseif` silences the gap above it,
  which is where `remove-block-padding` finds padding at the end of a block.
  The rule leaves the blank line above `until` alone, so that gap needs no comment.
- Line comments and long comments such as `--[[ stanza: ignore ]]` both count.
- `-- stylua: ignore` stays what it is, and the rules honor it as [the formatter page](Working-with-StyLua.md#what-stylua-keeps-and-the-rules-honor) says.
