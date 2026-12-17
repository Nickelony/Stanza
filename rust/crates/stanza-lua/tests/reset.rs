//! `stanza-lua format --reset` removes every blank line outside a string and a comment before the rules run,
//! but one beside a comment line or between two imports, and leaves what StyLua ignores.

mod common;

use common::{Scratch, run_in};
use stanza_core::Level;
use stanza_lua::{ALL_RULES, MAX_PASSES, Rule, fix_text, reset_text};

fn reset(text: &str) -> String {
    reset_text(text).expect("the text parses")
}

#[test]
fn every_blank_line_between_statements_goes() {
    let text =
        "local a = 1\n\n\nlocal t = {\n  1,\n\n  2,\n}\n\nfunction f()\n\n  work(a, t)\n\nend\n";

    assert_eq!(
        reset(text),
        "local a = 1\nlocal t = {\n  1,\n  2,\n}\nfunction f()\n  work(a, t)\nend\n"
    );
}

#[test]
fn a_blank_line_inside_a_long_string_stays() {
    let text = "local a = [[one\n\ntwo]]\n\nlocal b = [==[one\n\n]]\n\ntwo]==]\n\nlocal c = 3\n";

    assert_eq!(
        reset(text),
        "local a = [[one\n\ntwo]]\nlocal b = [==[one\n\n]]\n\ntwo]==]\nlocal c = 3\n"
    );
}

#[test]
fn a_blank_line_inside_a_long_comment_stays_and_the_comment_counts() {
    let text = "local a = 1\n\n--[[ one\n\ntwo ]]\n\n--[==[\n\n]==]\nlocal b = 2\n";

    assert_eq!(reset(text), text);
}

#[test]
fn two_long_comments_alone_on_a_line_make_a_comment_line() {
    let text = "local a = 1\n\n--[[ one ]] --[[ two ]]\n\nlocal b = 2\n";

    assert_eq!(reset(text), text);
}

#[test]
fn one_blank_line_stays_beside_an_annotation_block() {
    let text = "local a = 1\n\n\n---@class Point\n---@field x number\n\n\nlocal Point = {}\n";

    assert_eq!(
        reset(text),
        "local a = 1\n\n---@class Point\n---@field x number\n\nlocal Point = {}\n"
    );
}

#[test]
fn a_comment_after_code_does_not_count() {
    let text = "local a = 1 -- one\n\nlocal b = 2 --[[ starts\nafter code ]]\n\nlocal c = 3\n";

    assert_eq!(
        reset(text),
        "local a = 1 -- one\nlocal b = 2 --[[ starts\nafter code ]]\nlocal c = 3\n"
    );
}

#[test]
fn one_blank_line_stays_between_two_imports() {
    let text = "local a = require(\"a\")\n\n\nlocal b = require(\"b\").field\nrequire(\"c\")\n\nlocal M = {}\n\nlocal d = 1\n";

    assert_eq!(
        reset(text),
        "local a = require(\"a\")\n\nlocal b = require(\"b\").field\nrequire(\"c\")\nlocal M = {}\nlocal d = 1\n"
    );
}

#[test]
fn a_statement_stylua_ignores_keeps_its_blank_lines() {
    let text =
        "local a = 1\n\n-- stylua: ignore\nlocal t = {\n\n  1,\n}\nlocal b = 2\n\nlocal c = 3\n";

    assert_eq!(
        reset(text),
        "local a = 1\n\n-- stylua: ignore\nlocal t = {\n\n  1,\n}\nlocal b = 2\nlocal c = 3\n"
    );
}

#[test]
fn a_region_stylua_ignores_keeps_the_blank_lines_between_its_statements() {
    let text = "local a = 1\n-- stylua: ignore start\nlocal b = 2\n\n\nlocal c = {\n\n}\n-- stylua: ignore end\nlocal d = 4\n\nlocal e = 5\n";

    assert_eq!(
        reset(text),
        "local a = 1\n-- stylua: ignore start\nlocal b = 2\n\n\nlocal c = {\n\n}\n-- stylua: ignore end\nlocal d = 4\nlocal e = 5\n"
    );
}

