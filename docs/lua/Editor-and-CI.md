# Stanza for Lua in the editor and CI

`stanza-lua check` reports [blank-line and region findings](Working-with-StyLua.md)
in saved Lua and Luau files without writing them.

Build `stanza-lua` in [`rust/`](../../rust/) with the [Rust toolchain](../../CONTRIBUTING.md#requirements).

```sh
cargo build --locked --release --bin stanza-lua
```

Put the directory that holds the built `stanza-lua` on the path of each program that runs it.
Keep the [configuration](Configuration.md) at the project root.

## Neovim with conform.nvim

Add this formatter to the [conform.nvim setup](https://github.com/stevearc/conform.nvim#options)
to apply the fixes on save in a project with a `stanza.toml` or `.stanza.toml`.

```lua
require("conform").setup({
    formatters_by_ft = {
        lua = { "stanza_lua" },
        luau = { "stanza_lua" },
    },
    formatters = {
        stanza_lua = {
            command = "stanza-lua",
            args = { "format", "--", "$FILENAME" },
            stdin = false,
            cwd = require("conform.util").root_file({ "stanza.toml", ".stanza.toml" }),
            require_cwd = true,
        },
    },
    format_on_save = { timeout_ms = 2000 },
})
```

- `stdin = false` gives the tool a temporary file to rewrite, because it takes no standard input.
  An exclusion that names the original file may miss the temporary name.
- `require_cwd` keeps the formatter from running when conform.nvim finds neither file.
- [`stanza-lua format`](Working-with-StyLua.md#the-format-command) can run StyLua itself.
  [Check the dialects in your StyLua build](Working-with-StyLua.md#detecting-the-formatter) and leave a separate StyLua step out of the chain.

## Pre-commit

Add a [local hook](https://pre-commit.com/#repository-local-hooks) to `.pre-commit-config.yaml`.
Use pre-commit 4.4 or later for [`language: unsupported`](https://pre-commit.com/#unsupported).

```yaml
repos:
  - repo: local
    hooks:
      - id: stanza-lua
        name: Check Lua blank lines
        language: unsupported
        entry: stanza-lua check --
        files: '\.luau?$'
```

The hook passes matching staged paths after `--`, so a file name that starts with `--` stays a path.

## GitHub Actions

Add this [step](https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax#jobsjob_idstepsrun)
after checkout, with `stanza-lua` on the runner's path.

```yaml
- name: Check Lua blank lines
  run: stanza-lua check
```

A finding or an error fails the step. The [command line](../rust/Configuration.md#command-line) lists the exit codes.
