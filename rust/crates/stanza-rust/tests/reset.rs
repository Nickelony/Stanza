//! `stanza-rs format --reset` removes every blank line outside a string and a comment before the rules run,
//! but one beside a comment line, between two `use` or `extern crate` items of one body or between two `mod` declarations,
//! and leaves macro bodies and what `rustfmt` skips.

mod common;

use common::{Scratch, run_in};
use stanza_core::Level;
use stanza_rust::{ALL_RULES, MAX_PASSES, Rule, fix_text, reset_text};

fn reset(text: &str) -> String {
    reset_text(text).expect("the text parses")
}

#[test]
fn every_blank_line_between_items_and_statements_goes() {
    let text = "fn f() {\n\n    let a = [\n        1,\n\n        2,\n    ];\n\n    work(a);\n\n}\n\n\nstruct S;\n";

    assert_eq!(
        reset(text),
        "fn f() {\n    let a = [\n        1,\n        2,\n    ];\n    work(a);\n}\nstruct S;\n"
    );
}

#[test]
fn a_blank_line_inside_a_string_stays() {
    let text = "fn f() {\n\n    let a = \"one\n\ntwo\";\n\n    let b = r#\"one\n\n\"two\"\"#;\n\n    let c = b\"one\n\ntwo\";\n\n    let d = br##\"one\n\ntwo\"##;\n\n    let e = c\"one\n\ntwo\";\n}\n";

    assert_eq!(
        reset(text),
        "fn f() {\n    let a = \"one\n\ntwo\";\n    let b = r#\"one\n\n\"two\"\"#;\n    let c = b\"one\n\ntwo\";\n    let d = br##\"one\n\ntwo\"##;\n    let e = c\"one\n\ntwo\";\n}\n"
    );
}

#[test]
fn a_blank_line_inside_a_block_comment_stays_nested_ones_included() {
    let text = "fn f() {}\n\n/* one\n\n/* two\n\n*/ still one\n\n*/\n\nfn g() {}\n";

    assert_eq!(reset(text), text);
}

#[test]
fn one_blank_line_stays_beside_a_doc_comment() {
    let text = "//! The crate.\n\n\nuse std::fmt;\nfn a() {}\n\n\n/// Documents b.\nfn b() {}\n\n/** Documents c. */\n\nfn c() {}\n";

    assert_eq!(
        reset(text),
        "//! The crate.\n\nuse std::fmt;\nfn a() {}\n\n/// Documents b.\nfn b() {}\n\n/** Documents c. */\n\nfn c() {}\n"
    );
}

#[test]
fn a_comment_after_code_does_not_count() {
    let text =
        "fn f() {\n    a(); // one\n\n    b(); /* starts\n    after code */\n\n    c();\n}\n";

    assert_eq!(
        reset(text),
        "fn f() {\n    a(); // one\n    b(); /* starts\n    after code */\n    c();\n}\n"
    );
}

#[test]
fn one_blank_line_stays_between_two_use_items_of_one_body() {
    let text = "use std::fmt;\n\n\nuse serde::Serialize;\nuse crate::a;\n\n#[cfg(test)]\nuse crate::b;\n\nextern crate alloc;\n\nfn f() {\n    use x::y;\n\n    use z::w;\n\n    work();\n}\n";

    assert_eq!(
        reset(text),
        "use std::fmt;\n\nuse serde::Serialize;\nuse crate::a;\n\n#[cfg(test)]\nuse crate::b;\n\nextern crate alloc;\nfn f() {\n    use x::y;\n\n    use z::w;\n    work();\n}\n"
    );
}

#[test]
fn an_item_rustfmt_skips_keeps_its_blank_lines_and_the_gap_above_it_goes() {
    let text = "fn a() {}\n\n#[rustfmt::skip]\nfn b() {\n\n    work();\n\n}\n\nfn c() {\n    #[rustfmt::skip]\n    let x = [\n\n        1,\n    ];\n\n    work(x);\n}\n";

    assert_eq!(
        reset(text),
        "fn a() {}\n#[rustfmt::skip]\nfn b() {\n\n    work();\n\n}\nfn c() {\n    #[rustfmt::skip]\n    let x = [\n\n        1,\n    ];\n    work(x);\n}\n"
    );
}