#[test]
fn a_blank_line_below_a_shebang_goes() {
    assert_eq!(
        reset("#!/usr/bin/env lua\n\nlocal a = 1\n"),
        "#!/usr/bin/env lua\nlocal a = 1\n"
    );
}

#[test]
fn blank_lines_at_the_start_and_the_end_go() {
    assert_eq!(
        reset("\n\n-- Head.\nlocal a = 1\n-- Foot.\n\n\n"),
        "-- Head.\nlocal a = 1\n-- Foot.\n"
    );
}

#[test]
fn crlf_a_byte_order_mark_and_a_line_separator_in_a_string_stay() {
    let text =
        "\u{feff}\r\nlocal s = [[a\u{2028}\r\n\r\nb]]\r\n\r\n-- Note.\r\n\r\n\r\nprint(s)\r\n";

    assert_eq!(
        reset(text),
        "\u{feff}local s = [[a\u{2028}\r\n\r\nb]]\r\n\r\n-- Note.\r\n\r\nprint(s)\r\n"
    );
}

#[test]
fn a_reset_changes_no_other_line_and_a_second_reset_changes_nothing() {
    let text = "local a = require(\"a\")\n\n\nlocal b = require(\"b\")\n\nlocal function f()\n\n  local s = [[x\n\ny]]\n\n\n  -- Note.\n\n  print(s)\n\nend\n";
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
    assert!(reset_text("local = \n").is_err());
}

#[test]
fn a_reset_is_refused_with_a_check() {
    let scratch = Scratch::new("reset-check");
    let text = "local a = 1\n\nlocal b = 2\n";

    scratch.file("a.lua", text);

    let ran = run_in(
        scratch.path(),
        &[
            "format",
            "--reset",
            "--check",
            "--formatter",
            "none",
            "a.lua",
        ],
    );

    assert_eq!(ran.code, 2);
    assert!(
        ran.stderr.contains(
            "stanza-lua: error: --reset cannot be combined with --check, as a check would have to reset a copy of each file."
        ),
        "{}",
        ran.stderr
    );
    assert_eq!(scratch.read("a.lua"), text);
}

#[test]
fn a_reset_formats_the_files_a_write_run_selects_and_a_second_run_writes_nothing() {
    let scratch = Scratch::new("reset-write");
    let text = "#!/usr/bin/env lua\n\nlocal a = require(\"a\")\n\n\nlocal b = require(\"b\")\n\nlocal function f()\n\n  local x = 1\n\n  -- Below.\n\n\n  print(x)\nend\n";

    scratch.file("src/named.lua", text);
    scratch.file("src/types.d.lua", text);
    scratch.file("other.lua", text);

    let arguments = ["format", "--reset", "--formatter", "none", "src"];
    let ran = run_in(scratch.path(), &arguments);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(
        scratch.read("src/named.lua"),
        "#!/usr/bin/env lua\nlocal a = require(\"a\")\n\nlocal b = require(\"b\")\n\nlocal function f()\n  local x = 1\n\n  -- Below.\n\n  print(x)\nend\n"
    );
    assert_eq!(scratch.read("src/types.d.lua"), text);
    assert_eq!(scratch.read("other.lua"), text);

    let again = run_in(scratch.path(), &arguments);

    assert_eq!(again.code, 0, "{}", again.stderr);
    assert!(!again.stdout.contains("formatted"), "{}", again.stdout);
}

const REGIONS: &str = "local a = 1\n\n--[[ keep me ]] --#region setup\nlocal b = 2\n--[[ keep me too ]] --#endregion other\n\n--[[ x ]] --#region empty\n--[[ y ]] --#endregion empty\n\nprint(a)\n";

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
            for comment in [
                "--[[ keep me ]]",
                "--[[ keep me too ]]",
                "--[[ x ]]",
                "--[[ y ]]",
            ] {
                assert!(text.contains(comment), "{level:?} lost {comment}:\n{text}");
            }
        }
    }
}

