//! The `-- stanza: ignore` comments: where they may stand, which rules they name, and what they leave alone.

use stanza_lua::{ALL_RULES, MAX_PASSES, check_text, fix_text};

fn rules_in(text: &str) -> Vec<&'static str> {
    check_text(text, &ALL_RULES)
        .expect("the text parses")
        .iter()
        .map(|finding| finding.rule)
        .collect()
}

#[test]
fn a_comment_on_the_unit_below_a_gap_silences_every_rule_there() {
    let text = "call()\nwhile ready() do -- stanza: ignore\n  tick()\nend\ndone()\n";

    // The gap above `while` is silenced; the gap below it is not.
    assert_eq!(rules_in(text), ["separate-multi-line-constructs"]);

    let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).expect("the text parses");

    assert_eq!(
        fixed.text,
        "call()\nwhile ready() do -- stanza: ignore\n  tick()\nend\n\ndone()\n"
    );
}

#[test]
fn a_comment_that_leads_the_unit_speaks_for_the_gap_above_it() {
    let text = "call()\n-- stanza: ignore\nwhile ready() do\n  tick()\nend\n";

    assert!(rules_in(text).is_empty());
}

#[test]
fn a_comment_names_the_rules_it_silences() {
    let text = "local a = 1\nlocal b = 2\n-- stanza: ignore remove-block-padding\ncall()\n";

    assert_eq!(rules_in(text), ["separate-declaration-runs"]);

    let text = "local a = 1\nlocal b = 2\n-- stanza: ignore separate-declaration-runs, remove-block-padding\ncall()\n";

    assert!(rules_in(text).is_empty());
}

#[test]
fn a_comment_silences_a_rule_that_removes_padding() {
    let padding = "function f()\n\n  work() -- stanza: ignore remove-block-padding\nend\n";
    let footer = "function f()\n  work()\n\nend -- stanza: ignore\n";

    assert!(rules_in(padding).is_empty());
    assert!(rules_in(footer).is_empty());
}

#[test]
fn a_silenced_rule_that_adds_a_line_leaves_the_gap_as_written() {
    let text = "local a = 1\nlocal b = 2\ncall() -- stanza: ignore\n";
    let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).expect("the text parses");

    assert_eq!(fixed.text, text);
}

#[test]
fn a_file_comment_on_a_line_of_its_own_silences_the_whole_file() {
    let text = "-- stanza: ignore-file separate-declaration-runs\nfunction f()\n\n  local a = 1\n  local b = 2\n  call()\nend\n";

    assert_eq!(rules_in(text), ["remove-block-padding"]);

    let all =
        "-- stanza: ignore-file\nfunction f()\n\n  local a = 1\n  local b = 2\n  call()\nend\n";

    assert!(rules_in(all).is_empty());
}

#[test]
fn a_file_comment_after_code_is_no_file_comment() {
    let text = "function f()\n\n  work()\nend -- stanza: ignore-file\n";

    assert_eq!(rules_in(text), ["remove-block-padding"]);
}

#[test]
fn long_comments_are_read_too() {
    let text = "call()\n--[[ stanza: ignore ]]\nwhile ready() do\n  tick()\nend\n";

    assert!(rules_in(text).is_empty());

    let text = "call()\n--[==[ stanza: ignore ]==]\nwhile ready() do\n  tick()\nend\n";

    assert!(rules_in(text).is_empty());
}

#[test]
fn the_words_inside_a_string_do_nothing() {
    let text = "call()\nlocal text = \"-- stanza: ignore\"\nwhile ready() do\n  tick()\nend\n";

    assert_eq!(rules_in(text), ["separate-multi-line-constructs"]);

    let text = "call()\nlocal text = [[\n-- stanza: ignore\n]]\nwhile ready() do\n  tick()\nend\n";

    assert_eq!(
        rules_in(text),
        [
            "separate-multi-line-constructs",
            "separate-multi-line-constructs"
        ]
    );
}

#[test]
fn other_comments_and_other_words_do_nothing() {
    for comment in [
        "-- stanza ignore",
        "-- Stanza: ignore",
        "-- stanza: ignored",
        "-- stylua: ignore",
        "-- see stanza: ignore",
    ] {
        let text = format!("call()\n{comment}\nwhile ready() do\n  tick()\nend\n");

        assert_eq!(
            rules_in(&text),
            ["separate-multi-line-constructs"],
            "{comment}"
        );
    }
}

#[test]
fn the_table_order_decides_which_rule_owns_a_gap_where_one_of_two_is_silenced() {
    // Both rules ask for the gap above `goto`. The first of them in the table owns it,
    // and a silenced owner leaves the gap as written rather than handing it on.
    let text = "local function f()\n  foo(\n    1\n  )\n  -- stanza: ignore separate-jump-statements\n  goto done\nend\n";
    let spaced = "local function f()\n  foo(\n    1\n  )\n\n  -- stanza: ignore separate-jump-statements\n  goto done\nend\n";
    let rule = |name: &str| {
        *ALL_RULES
            .iter()
            .find(|rule| rule.name == name)
            .expect("the rule exists")
    };
    let constructs = rule("separate-multi-line-constructs");
    let jumps = rule("separate-jump-statements");

    let fixed = |rules: &[stanza_lua::Rule]| {
        fix_text(text, rules, MAX_PASSES)
            .expect("the text parses")
            .text
    };

    // In `ALL_RULES`, `separate-multi-line-constructs` comes first, owns the gap and writes the line.
    assert_eq!(fixed(&ALL_RULES), spaced);
    assert_eq!(fixed(&[constructs, jumps]), spaced);
    assert_eq!(fixed(&[jumps, constructs]), text);
}

#[test]
fn a_paired_marker_ends_the_comments_that_can_silence_a_removal() {
    let text = "-- stanza: ignore remove-empty-regions\n-- #region A\n-- note\n-- #endregion A\n-- #region B\n-- #endregion B\na()\n";
    let findings = check_text(text, &ALL_RULES).unwrap();
    let removal = findings
        .iter()
        .find(|finding| finding.rule == "remove-empty-regions")
        .unwrap();

    assert_eq!(removal.line, 4);

    let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).unwrap();
    assert!(fixed.settled);
    assert!(fixed.text.contains("-- #region A"));
    assert!(!fixed.text.contains("-- #region B"));
    assert!(rules_in(&fixed.text).is_empty());
}

#[test]
fn only_the_opening_marker_that_a_comment_leads_keeps_its_empty_region() {
    for opening in [
        "-- stanza: ignore remove-empty-regions\n-- #endregion\n-- #region A",
        "-- #region A -- stanza: ignore remove-empty-regions",
    ] {
        let text = format!(
            "{opening}\n-- #region B\n-- #region C\n-- #endregion C\n-- #endregion B\n-- #endregion A\n\na()\n"
        );
        let fixed = fix_text(&text, &ALL_RULES, MAX_PASSES).unwrap();

        assert_eq!(fixed.text, format!("{opening}\n-- #endregion A\n\na()\n"));
        assert_eq!(fixed.passes, 1);
    }
}
