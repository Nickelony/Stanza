//! Finds the Rust files a command line names.

use std::io;
use std::path::PathBuf;

pub use stanza_core::files::write_atomically;

/// Lists the files to read: a file argument as given, and every `.rs` file under a directory argument.
///
/// A directory walk skips `target` and the directories whose name starts with a dot, and lists files in name order.
///
/// A directory the walk cannot read is an error, because a library caller has no list of failures to print.
pub fn collect_rust_files(paths: &[PathBuf]) -> io::Result<Vec<PathBuf>> {
    let collected = stanza_core::files::collect_files(paths, &["rs"], &|_| false)?;

    match collected.failures.first() {
        Some((path, error)) => Err(io::Error::new(
            error.kind(),
            format!("{}: {error}", path.display()),
        )),
        None => Ok(collected.files),
    }
}
