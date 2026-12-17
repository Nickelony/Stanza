# Working with rustfmt

`rustfmt` formats each line, and Stanza's gap rules change only blank lines.
The region rules can also [remove empty regions](rules/remove-empty-regions.md)
or [copy a name to a closing comment](rules/name-closing-region-marker.md).

A *formatter* here is `rustfmt`, the `formatter` key picks the one that `stanza-rs format` runs,
and [`stanza-py`](../python/Working-with-formatters.md) makes the same choice with its own `formatter` key.

## Run order

In a hook chain, run `rustfmt` first and `stanza-rs fix` second, so the last tool has seen the final layout.
Some rules add lines that [`rustfmt` removes](#gaps-rustfmt-writes), so reversing the order can undo those fixes.

## The format command

`stanza-rs format` runs `rustfmt` and then the rules, so the rules have the last word,
then runs the two again to see whether the result settles:

```text
stanza-rs format src
stanza-rs format --check src
```

1. It formats the text of each file with `rustfmt`.
2. It fixes the formatted text with the enabled rules.
3. It formats and fixes the result again, and the result is settled when that round gives the same text.
   If not, it runs one more round.
4. It writes the last fix if the rules settled and the text differs from the original.

- If the last fix reaches the [pass limit](Configuration.md#command-line) with findings left,
  the command leaves the file unchanged, names it on standard output and exits with 1.
- A settled file gives itself back when `format` runs on it again.
  `rustfmt` alone may still remove [lines that the rules write back](#gaps-rustfmt-writes),
  so check a project with `stanza-rs format --check` and not with `cargo fmt --check`.
- If another round still changes the text, the command keeps the rules' version,
  names the file on standard error and exits with 1.
  Run the command once more. If the file stays unsettled, disable the rule or change the `rustfmt` setting it disagrees with.
- `--check` runs the same steps in memory and writes nothing.
  It lists the files it would change and the files that stay unsettled, and either one makes it exit with 1.
- The text goes to `rustfmt` through standard input and comes back through standard output,
  so `rustfmt` reads one file and never the files that a `mod` names.
- `rustfmt` runs in the real directory of the file, so it reads the `rustfmt.toml` of that project.
- Its `--edition` comes from the nearest `Cargo.toml` that has a `[package]` table, found by climbing the parents of the file.
  A manifest without a package, such as a workspace root, is passed over.
- With `edition.workspace = true`, the package inherits `edition` from `[workspace.package]`.
  The `workspace` path in `[package]` names the workspace directory relative to the package directory.
  Without that path, the search starts in the package directory and stops at the first manifest with a `[workspace]` table.
- A package without an `edition` reads as 2015.
  A file that no package manifest holds reads as 2024.
- A byte order mark stays out of `rustfmt`'s way and stays in the file.
- A file whose first line ends in CRLF keeps CRLF, although `rustfmt` writes LF for a text on standard input.
  A `newline_style` in the project's `rustfmt.toml` that is not `Auto` decides the endings instead, as it does for `cargo fmt`.
- A text with no line ending takes the ending of the platform, as `Auto` does,
  and only when the setting is `Auto` and the `--print-config` query succeeded.
- A failed `--print-config` query leaves the LF that `rustfmt` wrote, whatever endings the file had.
- A file that is itself a link behaves as the file it points at: its `rustfmt.toml`, its `newline_style` and its edition are the target's.
- A link in a parent directory moves the file for `rustfmt.toml` and `newline_style`, which `rustfmt` reads from the real directory.
  It does not move the file for the edition, which is read from the path as written, as `cargo fmt` does.
- On Unix, a `..` that steps out of a link leaves from the directory the link leads to, and the edition search follows that link.
  On Windows, the system can fold away the parent step before it resolves the link.
- No other link in the path is followed for the edition, except the file itself when it is a link.
- If the formatter fails or returns only whitespace or no text for nonblank input, the file stays unchanged.
  The command handles the other files and exits with 2.

### Reset

`stanza-rs format --reset` runs the [reset](../Terms.md#reset) over each file before step 1:

```text
stanza-rs format --reset src
```

- The imports it keeps a blank line between are the `use` and `extern crate` items of one body,
  as [`separate-import-groups`](rules/separate-import-groups.md) restores the groups of different origins, but not two groups of one origin.
- It also keeps one between two `mod` declarations without a body,
  because `rustfmt` sorts each run of them that blank lines part, and no rule writes those groups.
- An item, a statement or a file that `rustfmt` skips keeps its blank lines, edges included,
  as it does [under the rules](#files-rustfmt-skips).
- The body of a macro, from `macro_rules!` to a call such as `vec![...]`, keeps its blank lines.
- The blank line below a shebang goes, and no rule writes it back.

## Detecting the formatter

The `formatter` key defaults to `auto`.

- `auto` runs `rustfmt` when it is on the path.
  Otherwise, the command prints a note on standard error and runs the rules alone.
- `rustfmt` names the formatter, so a run that cannot find it ends with 2 before it reads a file.
- `none` runs the rules alone, with the same pass limit as `fix`. The `--check` and `--reset` flags still apply.
- `--formatter` replaces the key for the run.
- The search covers only absolute entries of the path and never the working directory,
  so a checkout cannot plant a program that `format` then runs.

## Gaps rustfmt writes

`rustfmt` writes these gaps whatever the file says, so the rules that judge them matter where it does not run.

| Gap | rustfmt writes | Rule |
| --- | --- | --- |
| Any run of blank lines | At most one, unless `blank_lines_upper_bound` says more | [`collapse-extra-blank-lines`](rules/collapse-extra-blank-lines.md) cuts a run to one. |
| Between a brace and the first or last line of a body | None, except below the opening brace of a `mod` and beside both braces of an `extern` block | [`remove-block-padding`](rules/remove-block-padding.md) removes it where `rustfmt` does not run. |
| Between two arguments or array elements | None | [`separate-multi-line-elements`](rules/separate-multi-line-elements.md) adds one beside a multi-line element, and `format` writes it back after `rustfmt`. |

The rules never write more than one blank line, so they agree with the default of `rustfmt`.

One gap differs. `rustfmt` keeps one blank line below the opening brace of a `mod`,
and both padding lines of an `extern` block, whatever the body holds.
In a body that holds only comments, it also keeps the line below the opening brace of a `fn`, an `if`, a loop, an `unsafe` block or a closure.
`remove-block-padding` removes them all, so every body reads as one with statements does,
and `rustfmt` never writes them back, so `format` settles.

## Gaps rustfmt leaves free

`rustfmt` keeps one blank line between statements, items, match arms, struct fields and enum variants, and adds none.
It does the same between the fields of a struct literal, and between parameters that stay on several lines.
Every other gap belongs to the rules.
The [rule map](../../rust/docs/Rule-map.md) lists them, and each rule page says what `rustfmt` does with its gap.

## Files rustfmt skips

The rules leave what `rustfmt` leaves, so a skipped region keeps its blank lines.

- An item or statement marked `#[rustfmt::skip]`, `#[rustfmt_skip]` or `#[cfg_attr(..., rustfmt::skip)]` keeps the lines inside it.
  The gap above it is still judged.
- A file that begins with `#![rustfmt::skip]` is left whole.
- A file that an out-of-line `mod name;` names is skipped when that `mod` carries one of those attributes.
  `cargo fmt` leaves the file alone, so the run does too and says so on standard error:

  ```text
  src/generated.rs: skipped, because `mod generated;` in src/lib.rs is marked rustfmt::skip, which leaves the file it names alone
  ```
- The skip reaches the `mod` declarations inside the skipped file and the files they name.
  It covers every listed path that resolves to the same canonical path, including symbolic links.
  When declarations reach one file through different directories, each directory can supply its own child modules.
- A `mod name;` inside an inline `mod` that carries the attribute, or that holds `#![rustfmt::skip]` inside its braces,
  is skipped too, and so is one in a file that begins with `#![rustfmt::skip]`.
  Their note reads `... lies inside a module that is marked rustfmt::skip`.
- A `#[path]` or `#[r#path]` attribute names the module file.
  It accepts an ordinary string with escapes or a raw string such as `#[path = r"dir/generated.rs"]`.
- A skip covers each path a `cfg_attr` or `r#cfg_attr` can select and the path the module uses when no condition holds.
  This applies to inline module directories too.
- Without a path attribute, `mod x;` names `x.rs` or `x/mod.rs`.
  A declaration that loads `x.rs` puts its child modules under `x/`, even when `x` is `main` or `lib`.
  A declaration that loads `x/mod.rs` or uses a path attribute puts children beside the file.
- The run follows declarations in the declaring crate's edition, even through unmarked modules outside the input list.
  It reads those files to find skips and never adds them to the files it checks or fixes.
- A listed file that Stanza recognizes as a Cargo library or binary root also supplies children beside it,
  even when another crate loads it as a module.
- Without a known root or declaration, the search starts beside `lib.rs`, `main.rs` or `mod.rs`.
  For other files it tries the directory named after the file first, then the directory that holds it.
- When files name each other as modules, the run prefers roots whose declarations all resolve without cycles.
  It honors skips from each such root. If none resolves fully, it honors skips from all competing roots.
- Each inline module adds its name to the directory of its children.
  A path attribute on the inline module supplies the directory instead.
  At the top level, a relative path starts beside the file. Inside an inline module, it starts in that module's directory.
- An absolute path names a file or directory even if the enclosing module's directory is missing.
- A `mod` that a `cfg_attr` marks is treated as skipped whatever its condition says, because the run cannot evaluate a feature.

## Other tools

- `cargo fmt` runs `rustfmt` over the crate, so `stanza-rs format` over the same paths gives the files the same formatter pass.
- Clippy lints the code and writes no blank lines, so it never conflicts with the rules.
