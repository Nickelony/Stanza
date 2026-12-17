//! Runs every fixture under `tests/fixtures/<rule>/`: the text before, the text after, and a snapshot of the findings.
//!
//! A fixture is a text file with a `=== before ===` section and, when the rule fires, an `=== after ===` section.
//! A fixture with no `after` section is a case where the rule must not fire. The directory `all` enables every rule.
//! A fixture may open with a `=== receiver-roots ===` line and a line of comma-separated names, which the run selects,
//! then with a `=== receiver-comparison ===` line and the word of that key,
//! then with `=== region-padding ===` and `=== return-gaps ===`, each followed by the word of that key.

use std::fmt::Write as _;
use std::fs;
use std::path::Path;

use stanza_rust::{
    ALL_RULES, MAX_PASSES, Options, ReceiverComparison, ReceiverRoots, RegionPadding, ReturnGaps,
    Rule, check_text_with, fix_text_with,
};

struct Fixture {
    options: Options,
    before: String,
    after: String,
}

fn read_fixture(path: &Path) -> Fixture {
    // A checkout with CRLF line endings must not change what a fixture says.
    let text = fs::read_to_string(path)
        .expect("a fixture can be read")
        .replace("\r\n", "\n");

    let (options, text) = match text.strip_prefix("=== receiver-roots ===\n") {
        Some(rest) => {
            let (line, rest) = rest.split_once('\n').expect("the names take one line");
            let names = line
                .split(',')
                .map(|name| name.trim().to_string())
                .collect();
            let options = Options {
                receiver_roots: ReceiverRoots::Names(names),
                ..Options::default()
            };

            (options, rest.to_string())
        }
        None => (Options::default(), text),
    };

    let (options, text) = match text.strip_prefix("=== receiver-comparison ===\n") {
        Some(rest) => {
            let (word, rest) = rest.split_once('\n').expect("the word takes one line");
            let options = Options {
                receiver_comparison: ReceiverComparison::parse(word).expect("a known word"),
                ..options
            };

            (options, rest.to_string())
        }
        None => (options, text),
    };

    let (options, text) = match text.strip_prefix("=== region-padding ===\n") {
        Some(rest) => {
            let (word, rest) = rest.split_once('\n').expect("the word takes one line");
            let options = Options {
                region_padding: RegionPadding::parse(word).expect("a known word"),
                ..options
            };

            (options, rest.to_string())
        }
        None => (options, text),
    };

    let (options, text) = match text.strip_prefix("=== return-gaps ===\n") {
        Some(rest) => {
            let (word, rest) = rest.split_once('\n').expect("the word takes one line");
            let options = Options {
                return_gaps: ReturnGaps::parse(word).expect("a known word"),
                ..options
            };

            (options, rest.to_string())
        }
        None => (options, text),
    };

    let body = text
        .strip_prefix("=== before ===\n")
        .expect("a fixture opens with the before marker");

    match body.split_once("=== after ===\n") {
        Some((before, after)) => Fixture {
            options,
            before: before.to_string(),
            after: after.to_string(),
        },
        None => Fixture {
            options,
            before: body.to_string(),
            after: body.to_string(),
        },
    }
}

fn rules_for(directory: &str) -> Vec<Rule> {
    if directory == "all" {
        return ALL_RULES.to_vec();
    }

    let rule = ALL_RULES.iter().find(|rule| rule.name == directory);

    vec![*rule.expect("a fixture directory is named for a rule")]
}

fn describe(findings: &[stanza_rust::Finding]) -> String {
    let mut report = String::new();

    for finding in findings {
        writeln!(
            report,
            "line {}: {} ({:?})",
            finding.line + 1,
            finding.rule,
            finding.edit
        )
        .expect("a String takes writes");
    }

    if report.is_empty() {
        report.push_str("no findings\n");
    }

    report
}

#[test]
fn every_fixture_fixes_to_its_after_text_in_one_pass() {
    let root = Path::new(env!("CARGO_MANIFEST_DIR")).join("tests/fixtures");
    let mut count = 0;

    for directory in fs::read_dir(&root).expect("the fixtures directory exists") {
        let directory = directory.expect("an entry can be read").path();

        let name = directory
            .file_name()
            .and_then(|name| name.to_str())
            .expect("a directory has a name")
            .to_string();

        let rules = rules_for(&name);

        for file in fs::read_dir(&directory).expect("a fixture directory can be read") {
            let path = file.expect("an entry can be read").path();

            let case = path
                .file_stem()
                .and_then(|stem| stem.to_str())
                .expect("a file has a name")
                .to_string();

            let fixture = read_fixture(&path);

            let fixed = fix_text_with(&fixture.before, &rules, &fixture.options, MAX_PASSES)
                .expect("a fixture parses");

            assert_eq!(
                fixed.text, fixture.after,
                "{name}/{case}: the fix differs from the after text"
            );

            assert!(fixed.settled, "{name}/{case}: the fix did not settle");

            assert_eq!(
                fixed.passes,
                usize::from(fixture.before != fixture.after),
                "{name}/{case}: passes"
            );

            let again = fix_text_with(&fixture.after, &rules, &fixture.options, MAX_PASSES)
                .expect("an after text parses");

            assert_eq!(
                again.passes, 0,
                "{name}/{case}: the after text is not clean"
            );

            let findings = check_text_with(&fixture.before, &rules, &fixture.options)
                .expect("a fixture parses");
            insta::assert_snapshot!(format!("{name}__{case}"), describe(&findings));

            count += 1;
        }
    }

    assert!(count > 0, "no fixture was found");
}
