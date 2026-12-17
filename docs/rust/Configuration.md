# Configuration

`stanza-rs` reads the `[rust]` table of the nearest `stanza.toml` or `.stanza.toml` that has the table,
searching from the working directory upward. `stanza.toml` wins over `.stanza.toml` in one directory.
`--config <file>` names the file, and a file without the table gives the defaults.
`--level` sets the level for one run, and `--enable` and `--disable` extend the keys of the same names.
`disable` applies last, so a rule that both name stays off.

```toml
[rust]
level = "stanza"
return-gaps = "multiline-or-unrelated"
enable = ["remove-block-padding"]
disable = ["separate-declaration-runs"]
exclude = ["generated/**", "vendor/"]
formatter = "rustfmt"
```

The same file can hold a `[lua]` table for [`stanza-lua`](../lua/Configuration.md), which works the same way,
and each tool reads only its own table.
This page owns what the two share: the lookup, the keys, the globs, the command line and the silencing comments.

An unknown key, a value of the wrong type, an unknown rule name and a word the key does not list are each an error.
The error names the key, and the command exits with code 2.
A bad option on the command line names the flag the same way.

The [Rust configurator](https://nickelony.github.io/Stanza/rust/) writes the `[rust]` table.
[Editor and CI](Editor-and-CI.md) gives examples for rust-analyzer, pre-commit and GitHub Actions.

## Keys

| Key | Default | Effect |
| --- | --- | --- |
| `level` | `"recommended"` | The preset to start from: `none`, `minimal`, `recommended` or `stanza`. |
| `enable` | `[]` | Rules to add to the preset, each by name. An opt-in rule is in no preset, so it needs this key or `--enable`. |
| `disable` | `[]` | Rules to remove from the preset, each by name. |
| `exclude` | `[]` | Globs for the paths to skip, read from the working directory. `**` crosses directories and `dir/**` skips a tree. |
| `formatter` | `"auto"` | The formatter that `stanza-rs format` runs first: `auto` takes `rustfmt` when it is on the path, and `rustfmt` or `none` name it. The other commands ignore it. |
| `receiver-roots` | `[]` | The names that select the receivers whose operations form groups, as [Receiver groups](#receiver-groups) says. The `[rust]` and `[lua]` tables take it. |
| `receiver-comparison` | `"root"` | Whether two selected receivers are the same by their first name, `root`, or by their whole path, `path`. The `[rust]` and `[lua]` tables take it. |
| `region-padding` | `"padded"` | Whether [`separate-region-markers`](rules/separate-region-markers.md#options) writes the blank lines inside a region too, `padded`, or only those outside it, `tight`, where no rule writes a blank line below an opening marker or above a closing one. |
| `return-gaps` | `"multiline"` | When [`separate-jump-statements`](rules/separate-jump-statements.md#options) adds a blank line above a value return. Choose `multiline`, `multiline-or-unrelated` or `unrelated`. |

A level enables the rules declared at its own level and at the levels below it, and `none` enables no rule.
Each [rule page](rules/remove-block-padding.md) names its level, and the [rule map](../../rust/docs/Rule-map.md) lists them all.

In Rust, `minimal` and `recommended` enable the same cleanup rules.
The [Rust Style Guide](https://doc.rust-lang.org/style-guide/#blank-lines) allows zero or one blank line between items or statements.
For Stanza's choice of where to put that line, select `stanza`.
Opt-in rules need an explicit `enable` at every level.

## Receiver groups

`receiver-roots` selects the receivers whose operations [`separate-receiver-groups`](rules/separate-receiver-groups.md)
and [`keep-receiver-groups-together`](rules/keep-receiver-groups-together.md) read,
and `receiver-comparison` chooses when two of them are the same.

```toml
[rust]
enable = ["separate-receiver-groups", "keep-receiver-groups-together"]
receiver-roots = ["db", "cache"]
receiver-comparison = "path"
```

- An entry is a name, and it selects every receiver whose path holds that name, so `"db"` selects `db` and `self.db.items`.
  `["*"]` selects every receiver that is a path of names, and an empty list selects none.
- A blank entry, a path such as `"a.b"`, `"_"` and `"*"` beside a name are each an error.
- A receiver is a path of names and fields, without the method called or the field assigned, and a leading `self` is dropped.
  A call, an index or a macro in the path makes it no receiver, and so does `self` alone.
- Write a Rust name without `r#`. The entry `"answer"` selects `r#answer` too, and `item.r#answer` and `item.answer` share a path.
- A path with `::`, as in `a::b.c()` or `Self::X.go()`, is never a receiver.
- With `receiver-comparison = "root"`, the default, two operations share a group when their receivers start with the same name,
  so `item` and `item.child` are one group. The key takes the values of the C# `stanza_receiver_comparison`.
- With `"path"` they share one when their whole receivers match, so `item.child.save()` and `item.child.name = x` are one group.
  `item.child = x` is not in it, because its receiver is `item`.
- `--receiver-roots` and `--receiver-comparison` set the keys for one run, as `--receiver-roots db,cache` or `--receiver-roots '*'`,
  and an empty `--receiver-roots ''` selects none, while a blank entry, as in `db,,cache`, is an error, as it is in the key.
- The keys select nothing for [`separate-invocation-runs`](rules/separate-invocation-runs.md), which reads calls as it does without them.

## Patterns

An `exclude` entry is a shell-style glob, read from the working directory:

- `*` matches within one path segment, `**` crosses directories and `?` matches one character.
- A trailing `/` or `/**` is dropped, and an entry without a `/` left matches any path segment,
  so `generated/**` also excludes `src/generated`.
- Use `./generated/**` to skip only the `generated` directory in the working directory.
  The pattern `../generated` names a sibling directory.
- An absolute pattern can use a link or a short name before the first segment with `*` or `?`.
  For example, if `/work` links to `/project`, `/work/gen/*.rs` also matches `/project/gen/a.rs`.
- On Windows, `\` also separates path segments.
  Absolute patterns and those starting with `./` or `../` ignore ASCII letter case, even in case-sensitive directories.
- A walk skips a matching directory even when you name it on the command line.
- A link that resolves within the working directory matches by its target alone, even when named directly.
  [`stanza-py`](../python/Configuration.md#command-line) also checks the link's own name.
  A link to a file outside the working directory is compared as written.
- The operating system decides how a parent step follows a directory link.
  On Unix, `..` steps up from the directory the link points to.
- The command checks exclusions again before reading each file, because a link can change after the directory walk.
- For a `src/gen.rs` that links to `vendor/gen.rs`, `exclude = ["vendor/gen.rs"]` matches it
  and `exclude = ["src/gen.rs"]` does not.

## Command line

```text
stanza-rs check  [paths] [--config FILE] [--level L] [--enable RULES] [--disable RULES] [--exclude GLOB]
                 [--receiver-roots NAMES] [--receiver-comparison C] [--region-padding P] [--return-gaps G]
stanza-rs fix    [paths] [--config FILE] [--level L] [--enable RULES] [--disable RULES] [--exclude GLOB]
                 [--receiver-roots NAMES] [--receiver-comparison C] [--region-padding P] [--return-gaps G]
stanza-rs format [paths] [--config FILE] [--level L] [--enable RULES] [--disable RULES] [--exclude GLOB]
                 [--receiver-roots NAMES] [--receiver-comparison C] [--region-padding P] [--return-gaps G]
                 [--formatter F] [--check] [--reset]
stanza-rs rules
stanza-rs metadata [--write FILE]
stanza-rs --version
```

- A path is a file or a directory, and a command without one reads the working directory.
  Standard input and `--diff` are not supported.
- A directory walk reads every `.rs` file, and it skips `target`, every directory whose name starts with a dot
  and every link to a directory, so a loop of links lists each file once.
  On Windows a directory junction counts as a link.
- `--enable`, `--disable` and `--exclude` each split their value at commas and may repeat.
  `--receiver-roots` splits its value at commas too, and replaces the key, as [Receiver groups](#receiver-groups) says.
- An option value that starts with `--` needs an equals sign, as in `--exclude=--check`.
  A missing glob in `--exclude --check` ends the command with 2 before it handles a file.
- The command treats every argument after `--` as a path, even if it starts with a dash.
- `--region-padding` and `--return-gaps` replace their keys for one run.
- `check` exits with 0 for clean files and with 1 for any finding from an enabled rule that no comment silences.
  For example, `stanza-rs check --level none --enable remove-empty-regions example.rs` exits with 1
  when `example.rs` holds only `//#region A` and `//#endregion` on consecutive lines.
- `fix` exits with 1 when a file does not settle.
  It names the file on standard output, as `a.rs: did not settle after 8 passes, left as written`, and leaves the file as it was.
- Every run ends with a summary line on standard error, such as `313 files, 101155 lines, 4520 findings, 0 not settled, 0 errors in 85.71s`.
- A path that is missing ends the command with 2 before a file is handled, as `could not list the files: path: no such file or directory`.
  A path is missing when it is absent, leads through something that is no directory, such as `a.rs/x.rs`,
  or is a link that dangles or loops.
- The command reports each read, parse or write failure as `path: error: <reason>`.
  It expects UTF-8 and reports directories it cannot open.
- If the tool cannot copy file permissions to the temporary file, it leaves the original in place.
- Before replacing a file, `fix` and `format` check that the path still leads to the same file and its bytes still match what they read.
  A mismatch causes a write error.
  A save between the final check and the replacement can still be lost.
- The other files are still handled, and the command exits with 2 after them, as `stanza-py` does.
- A file that the run leaves out is named on standard error as `path: skipped, because <reason>`.
  The [`mod` skip](Working-with-rustfmt.md#files-rustfmt-skips) is one such reason.
- `format` runs `rustfmt` and the rules, as the [formatter page](Working-with-rustfmt.md#the-format-command) says.
- `--reset` runs the [reset](../Terms.md#reset) over each file before `rustfmt`, as [Reset](Working-with-rustfmt.md#reset) says.
  Given with `--check`, it ends the command with 2 before a file is handled.
- `stanza-rs rules` lists the levels, names and messages.
- `stanza-rs metadata` prints the keys, levels, formatter choices and rules as JSON, and `--write FILE` writes them to a file.
  The crate stores that output as `metadata.json`, so a tool can list what `stanza-rs` accepts without running it.

## Silencing

- `// stanza: ignore` on the first line of the statement or item below a gap silences every finding there,
  and `// stanza: ignore separate-declaration-runs, remove-block-padding` names the rules.
- A comment alone on the line directly above the statement speaks for the gap above it, as a trailing comment does.
- A comment that trails a closing `}` silences the gap above that brace, which is where `remove-block-padding` finds padding at the end of a body.
- `// stanza: ignore-file` alone on a line silences the whole file, and `// stanza: ignore-file <rules>` names the rules to silence.
- Only a comment counts, so those words in a string do nothing, and neither do the words in a comment inside a macro body.
  Line, block and doc comments all count.
- A silenced rule that adds a blank line leaves its gap as written.
- A silenced rule that removes blank lines hands its gap to the next rule that claims it.
  A silenced `remove-block-padding` leaves the padding beside the brace,
  and [`collapse-extra-blank-lines`](rules/collapse-extra-blank-lines.md) still cuts a run of two or more there to one.
- `#[rustfmt::skip]` stays what it is, and the rules honor it as [the formatter page](Working-with-rustfmt.md#files-rustfmt-skips) says.