#[test]
fn ignored_fields_protect_nested_tables_functions_and_region_markers() {
    for (start, end) in [("ignore", ""), ("ignore start", "-- stylua: ignore end\n")] {
        let field = "x = { function()\n f()\n\n\n g()\n --#region A\n --#endregion A\nend },";
        let text = format!(
            "local t = {{\n-- stylua: {start}\n{field}\n{end}y = function()\n f()\n\n\n g()\nend,\n}}\n"
        );
        let fixed = fix_text(&text, &ALL_RULES, MAX_PASSES).expect("the text parses");
        assert!(fixed.settled);
        assert!(fixed.text.contains(field), "{}", fixed.text);
        assert!(fixed.text.contains("y = function()\n f()\n g()"));
        assert_eq!(
            reset(&text),
            text.replace("y = function()\n f()\n\n\n", "y = function()\n f()\n")
        );
    }
}

#[test]
fn ignored_field_ranges_keep_the_gaps_between_fields_and_end_at_the_table() {
    let fields = "a = 1,\n\n\nb = {\n 1,\n\n\n 2,\n},";
    let text = format!(
        "local t = {{\n-- stylua: ignore start\n{fields}\n}}\nlocal u = {{\n 1,\n\n\n 2,\n}}\n"
    );
    let expected = text.replace("local u = {\n 1,\n\n\n", "local u = {\n 1,\n");
    assert_eq!(reset(&text), expected);
    let fixed = fix_text(&text, &ALL_RULES, MAX_PASSES).expect("the text parses");
    assert!(fixed.text.contains(fields), "{}", fixed.text);
    assert!(fixed.text.contains("local u = {\n 1,\n 2,"));
}

#[test]
fn gaps_at_the_edges_of_ignored_fields_can_still_collapse() {
    let text = "local t = {\na = 0,\n-- stylua: ignore start\n\n\nb = 1,\n\n\nc = 2,\n\n\n-- stylua: ignore end\nd = 3,\n}\n";
    let expected = "local t = {\na = 0,\n-- stylua: ignore start\n\nb = 1,\n\n\nc = 2,\n\n-- stylua: ignore end\nd = 3,\n}\n";
    let rules: Vec<_> = ALL_RULES
        .iter()
        .copied()
        .filter(|rule| Level::Recommended.enables(rule.level))
        .collect();
    assert_eq!(fix_text(text, &rules, MAX_PASSES).unwrap().text, expected);
    assert_eq!(reset(text), expected);
}

#[test]
fn reset_keeps_the_literal_parts_of_a_luau_interpolated_string() {
    for newline in ["\n", "\r\n"] {
        let text =
            "local s = `a\\z\n\nb{n +\n\n1}c\\z\n\nd{n}e\\z\n\nf`\n\nlocal t = `g\\z\n\nh`\n";
        let expected =
            "local s = `a\\z\n\nb{n +\n1}c\\z\n\nd{n}e\\z\n\nf`\nlocal t = `g\\z\n\nh`\n"
                .replace('\n', newline);
        assert_eq!(reset(&text.replace('\n', newline)), expected);
        assert_eq!(reset(&expected), expected);
    }
}

#[test]
fn ignored_statements_keep_the_gap_below_a_doc_comment_between_them() {
    for gap in ["\n", "\n\n\n"] {
        let text = format!(
            "-- stylua: ignore start\nf()\n--- Doc.\n{gap}local x = 1\n\n-- stylua: ignore end\n"
        );
        let expected = text.replace("1\n\n", "1\n");
        assert_eq!(reset(&text), text);
        let fixed = fix_text(&text, &ALL_RULES, MAX_PASSES).unwrap();
        assert_eq!(fixed.text, expected);
        assert!(fixed.settled);
    }
}
