# Stanza for Rust in the editor and CI

`stanza-rs check` reports [blank-line and region findings](Working-with-rustfmt.md)
in saved Rust files without writing them.

Build the tool from a Stanza checkout in [`rust/`](../../rust/) with the [Rust toolchain](../../CONTRIBUTING.md#requirements).

```sh
cargo build --locked --release --bin stanza-rs
```

Put the directory that holds the built `stanza-rs` on the path of each program that runs it.
Run the examples from the project root so the tool finds the same [configuration](Configuration.md).

## VS Code with rust-analyzer

Keep rust-analyzer's [formatter and check commands](https://rust-analyzer.github.io/book/configuration.html).
Its formatter reads standard input, and its check command must write JSON.
`stanza-rs` reads files and reports text, so run it as a separate [VS Code task](https://code.visualstudio.com/docs/debugtest/tasks).

Save this example as `.vscode/tasks.json` in the project.

```json
{
  "version": "2.0.0",
  "tasks": [
    {
      "label": "Check Rust blank lines",
      "type": "process",
      "command": "stanza-rs",
      "args": ["check"],
      "problemMatcher": []
    }
  ]
}
```

Save the files, then choose **Tasks: Run Task** and **Check Rust blank lines**.
Read the findings in the task terminal.
To apply the fixes with `rustfmt`, run [`stanza-rs format`](Working-with-rustfmt.md#the-format-command).

## Pre-commit

Add a [local hook](https://pre-commit.com/#repository-local-hooks) to `.pre-commit-config.yaml`.
The [`unsupported` language](https://pre-commit.com/#unsupported) runs the binary on the path and needs pre-commit 4.4 or later.

```yaml
repos:
  - repo: local
    hooks:
      - id: stanza-rs
        name: Check Rust blank lines
        language: unsupported
        entry: stanza-rs check
        files: '\.rs$'
        pass_filenames: false
```

A staged Rust file triggers a check of the project.
Checking the whole tree lets the tool see a [skip on a module declaration](Working-with-rustfmt.md#files-rustfmt-skips)
even when only the file it names changed.

## GitHub Actions

Add this [step](https://docs.github.com/en/actions/reference/workflows-and-actions/workflow-syntax#jobsjob_idstepsrun)
after checkout, with `stanza-rs` on the runner's path.

```yaml
- name: Check Rust blank lines
  run: stanza-rs check
```

A finding or an error fails the step. The [command line](Configuration.md#command-line) lists the exit codes.
