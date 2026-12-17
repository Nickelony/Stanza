//! Parses and prints every Rust file of a corpus, with no rule on, and requires the text back byte for byte
//! and no syntax error. The tree is lossless even for broken code, so the error count is what can fail.
//!
//! The crate's own files always run. Set `STANZA_RUST_CORPUS` to a directory to run a larger corpus too.

use std::path::{Path, PathBuf};

use stanza_rust::files::collect_rust_files;
use stanza_rust::round_trip;

fn assert_round_trip(root: &Path) {
    let files = collect_rust_files(&[PathBuf::from(root)]).expect("the corpus can be listed");
    let (mut refused, mut failed) = (Vec::new(), Vec::new());

    for file in &files {
        let text = std::fs::read_to_string(file).expect("a corpus file is UTF-8");
        let result = round_trip(&text);

        if result.syntax_errors > 0 {
            refused.push(format!(
                "{} ({} syntax errors)",
                file.display(),
                result.syntax_errors
            ));
        } else if !result.identical {
            failed.push(file.display().to_string());
        }
    }

    let accepted = files.len() - refused.len();
    eprintln!(
        "{} corpus files read, {accepted} accepted, {} refused, {} do not round trip",
        files.len(),
        refused.len(),
        failed.len()
    );

    assert!(refused.is_empty(), "these files do not parse: {refused:#?}");
    assert!(accepted > 0, "no Rust corpus file parsed");
    assert!(
        failed.is_empty(),
        "these files do not round trip: {failed:#?}"
    );
}

#[test]
fn the_crates_own_files_round_trip() {
    assert_round_trip(Path::new(env!("CARGO_MANIFEST_DIR")));
}

#[test]
fn the_corpus_round_trips() {
    let Some(root) = std::env::var_os("STANZA_RUST_CORPUS") else {
        eprintln!("STANZA_RUST_CORPUS is not set, so only the crate's own files were read");
        return;
    };

    let root = Path::new(&root);
    assert!(root.is_dir(), "STANZA_RUST_CORPUS must name a directory");
    assert_round_trip(root);
}

#[test]
fn a_file_with_a_syntax_error_is_counted() {
    let result = round_trip(
        "fn (
",
    );

    assert!(result.identical);
    assert!(result.syntax_errors > 0);
}
