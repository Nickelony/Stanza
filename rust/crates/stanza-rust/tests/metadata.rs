//! `metadata.json` holds what the configurator site reads, and a test holds it equal to what the tool reports.
//!
//! After a change to a rule, a level, a key or a default, run
//! `STANZA_WRITE_METADATA=1 cargo test -p stanza-rust --test metadata` to store the new file.

mod common;

use std::fs;
use std::path::PathBuf;

use common::{Scratch, run_in};
use stanza_core::metadata::render;
use stanza_rust::{ALL_RULES, TOOL};

fn stored_path() -> PathBuf {
    PathBuf::from(env!("CARGO_MANIFEST_DIR")).join("metadata.json")
}

#[test]
fn the_stored_file_equals_what_the_tool_reports() {
    let reported = render(&TOOL);

    if std::env::var_os("STANZA_WRITE_METADATA").is_some() {
        fs::write(stored_path(), &reported).expect("the file can be written");
        return;
    }

    let stored = fs::read_to_string(stored_path())
        .expect("metadata.json exists")
        .replace("\r\n", "\n");

    assert_eq!(
        stored, reported,
        "metadata.json is out of date: run STANZA_WRITE_METADATA=1 cargo test -p stanza-rust --test metadata"
    );
}

#[test]
fn the_report_lists_the_keys_the_levels_the_formatter_and_every_rule() {
    let reported = render(&TOOL);

    for expected in [
        "\"format\": 1",
        "\"tool\": \"stanza-rs\"",
        "\"table\": \"rust\"",
        "\"keys\": [\n    \"disable\",\n    \"enable\",\n    \"exclude\",\n    \"formatter\",\n    \"level\",\n    \"receiver-comparison\",\n    \"receiver-roots\",\n    \"region-padding\",\n    \"return-gaps\"\n  ]",
        "\"receiver-roots\": {\n      \"default\": [],\n      \"kind\": \"list\"\n    }",
        "\"receiver-comparison\": {\n      \"choices\": [\n        \"root\",\n        \"path\"\n      ],\n      \"default\": \"root\",\n      \"kind\": \"word\"\n    }",
        "\"region-padding\": {\n      \"choices\": [\n        \"padded\",\n        \"tight\"\n      ],\n      \"default\": \"padded\",\n      \"kind\": \"word\"\n    }",
        "\"default-level\": \"recommended\"",
        "\"choices\": [\n        \"auto\",\n        \"rustfmt\",\n        \"none\"\n      ]",
    ] {
        assert!(reported.contains(expected), "{expected}\n{reported}");
    }

    for rule in ALL_RULES {
        assert!(
            reported.contains(&format!("\"name\": \"{}\"", rule.name)),
            "{}",
            rule.name
        );

        assert!(
            reported.contains(&format!("\"level\": \"{}\"", rule.level.name())),
            "{}",
            rule.name
        );
    }

    assert!(reported.ends_with("}\n"));
}

#[test]
fn the_command_prints_the_report_and_writes_it_to_a_file() {
    let scratch = Scratch::new("metadata");

    let printed = run_in(scratch.path(), &["metadata"]);

    assert_eq!(printed.code, 0);
    assert_eq!(printed.stdout, render(&TOOL));

    let written = run_in(scratch.path(), &["metadata", "--write", "out.json"]);

    assert_eq!(written.code, 0);
    assert_eq!(scratch.read("out.json"), render(&TOOL));
}
