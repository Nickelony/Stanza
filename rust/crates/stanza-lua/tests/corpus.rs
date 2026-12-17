//! Parses and prints every Lua file of a corpus, with no rule on, and requires the text back byte for byte.
//! A file the parser refuses, or that is no UTF-8, is counted and left out, as the command reports it and goes on,
//! so a corpus with broken samples can pass if at least one file parses. The fixture texts must all parse.
//!
//! The crate's own fixtures always run. Set `STANZA_LUA_CORPUS` to a directory to run a larger corpus too.
//! A `.d.lua` file is left out: it is a Luau definitions file full of `declare` statements, which no parser reads as source.

use std::panic::AssertUnwindSafe;
use std::path::{Path, PathBuf};

use full_moon::LuaVersion;
use stanza_lua::files::collect_lua_files;
use stanza_lua::{round_trip, round_trip_as};

fn corpus_files(root: &Path) -> Vec<PathBuf> {
    assert!(root.is_dir(), "STANZA_LUA_CORPUS must name a directory");
    let mut files = collect_lua_files(&[PathBuf::from(root)]).expect("the corpus can be listed");

    files.retain(|file| !file.to_string_lossy().ends_with(".d.lua"));
    files
}

// The number of files read, the files the parser refuses, and the files that parse but do not round trip.
fn failures(root: &Path) -> (usize, Vec<String>, Vec<String>) {
    let files = corpus_files(root);
    let (mut refused, mut failed) = (Vec::new(), Vec::new());

    for file in &files {
        let Ok(text) = std::fs::read_to_string(file) else {
            refused.push(format!("{} (no UTF-8)", file.display()));
            continue;
        };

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

    (files.len(), refused, failed)
}

#[test]
fn the_fixture_texts_round_trip() {
    let root = Path::new(env!("CARGO_MANIFEST_DIR")).join("tests/fixtures");
    let mut count = 0;

    for directory in std::fs::read_dir(root).expect("the fixtures exist") {
        for file in std::fs::read_dir(directory.expect("an entry").path()).expect("a directory") {
            let path = file.expect("an entry").path();

            // The options header above the before marker is no Lua.
            let text = std::fs::read_to_string(&path)
                .expect("a fixture is UTF-8")
                .replace("\r\n", "\n");
            let text = text
                .split_once("=== before ===\n")
                .expect("a fixture has a before marker")
                .1;

            for section in text.split("=== after ===\n") {
                let result = round_trip(section);

                assert!(result.identical, "{} does not round trip", path.display());
                assert_eq!(result.syntax_errors, 0, "{} does not parse", path.display());
            }

            count += 1;
        }
    }

    assert!(count > 0, "no fixture was found");
}

#[test]
fn the_corpus_round_trips() {
    let Some(root) = std::env::var_os("STANZA_LUA_CORPUS") else {
        eprintln!("STANZA_LUA_CORPUS is not set, so only the fixture texts were read");
        return;
    };

    let (count, refused, failed) = failures(Path::new(&root));

    let accepted = count - refused.len();
    eprintln!(
        "{count} corpus files read, {accepted} accepted, {} refused, {} do not round trip",
        refused.len(),
        failed.len()
    );

    for file in &refused {
        eprintln!("  refused: {file}");
    }

    assert!(accepted > 0, "no Lua corpus file parsed");
    assert!(
        failed.is_empty(),
        "these files parse but do not round trip: {failed:#?}"
    );
}

// Prints how many files of the corpus each dialect fails to parse, with the failing files. Run it with `--nocapture`.
// A file the parser panics on counts as refused for that dialect, as does a file that is no UTF-8.
#[test]
fn the_corpus_parses_by_dialect() {
    let Some(root) = std::env::var_os("STANZA_LUA_CORPUS") else {
        return;
    };

    let files = corpus_files(Path::new(&root));

    let dialects = [
        ("lua51", LuaVersion::lua51()),
        ("lua54", LuaVersion::lua54()),
        ("luajit", LuaVersion::luajit()),
        ("luau", LuaVersion::luau()),
        ("all", LuaVersion::new()),
    ];

    for (name, version) in dialects {
        let mut failed = Vec::new();

        for file in &files {
            let Ok(text) = std::fs::read_to_string(file) else {
                failed.push(format!("{} (no UTF-8)", file.display()));
                continue;
            };

            match std::panic::catch_unwind(AssertUnwindSafe(|| round_trip_as(&text, version))) {
                Ok(result) if result.syntax_errors == 0 => {}
                Ok(_) => failed.push(file.display().to_string()),
                Err(_) => failed.push(format!("{} (the parser panics)", file.display())),
            }
        }

        eprintln!("{name}: {} of {} files fail", failed.len(), files.len());

        if name == "all" {
            assert!(failed.len() < files.len(), "no Lua corpus file parsed");
        }

        for file in failed {
            eprintln!("  {file}");
        }
    }
}

#[test]
fn a_file_with_a_syntax_error_is_counted() {
    let result = round_trip("local = \n");

    assert!(result.syntax_errors > 0);
}
