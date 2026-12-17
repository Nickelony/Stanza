//! Finds the Lua files a command line names.

use std::io;
use std::path::PathBuf;

use stanza_core::cli::Skipped;
pub use stanza_core::files::write_atomically;

/// The extensions of the files a directory walk lists.
pub const EXTENSIONS: &[&str] = &["lua", "luau"];

/// Lists the files to read: a file argument as given, and every `.lua` and `.luau` file under a directory argument.
///
/// A directory walk skips `target` and the directories whose name starts with a dot, and lists files in name order.
///
/// A directory the walk cannot read is an error, because a library caller has no list of failures to print.
pub fn collect_lua_files(paths: &[PathBuf]) -> io::Result<Vec<PathBuf>> {
    let collected = stanza_core::files::collect_files(paths, EXTENSIONS, &|_| false)?;

    match collected.failures.first() {
        Some((path, error)) => Err(io::Error::new(
            error.kind(),
            format!("{}: {error}", path.display()),
        )),
        None => Ok(collected.files),
    }
}

/// Names the files of a run that are no Lua: a Luau definitions file, which holds `declare` statements and no code.
#[must_use]
pub fn skipped_files(files: &[PathBuf]) -> Vec<Skipped> {
    files
        .iter()
        .filter(|file| is_definitions_file(file))
        .map(|file| Skipped {
            path: file.clone(),
            reason: "a Luau definitions file declares types and holds no Lua code".to_string(),
        })
        .collect()
}

fn is_definitions_file(path: &std::path::Path) -> bool {
    let name = path
        .file_name()
        .map(|name| name.to_string_lossy().to_lowercase())
        .unwrap_or_default();

    name.ends_with(".d.lua") || name.ends_with(".d.luau")
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_definitions_file_is_skipped_with_a_reason() {
        let files: Vec<PathBuf> = ["a.lua", "types.d.lua", "dir/api.D.LUAU", "b.luau"]
            .map(PathBuf::from)
            .to_vec();

        let skipped = skipped_files(&files);
        let paths: Vec<_> = skipped.iter().map(|skipped| skipped.path.clone()).collect();

        assert_eq!(
            paths,
            [
                PathBuf::from("types.d.lua"),
                PathBuf::from("dir/api.D.LUAU")
            ]
        );
        assert!(skipped[0].reason.contains("definitions file"));
    }
}
