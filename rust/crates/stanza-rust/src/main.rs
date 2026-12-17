//! The `stanza-rs` command: `check` prints findings and `fix` writes them.

use std::process::ExitCode;

fn main() -> ExitCode {
    stanza_core::cli::run(&stanza_rust::TOOL)
}
