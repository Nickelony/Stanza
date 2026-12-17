//! A file that opens with a UTF-8 byte order mark is no syntax error, and the fix keeps the mark.

use stanza_rust::{ALL_RULES, MAX_PASSES, check_text, fix_text};

const BOM: &str = "\u{feff}";

#[test]
fn a_byte_order_mark_is_no_syntax_error() {
    let findings = check_text(&format!("{BOM}fn main() {{}}\n"), &ALL_RULES);

    assert_eq!(findings, Ok(Vec::new()));
}

#[test]
fn the_fix_keeps_the_byte_order_mark() {
    let text = format!("{BOM}fn main() {{\n\n    work();\n\n}}\n");

    let fixed = fix_text(&text, &ALL_RULES, MAX_PASSES).expect("the file parses");

    assert_eq!(fixed.text, format!("{BOM}fn main() {{\n    work();\n}}\n"));
}

#[test]
fn removing_an_empty_region_on_the_first_line_keeps_the_byte_order_mark() {
    let text = format!("{BOM}// #region A\n// #endregion\nfn f() {{}}\n");

    let fixed = fix_text(&text, &ALL_RULES, MAX_PASSES).expect("the file parses");

    assert_eq!(fixed.text, format!("{BOM}fn f() {{}}\n"));
}
