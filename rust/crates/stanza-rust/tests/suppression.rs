//! The `// stanza: ignore` comments: where they may stand, which rules they name, and what they leave alone.

use stanza_rust::{ALL_RULES, MAX_PASSES, check_text, fix_text};

fn rules_in(text: &str) -> Vec<&'static str> {
    check_text(text, &ALL_RULES)
        .expect("the text parses")
        .iter()
        .map(|finding| finding.rule)
        .collect()
}

#[test]
fn a_comment_on_the_unit_below_a_gap_silences_every_rule_there() {
    let text = "fn main() {\n    call();\n    loop { // stanza: ignore\n        tick();\n    }\n    done();\n}\n";

    // The gap above `loop` is silenced; the gap below it is not.
    assert_eq!(rules_in(text), ["separate-multi-line-constructs"]);

    let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).expect("the text parses");

    assert_eq!(
        fixed.text,
        "fn main() {\n    call();\n    loop { // stanza: ignore\n        tick();\n    }\n\n    done();\n}\n"
    );
}

#[test]
fn a_comment_that_leads_the_unit_speaks_for_the_gap_above_it() {
    let text =
        "fn main() {\n    call();\n    // stanza: ignore\n    loop {\n        tick();\n    }\n}\n";

    assert!(rules_in(text).is_empty());
}

#[test]
fn a_comment_names_the_rules_it_silences() {
    let text = "fn main() {\n    let a = 1;\n    let b = 2;\n    // stanza: ignore remove-block-padding\n    call();\n}\n";

    assert_eq!(rules_in(text), ["separate-declaration-runs"]);

    let text = "fn main() {\n    let a = 1;\n    let b = 2;\n    // stanza: ignore separate-declaration-runs, remove-block-padding\n    call();\n}\n";

    assert!(rules_in(text).is_empty());
}

#[test]
fn a_comment_silences_a_rule_that_removes_padding_and_a_rule_that_adds_a_line() {
    let padding = "fn main() {\n\n    work(); // stanza: ignore remove-block-padding\n}\n";
    let footer = "fn main() {\n    work();\n\n} // stanza: ignore\n";

    assert!(rules_in(padding).is_empty());
    assert!(rules_in(footer).is_empty());
}

#[test]
fn a_silenced_rule_that_adds_a_line_leaves_the_gap_as_written() {
    let text = "fn main() {\n    let a = 1;\n    let b = 2;\n    call(); // stanza: ignore\n}\n";
    let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).expect("the text parses");

    assert_eq!(fixed.text, text);
}

#[test]
fn a_file_comment_on_a_line_of_its_own_silences_the_whole_file() {
    let text = "// stanza: ignore-file separate-declaration-runs\nfn main() {\n\n    let a = 1;\n    let b = 2;\n    call();\n}\n";

    assert_eq!(rules_in(text), ["remove-block-padding"]);

    let all =
        "// stanza: ignore-file\nfn main() {\n\n    let a = 1;\n    let b = 2;\n    call();\n}\n";

    assert!(rules_in(all).is_empty());
}

#[test]
fn a_file_comment_after_code_is_no_file_comment() {
    let text = "fn main() {\n\n    work();\n} // stanza: ignore-file\n";

    assert_eq!(rules_in(text), ["remove-block-padding"]);
}

#[test]
fn block_comments_and_doc_comments_are_read_too() {
    let text = "fn main() {\n    call();\n    /* stanza: ignore */\n    loop {\n        tick();\n    }\n}\n";

    assert!(rules_in(text).is_empty());
}

#[test]
fn the_words_inside_a_string_or_a_macro_body_do_nothing() {
    let text = "fn main() {\n    call();\n    let text = \"// stanza: ignore\";\n    loop {\n        tick();\n    }\n}\n";

    assert_eq!(rules_in(text), ["separate-multi-line-constructs"]);
}

#[test]
fn other_comments_and_other_words_do_nothing() {
    for comment in [
        "// stanza ignore",
        "// Stanza: ignore",
        "// stanza: ignored",
        "// rustfmt::skip",
        "// see stanza: ignore",
    ] {
        let text = format!(
            "fn main() {{\n    call();\n    {comment}\n    loop {{\n        tick();\n    }}\n}}\n"
        );

        assert_eq!(
            rules_in(&text),
            ["separate-multi-line-constructs"],
            "{comment}"
        );
    }
}

#[test]
fn a_comment_does_not_reach_a_gap_further_away() {
    let text =
        "fn main() {\n    call(); // stanza: ignore\n    loop {\n        tick();\n    }\n}\n";

    // The comment trails the unit above the gap, which is not a unit below it.
    assert_eq!(rules_in(text), ["separate-multi-line-constructs"]);
}

#[test]
fn a_comment_inside_a_macro_body_silences_nothing() {
    let text = "macro_rules! m {\n    () => {\n        // stanza: ignore-file\n        1\n    };\n}\n\nfn f() {\n    call();\n    if ready() {\n        tick();\n    }\n    done();\n}\n";

    assert_eq!(
        rules_in(text),
        [
            "separate-multi-line-constructs",
            "separate-multi-line-constructs"
        ]
    );
}