#[test]
fn a_file_rustfmt_skips_stays_as_written() {
    for first in [
        "foo!();",
        "macro_rules! foo { () => {} }",
        "fn a() {}",
        "use std::fmt;",
    ] {
        for gap in ["\n", "\n\n\n"] {
            let text = format!("\n#![rustfmt::skip]{gap}{first}\n\nfn b() {{}}\n\n");

            assert_eq!(reset(&text), text);
            assert_eq!(fix_text(&text, &ALL_RULES, MAX_PASSES).unwrap().text, text);
        }
    }
}

#[test]
fn a_blank_line_in_a_macro_body_stays_and_the_gap_above_the_macro_goes() {
    let text = "fn a() {}\n\nmacro_rules! m {\n    () => {};\n\n    ($x:expr) => {};\n}\n\nm! {\n    #[cfg(a)]\n    pub use a::b;\n\n    pub use c::d;\n}\n\nfn f() {\n    let v = vec![\n        1,\n\n        2,\n    ];\n\n    work(v);\n}\n";

    assert_eq!(
        reset(text),
        "fn a() {}\nmacro_rules! m {\n    () => {};\n\n    ($x:expr) => {};\n}\nm! {\n    #[cfg(a)]\n    pub use a::b;\n\n    pub use c::d;\n}\nfn f() {\n    let v = vec![\n        1,\n\n        2,\n    ];\n    work(v);\n}\n"
    );
}

#[test]
fn one_blank_line_stays_between_two_mod_declarations_without_a_body() {
    let text = "pub mod zeta;\n\n\nmod alpha;\n\nuse std::fmt;\n\nfn f() {}\n\nmod inline {\n    mod a;\n\n    mod b;\n}\n\nmod c;\n";

    assert_eq!(
        reset(text),
        "pub mod zeta;\n\nmod alpha;\nuse std::fmt;\nfn f() {}\nmod inline {\n    mod a;\n\n    mod b;\n}\nmod c;\n"
    );
}

#[test]
fn two_comments_alone_on_a_line_make_a_comment_line() {
    let text = "fn a() {}\n\n/* one */ /* two */\n\nfn b() {}\n";

    assert_eq!(reset(text), text);
}

#[test]
fn a_blank_line_below_a_shebang_goes() {
    assert_eq!(
        reset("#!/usr/bin/env run-cargo-script\n\nfn main() {}\n"),
        "#!/usr/bin/env run-cargo-script\nfn main() {}\n"
    );
}

#[test]
fn blank_lines_at_the_start_and_the_end_go() {
    assert_eq!(
        reset("\n\n// Head.\nfn f() {}\n// Foot.\n\n\n"),
        "// Head.\nfn f() {}\n// Foot.\n"
    );
}

#[test]
fn crlf_a_byte_order_mark_and_a_line_separator_in_a_string_stay() {
    let text = "\u{feff}\r\nfn f() {\r\n\r\n    let s = \"a\u{2028}\r\n\r\nb\";\r\n\r\n    // Note.\r\n\r\n\r\n    work(s);\r\n}\r\n";

    assert_eq!(
        reset(text),
        "\u{feff}fn f() {\r\n    let s = \"a\u{2028}\r\n\r\nb\";\r\n\r\n    // Note.\r\n\r\n    work(s);\r\n}\r\n"
    );
}

#[test]
fn a_reset_changes_no_other_line_and_a_second_reset_changes_nothing() {
    let text = "use a::b;\n\n\nuse c::d;\n\nfn f() {\n\n    let s = r\"x\n\ny\";\n\n\n    // Note.\n\n    work(s);\n\n}\n";
    let once = reset(text);
    let kept: Vec<&str> = text.lines().filter(|line| !line.is_empty()).collect();

    assert_eq!(
        once.lines()
            .filter(|line| !line.is_empty())
            .collect::<Vec<_>>(),
        kept
    );
    assert_eq!(reset(&once), once);
}

#[test]
fn a_file_that_does_not_parse_is_an_error() {
    assert!(reset_text("fn f( {\n").is_err());
}

#[test]
fn a_reset_is_refused_with_a_check() {
    let scratch = Scratch::new("reset-check");
    let text = "fn f() {}\n\nfn g() {}\n";

    scratch.file("a.rs", text);

    let ran = run_in(
        scratch.path(),
        &[
            "format",
            "--reset",
            "--check",
            "--formatter",
            "none",
            "a.rs",
        ],
    );

    assert_eq!(ran.code, 2);
    assert!(
        ran.stderr.contains(
            "stanza-rs: error: --reset cannot be combined with --check, as a check would have to reset a copy of each file."
        ),
        "{}",
        ran.stderr
    );
    assert_eq!(scratch.read("a.rs"), text);
}

