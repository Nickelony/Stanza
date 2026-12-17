//! How `stanza-lua format` runs StyLua: on one file through standard input, named so StyLua finds its `stylua.toml`.

use std::ffi::OsString;
use std::path::Path;

use stanza_core::formatter::FormatterSpec;

/// StyLua reads the text from standard input and takes the path of the file to find the nearest `stylua.toml`,
/// searching the parent directories of the file, and the nearest `.styluaignore` too, which `--respect-ignores` makes it honor.
pub const FORMATTER: FormatterSpec = FormatterSpec {
    name: "stylua",
    arguments,
    validate_input: crate::source::validate_line_endings,
    in_file_directory: false,
    keeps_crlf: None,
};

fn arguments(path: &Path) -> Vec<OsString> {
    let filename = if path.as_os_str().as_encoded_bytes().starts_with(b"-") {
        Path::new(".").join(path).into_os_string()
    } else {
        path.as_os_str().to_os_string()
    };

    vec![
        OsString::from("--search-parent-directories"),
        OsString::from("--respect-ignores"),
        OsString::from("--stdin-filepath"),
        filename,
        OsString::from("-"),
    ]
}