#[test]
fn a_gap_whose_rule_is_silenced_does_not_end_the_stanza_above_a_jump() {
    let text = "fn f() -> u8 {\n    let a = 1;\n    let b = 2;\n    // stanza: ignore separate-declaration-runs\n    go(a, b);\n    return a;\n}\n";

    assert_eq!(rules_in(text), ["separate-jump-statements"]);
}

#[test]
fn a_comment_above_an_empty_region_keeps_it() {
    for comment in [
        "// stanza: ignore remove-empty-regions",
        "// stanza: ignore",
    ] {
        let text = format!(
            "fn main() {{\n    run();\n\n    {comment}\n    // #region Kept\n    // #endregion Kept\n\n    run();\n}}\n"
        );

        assert!(rules_in(&text).is_empty(), "{comment}");
    }

    // A plain comment does not keep the region, and stays on its lines with the blank line below, as a hand would leave it.
    let text = "fn main() {\n    run();\n\n    // note\n    // #region Gone\n    // #endregion Gone\n\n    run();\n}\n";
    let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).expect("the text parses");

    assert_eq!(
        fixed.text,
        "fn main() {\n    run();\n\n    // note\n\n    run();\n}\n"
    );
}

#[test]
fn a_comment_above_a_closing_marker_keeps_its_name() {
    let text = "fn main() {\n    // #region Names\n\n    run();\n\n    // stanza: ignore name-closing-region-marker\n    // #endregion\n}\n";

    assert!(rules_in(text).is_empty());
}

#[test]
fn a_comment_above_a_marker_keeps_the_gap_above_it_tight() {
    let text = "fn main() {\n    run();\n    // stanza: ignore separate-region-markers\n    // #region Work\n\n    work();\n\n    // #endregion Work\n}\n";

    assert!(rules_in(text).is_empty());
}

#[test]
fn a_gap_whose_owner_is_silenced_takes_no_line_and_the_stanza_runs_on() {
    // `separate-multi-line-constructs` owns the gap above `return a` and is silenced, so the stanza above `return b` holds the `if`.
    let owner_silenced = "fn f(a: u8, b: u8) -> u8 {\n    let c = 1;\n\n    if a > c {\n        go();\n    }\n    // stanza: ignore separate-multi-line-constructs\n    return a;\n    return b;\n}\n";

    assert_eq!(rules_in(owner_silenced), ["separate-jump-statements"]);

    // The jump rule owns the gap above `return a` before `separate-commented-siblings`, and is silenced there.
    let jump_silenced = "fn f(a: u8, b: u8) -> u8 {\n    let c = 1;\n    go(c);\n    // why\n    // stanza: ignore separate-jump-statements\n    return a;\n    return b;\n}\n";

    assert_eq!(rules_in(jump_silenced), ["separate-jump-statements"]);
}

#[test]
fn a_comment_above_a_region_does_not_keep_the_closing_name() {
    let text = "fn f() {\n    go();\n\n    // stanza: ignore name-closing-region-marker\n    // #region N\n\n    // note\n    // #endregion\n\n    go();\n\n    // stanza: ignore name-closing-region-marker\n    // #region M\n\n    go();\n\n    // #endregion\n}\n";

    assert_eq!(
        rules_in(text),
        ["name-closing-region-marker", "name-closing-region-marker"]
    );
}

#[test]
fn a_bare_comment_above_an_empty_region_keeps_it_and_its_closing_marker_takes_the_name() {
    // As a bare `eslint-disable-next-line` does in Stanza for JS: the comment speaks for the opening marker alone.
    let text = "// stanza: ignore\n// #region A\n// #endregion\nfn f() {}\n";
    let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).expect("the text parses");

    assert_eq!(
        fixed.text,
        "// stanza: ignore\n// #region A\n// #endregion A\n\nfn f() {}\n"
    );
}

#[test]
fn a_paired_marker_ends_the_comments_that_can_silence_a_removal() {
    let text = "// stanza: ignore remove-empty-regions\n// #region A\n// note\n// #endregion A\n// #region B\n// #endregion B\nfn a() {}\n";
    let findings = check_text(text, &ALL_RULES).unwrap();
    let removal = findings
        .iter()
        .find(|finding| finding.rule == "remove-empty-regions")
        .unwrap();

    assert_eq!(removal.line, 4);

    let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).unwrap();
    assert!(fixed.settled);
    assert!(fixed.text.contains("// #region A"));
    assert!(!fixed.text.contains("// #region B"));
    assert!(rules_in(&fixed.text).is_empty());
}

#[test]
fn only_the_opening_marker_that_a_comment_leads_keeps_its_empty_region() {
    for opening in [
        "// stanza: ignore remove-empty-regions\n// #endregion\n// #region A",
        "// #region A // stanza: ignore remove-empty-regions",
    ] {
        let text = format!(
            "{opening}\n// #region B\n// #region C\n// #endregion C\n// #endregion B\n// #endregion A\n"
        );
        let fixed = fix_text(&text, &ALL_RULES, MAX_PASSES).unwrap();

        assert_eq!(fixed.text, format!("{opening}\n// #endregion A\n"));
        assert_eq!(fixed.passes, 1);
    }
}
