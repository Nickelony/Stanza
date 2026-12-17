//! A file with CRLF line endings parses, keeps its endings and takes new lines in the same style.

use stanza_rust::{ALL_RULES, MAX_PASSES, fix_text};

#[test]
fn a_string_continuation_before_a_crlf_is_no_syntax_error() {
    let text = "fn main() {\r\n    let a = \"one \\\r\n        two\";\r\n    let b = 1;\r\n    done(a, b);\r\n}\r\n";

    let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).expect("the file parses");

    assert_eq!(
        fixed.text,
        "fn main() {\r\n    let a = \"one \\\r\n        two\";\r\n\r\n    let b = 1;\r\n    done(a, b);\r\n}\r\n"
    );
}

#[test]
fn removed_padding_leaves_the_other_endings_alone() {
    let text = "fn main() {\r\n\r\n    work();\r\n\r\n}\r\n";

    let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).expect("the file parses");

    assert_eq!(fixed.text, "fn main() {\r\n    work();\r\n}\r\n");
}

#[test]
fn a_renamed_closing_marker_keeps_its_crlf_ending() {
    let text =
        "fn main() {\r\n    // #region Work\r\n\r\n    work();\r\n\r\n    // #endregion\r\n}\r\n";

    let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).expect("the file parses");

    assert_eq!(
        fixed.text,
        "fn main() {\r\n    // #region Work\r\n\r\n    work();\r\n\r\n    // #endregion Work\r\n}\r\n"
    );
}

#[test]
fn nested_empty_regions_go_with_a_byte_order_mark_and_crlf_endings() {
    for (text, settled) in [
        (
            "\u{feff}fn f() {\r\n    a();\r\n    // #region A\r\n    // #region B\r\n    // #endregion\r\n    // #endregion\r\n    b();\r\n}\r\n",
            "\u{feff}fn f() {\r\n    a();\r\n    b();\r\n}\r\n",
        ),
        (
            "\u{feff}fn f() {\r\n    a();\r\n    a();\r\n\r\n    // #region A\r\n    // #region B\r\n    // #endregion\r\n    // #endregion\r\n\r\n    b();\r\n}\r\n",
            "\u{feff}fn f() {\r\n    a();\r\n    a();\r\n\r\n    b();\r\n}\r\n",
        ),
        (
            "\u{feff}// #region A\r\n// #region B\r\n// #endregion\r\n// #endregion\r\n\r\nfn f() {}\r\n",
            "\u{feff}fn f() {}\r\n",
        ),
    ] {
        let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).expect("the file parses");

        assert_eq!(fixed.text, settled);
        assert_eq!(fixed.passes, 1);
    }
}

#[test]
fn the_file_header_ends_after_the_whole_comment() {
    for (header, item) in [
        ("/*! Doc */ /* a\nb */", "fn f() {}"),
        ("/*! Doc */ /* a\nb */", "noop!();"),
        ("/* a */ /* b\n/// text\nc */", "use std::fmt;"),
    ] {
        for ending in ["\n", "\r\n"] {
            let header = header.replace('\n', ending);
            let text = format!("{header}{ending}{item}{ending}");
            let fixed = fix_text(&text, &ALL_RULES, MAX_PASSES).unwrap();

            assert_eq!(
                fixed.text,
                format!("{header}{ending}{ending}{item}{ending}")
            );
            assert_eq!(fixed.passes, 1);
            assert!(fixed.settled);
        }
    }
}

#[test]
fn only_a_doc_comment_token_documents_the_next_sibling() {
    let documented = "separate-documented-siblings";
    let plain = "separate-commented-siblings";

    for (comment, owner) in [
        ("/* a */ /** b */", documented),
        ("/* a */ /// b", documented),
        ("/* a\n*/ /// b", documented),
        ("/* a */ /* b\n/// text\nc */", plain),
    ] {
        let text = format!("fn a() {{}}\n{comment}\nfn b() {{}}\n").replace('\n', "\r\n");

        for name in [documented, plain] {
            let rule = ALL_RULES.iter().find(|rule| rule.name == name).unwrap();
            let fixed = fix_text(&text, &[*rule], MAX_PASSES).unwrap();

            assert_eq!(
                fixed.passes,
                usize::from(name == owner),
                "{name} on {comment}"
            );
            assert!(fixed.settled);
        }
    }
}