#[test]
fn only_format_takes_a_reset() {
    let scratch = Scratch::new("reset-fix");

    scratch.file("a.rs", "fn f() {}\n");

    let ran = run_in(scratch.path(), &["fix", "--reset", "a.rs"]);

    assert_eq!(ran.code, 2);
    assert!(
        ran.stderr.contains("unknown option --reset"),
        "{}",
        ran.stderr
    );
}

#[test]
fn a_reset_formats_the_files_a_write_run_selects_and_a_second_run_writes_nothing() {
    let scratch = Scratch::new("reset-write");
    let text = "use std::fmt;\n\n\nuse serde::Serialize;\n\nfn f() {\n\n    let a = 1;\n\n    // Below.\n\n\n    work(a);\n}\n";

    scratch.file("src/named.rs", text);
    scratch.file("src/excluded.rs", text);
    scratch.file("other.rs", text);

    let arguments = [
        "format",
        "--reset",
        "--formatter",
        "none",
        "--exclude",
        "excluded.rs",
        "src",
    ];

    let ran = run_in(scratch.path(), &arguments);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(
        scratch.read("src/named.rs"),
        "use std::fmt;\n\nuse serde::Serialize;\nfn f() {\n    let a = 1;\n\n    // Below.\n\n    work(a);\n}\n"
    );
    assert_eq!(scratch.read("src/excluded.rs"), text);
    assert_eq!(scratch.read("other.rs"), text);

    let again = run_in(scratch.path(), &arguments);

    assert_eq!(again.code, 0, "{}", again.stderr);
    assert!(!again.stdout.contains("formatted"), "{}", again.stdout);
}

#[test]
fn a_reset_leaves_a_file_that_a_skipped_mod_names() {
    let scratch = Scratch::new("reset-mod-skip");
    let padded = "fn f() {\n\n    work();\n\n}\n";

    scratch.file("src/lib.rs", "#[rustfmt::skip]\nmod generated;\n");
    scratch.file("src/generated.rs", padded);

    let ran = run_in(
        scratch.path(),
        &["format", "--reset", "--formatter", "none", "src"],
    );

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("src/generated.rs"), padded);
}

#[test]
fn no_rule_writes_back_the_blank_line_below_a_shebang() {
    let scratch = Scratch::new("reset-shebang");

    scratch.file("a.rs", "#!/usr/bin/env run-cargo-script\n\nfn main() {}\n");

    let ran = run_in(
        scratch.path(),
        &[
            "format",
            "--reset",
            "--formatter",
            "none",
            "--level",
            "stanza",
            "a.rs",
        ],
    );

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(
        scratch.read("a.rs"),
        "#!/usr/bin/env run-cargo-script\nfn main() {}\n"
    );
}

#[test]
fn a_blank_line_inside_an_attribute_goes_whatever_the_attribute() {
    let text = "#[derive(\n    Debug,\n\n    Clone,\n)]\n#[cfg(any(\n    unix,\n\n    windows,\n))]\nstruct S;\n";

    assert_eq!(
        reset(text),
        "#[derive(\n    Debug,\n    Clone,\n)]\n#[cfg(any(\n    unix,\n    windows,\n))]\nstruct S;\n"
    );
}

const REGIONS: &str = "fn f() {\n    let a = 1;\n\n    /* keep me */ // #region setup\n    let b = 2;\n    /* keep me too */ // #endregion other\n\n    /* x */ // #region empty\n    /* y */ // #endregion empty\n\n    call(a);\n}\n";

#[test]
fn a_fix_and_a_reset_keep_every_comment_beside_a_region_marker() {
    for level in [Level::Recommended, Level::Stanza] {
        let rules: Vec<Rule> = ALL_RULES
            .iter()
            .filter(|rule| level.enables(rule.level))
            .copied()
            .collect();

        let fixed = fix_text(REGIONS, &rules, MAX_PASSES).expect("the text is fixed");
        let reset = fix_text(&reset(REGIONS), &rules, MAX_PASSES).expect("the text is fixed");

        for text in [&fixed.text, &reset.text] {
            for comment in ["/* keep me */", "/* keep me too */", "/* x */", "/* y */"] {
                assert!(text.contains(comment), "{level:?} lost {comment}:\n{text}");
            }
        }
    }
}
