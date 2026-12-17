//! A file that opens with a UTF-8 byte order mark is no syntax error, and the fix keeps the mark.

use stanza_lua::{ALL_RULES, MAX_PASSES, check_text, fix_text};

const BOM: &str = "\u{feff}";

#[test]
fn a_byte_order_mark_is_no_syntax_error() {
    let findings = check_text(&format!("{BOM}print(1)\n"), &ALL_RULES);

    assert_eq!(findings, Ok(Vec::new()));
}

#[test]
fn the_fix_keeps_the_byte_order_mark() {
    let text = format!("{BOM}function run()\n\n  work()\n\nend\n");

    let fixed = fix_text(&text, &ALL_RULES, MAX_PASSES).expect("the file parses");

    assert_eq!(fixed.text, format!("{BOM}function run()\n  work()\nend\n"));
}
