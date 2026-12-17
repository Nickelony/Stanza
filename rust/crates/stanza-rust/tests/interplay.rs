//! Where two rules meet across passes: the text every rule leaves, and the passes it takes to settle.
//!
//! A fixture runs one rule, or every rule in table order, so the cases where rules meet live here:
//! the ones that take a second pass, the ones that hold the rules to one pass, and the ones that try other table orders.

use stanza_rust::{ALL_RULES, MAX_PASSES, check_text, fix_text};

// Fixes a text with every rule and returns the text and the passes.
fn fix(text: &str) -> (String, usize) {
    let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).expect("the text parses");

    assert!(fixed.settled, "the fix settles");

    (fixed.text, fixed.passes)
}

#[test]
fn a_doc_comment_joined_to_its_item_is_set_apart_from_the_item_above_in_the_same_pass() {
    let (text, passes) = fix("fn a() {\n    one();\n}\n/// B.\n\nfn b() {}\n");

    assert_eq!(text, "fn a() {\n    one();\n}\n\n/// B.\nfn b() {}\n");
    assert_eq!(passes, 1);
}

#[test]
fn a_region_below_a_header_takes_one_blank_line_above_it() {
    let (text, _) =
        fix("//! Totals.\n// #region Imports\nuse std::fmt;\n// #endregion\nfn f() {}\n");

    assert_eq!(
        text,
        "//! Totals.\n\n// #region Imports\n\nuse std::fmt;\n\n// #endregion Imports\n\nfn f() {}\n"
    );
}

#[test]
fn a_named_empty_region_is_removed_and_not_renamed() {
    for (text, settled) in [
        (
            "fn f() {\n    // #region X\n    // #endregion\n    run();\n}\n",
            "fn f() {\n    run();\n}\n",
        ),
        // Below a statement, the region goes before its markers take a blank line.
        (
            "fn f() {\n    let a = 1;\n    // #region X\n    // #endregion\n    run();\n}\n",
            "fn f() {\n    let a = 1;\n    run();\n}\n",
        ),
    ] {
        let (text, passes) = fix(text);

        assert_eq!(text, settled);
        assert_eq!(passes, 1);
    }
}

// Fixes a text with the rules in the order given and returns the text.
fn fix_with(text: &str, rules: &[stanza_rust::Rule]) -> String {
    let fixed = fix_text(text, rules, MAX_PASSES).expect("the text parses");

    assert!(fixed.settled, "the fix settles");

    fixed.text
}

#[test]
fn a_gap_another_rule_fills_ends_the_stanza_above_a_jump_in_every_order() {
    assert_settles(
        &["separate-jump-statements"],
        &[
            // `separate-declaration-runs` sets the run of lets apart, so the stanza above the jump is one call.
            (
                "fn f() -> u8 {\n    let a = 1;\n    let b = 2;\n    go(a, b);\n    return a;\n}\n",
                "fn f() -> u8 {\n    let a = 1;\n    let b = 2;\n\n    go(a, b);\n    return a;\n}\n",
            ),
            // `separate-commented-siblings` sets the comment apart, so the stanza above the jump is one call.
            (
                "fn f() -> u8 {\n    let a = 1;\n    // why\n    go(a);\n    return a;\n}\n",
                "fn f() -> u8 {\n    let a = 1;\n\n    // why\n    go(a);\n    return a;\n}\n",
            ),
            // The blank line this rule writes above the first jump ends the stanza above the second.
            (
                "fn f() -> u8 {\n    let a = 1;\n    let b = 2;\n    return a;\n    return b;\n}\n",
                "fn f() -> u8 {\n    let a = 1;\n    let b = 2;\n\n    return a;\n    return b;\n}\n",
            ),
        ],
    );
}

#[test]
fn a_marker_of_a_region_removed_in_the_same_pass_takes_no_blank_line() {
    let (text, passes) = fix(
        "fn f() {\n    let a = 1;\n    // stanza: ignore separate-jump-statements\n    // #region E\n    // #endregion\n    let b = 2;\n}\n",
    );

    assert_eq!(
        text,
        "fn f() {\n    let a = 1;\n    // stanza: ignore separate-jump-statements\n    let b = 2;\n}\n"
    );
    assert_eq!(passes, 1);
}

// The table in its own order, reversed, and with the named rules moved to either end.
fn orders(names: &[&str]) -> [Vec<stanza_rust::Rule>; 4] {
    orders_of(&ALL_RULES, names)
}

fn orders_of(table: &[stanza_rust::Rule], names: &[&str]) -> [Vec<stanza_rust::Rule>; 4] {
    let named = |rule: &&stanza_rust::Rule| names.contains(&rule.name);
    let chosen = table.iter().filter(named);
    let others = table.iter().filter(|rule| !named(rule));

    [
        table.to_vec(),
        table.iter().rev().copied().collect(),
        chosen.clone().chain(others.clone()).copied().collect(),
        others.chain(chosen).copied().collect(),
    ]
}

// The opt-in rules that keep a run together own the gaps the gather rules judge, so the gather cases leave them off.
const RUN_KEEPERS: [&str; 2] = ["keep-statement-runs-together", "keep-member-runs-together"];

// Settles each text as `assert_settles` does, with every rule but the run keepers.
fn assert_gathers(names: &[&str], cases: &[(&str, &str)]) {
    let table: Vec<stanza_rust::Rule> = ALL_RULES
        .iter()
        .filter(|rule| !RUN_KEEPERS.contains(&rule.name))
        .copied()
        .collect();

    assert_settles_in(&table, names, cases);
}

// Fixes each text in every order, and its settled text too, and holds each to one result that a second fix keeps.
fn assert_settles(names: &[&str], cases: &[(&str, &str)]) {
    assert_settles_in(&ALL_RULES, names, cases);
}

fn assert_settles_in(table: &[stanza_rust::Rule], names: &[&str], cases: &[(&str, &str)]) {
    for (text, settled) in cases {
        for (index, rules) in orders_of(table, names).iter().enumerate() {
            assert_eq!(&fix_with(text, rules), settled, "order {index}: {text}");
            assert_eq!(
                &fix_with(settled, rules),
                settled,
                "order {index}, settled: {settled}"
            );
        }
    }
}

#[test]
fn a_loose_run_gathers_up_to_the_blank_lines_the_separating_rules_ask_for() {
    assert_gathers(
        &["gather-loose-statements"],
        &[
            // `separate-declaration-runs` keeps the blank line below the lets, and the calls past them are two.
            (
                "fn f() {\n    let a = 1;\n\n    let b = 2;\n\n    let c = 3;\n\n    let d = 4;\n\n    go(a);\n\n    go(b);\n}\n",
                "fn f() {\n    let a = 1;\n    let b = 2;\n    let c = 3;\n    let d = 4;\n\n    go(a);\n\n    go(b);\n}\n",
            ),
            // The blank line `separate-declaration-runs` writes counts as written, so the call below it opens a run.
            (
                "fn f() {\n    let a = 1;\n    let b = 2;\n    one();\n\n    two();\n\n    three();\n\n    four();\n}\n",
                "fn f() {\n    let a = 1;\n    let b = 2;\n\n    one();\n    two();\n    three();\n    four();\n}\n",
            ),
            // `separate-guard-clauses` sets the guard apart, so the calls below it gather.
            (
                "fn f(x: Option<u8>) {\n    let Some(y) = x else { return };\n    one(y);\n\n    two();\n\n    three();\n\n    four();\n}\n",
                "fn f(x: Option<u8>) {\n    let Some(y) = x else { return };\n\n    one(y);\n    two();\n    three();\n    four();\n}\n",
            ),
            // `separate-multi-line-constructs` sets the `if` apart, so the call tight above it still joins the run.
            (
                "fn f(x: bool) {\n    one();\n\n    two();\n\n    three();\n\n    four();\n    if x {\n        five();\n    }\n}\n",
                "fn f(x: bool) {\n    one();\n    two();\n    three();\n    four();\n\n    if x {\n        five();\n    }\n}\n",
            ),
            // A jump ends the run, and the call tight above it stays with it, as `separate-jump-statements` asks nothing there.
            (
                "fn f() -> u8 {\n    one();\n\n    two();\n\n    three();\n\n    four();\n\n    five();\n    return 1;\n}\n",
                "fn f() -> u8 {\n    one();\n    two();\n    three();\n    four();\n\n    five();\n    return 1;\n}\n",
            ),
            // A run of three below a jump's stanza is left as written.
            (
                "fn f() -> u8 {\n    one();\n\n    two();\n\n    three();\n    return 1;\n}\n",
                "fn f() -> u8 {\n    one();\n\n    two();\n\n    three();\n    return 1;\n}\n",
            ),
            // Two blank lines go in one pass, before `collapse-extra-blank-lines` cuts them to one.
            (
                "fn f() {\n    one();\n\n\n    two();\n\n    three();\n\n    four();\n}\n",
                "fn f() {\n    one();\n    two();\n    three();\n    four();\n}\n",
            ),
        ],
    );
}

#[test]
fn a_blank_line_asked_for_inside_a_kept_group_goes_above_the_group_in_every_order() {
    assert_settles(
        &[
            "keep-guard-with-binding",
            "keep-accumulator-with-loop",
            "separate-multi-line-constructs",
            "gather-loose-statements",
        ],
        &[
            // The keeper removes the blank line inside the group, and the line `separate-multi-line-constructs` asks for goes above it.
            (
                "fn f(id: u32) -> u32 {\n    audit(id);\n    let customer = find(id);\n\n    if customer == 0 {\n        return 0;\n    }\n    show(customer)\n}\n",
                "fn f(id: u32) -> u32 {\n    audit(id);\n\n    let customer = find(id);\n    if customer == 0 {\n        return 0;\n    }\n\n    show(customer)\n}\n",
            ),
            // The blank line above the group stays, and the gather rule leaves it, as it would write it back.
            (
                "fn f(v: &[u32]) -> u32 {\n    one();\n\n    two();\n\n    let mut total = 0;\n    for x in v {\n        total += x;\n    }\n\n    total\n}\n",
                "fn f(v: &[u32]) -> u32 {\n    one();\n\n    two();\n\n    let mut total = 0;\n    for x in v {\n        total += x;\n    }\n\n    total\n}\n",
            ),
        ],
    );
}

#[test]
fn a_kept_group_is_read_alike_whatever_keeper_comes_first() {
    // `keep-statement-runs-together` claims the gaps of the run of assignments too,
    // and the group `keep-guard-with-binding` holds stays one group in every order. The table is one a fuzzer found it in.
    let off = [
        "keep-attribute-with-item",
        "keep-single-line-match-arms-together",
        "keep-multi-line-match-arms-together",
        "keep-initialization-with-calls",
        "keep-member-runs-together",
        "collapse-extra-blank-lines",
        "separate-declaration-runs",
        "separate-await-runs",
        "separate-local-function-runs",
        "separate-checked-stanzas",
        "separate-documented-fields-and-variants",
        "separate-import-groups",
        "separate-documented-siblings",
    ];
    let table: Vec<stanza_rust::Rule> = ALL_RULES
        .iter()
        .filter(|rule| !off.contains(&rule.name))
        .copied()
        .collect();

    assert_settles_in(
        &table,
        &[
            "keep-guard-with-binding",
            "keep-statement-runs-together",
            "keep-guard-clauses-together",
            "separate-assignment-runs",
        ],
        &[(
            "fn f() -> u8 {
    db.x = 4;
    a = make();

    a = make();

    let Some(d) = a else {
        return 2;
    };

    /// doc

    continue;
}
",
            "fn f() -> u8 {
    db.x = 4;

    a = make();
    a = make();
    let Some(d) = a else {
        return 2;
    };

    /// doc

    continue;
}
",
        )],
    );
}

// The rules of the Stanza level with the named rules on beside them, as the C# convergence rows read a level.
fn stanza_with(names: &[&str]) -> Vec<stanza_rust::Rule> {
    ALL_RULES
        .iter()
        .filter(|rule| rule.level.name() != "opt-in" || names.contains(&rule.name))
        .copied()
        .collect()
}

#[test]
fn the_run_rules_read_the_edges_of_a_checked_stanza_as_run_ends_in_every_order() {
    let names = [
        "separate-checked-stanzas",
        "keep-dependent-bindings-together",
    ];

    assert_settles_in(
        &stanza_with(&names[..1]),
        &["separate-checked-stanzas", "separate-declaration-runs"],
        &[(
            "fn f() -> Option<u8> {
    audit();
    let a = parse(text);
    let order = find(id);
    if order.is_none() { return None; }
    audit();
    return order;
}
",
            "fn f() -> Option<u8> {
    audit();
    let a = parse(text);

    let order = find(id);
    if order.is_none() { return None; }

    audit();
    return order;
}
",
        )],
    );

    // The dependent bindings keeper writes no blank line inside the checked stanza.
    assert_settles_in(
        &stanza_with(&names),
        &names,
        &[(
            "fn f() -> Option<u8> {
    audit();
    let a = parse(text);

    let b = a.trim();
    let order = find(id);
    if order.is_none() { return None; }
    audit();
    return order + b;
}
",
            "fn f() -> Option<u8> {
    audit();

    let a = parse(text);
    let b = a.trim();

    let order = find(id);
    if order.is_none() { return None; }

    audit();
    return order + b;
}
",
        )],
    );
}

#[test]
fn the_run_rules_read_a_line_moved_above_a_kept_group_as_blank_in_every_order() {
    // The multi-line guard's blank line goes above the kept pair, which ends the run of lets there.
    assert_settles_in(
        &stanza_with(&["keep-guard-with-binding"]),
        &[
            "keep-guard-with-binding",
            "separate-multi-line-constructs",
            "separate-declaration-runs",
        ],
        &[(
            "fn f() -> Option<u8> {
    audit();
    let name = id.to_string();
    let order = find(id);

    if order.is_none() {
        return None;
    }

    order + name
}
",
            "fn f() -> Option<u8> {
    audit();
    let name = id.to_string();

    let order = find(id);
    if order.is_none() {
        return None;
    }

    order + name
}
",
        )],
    );
}

#[test]
fn a_lone_let_above_a_guarded_dependent_group_is_set_apart_in_every_order() {
    // The multi-line guard's line goes above the kept group, which leaves `v7` a lone `let` above the run of the group.
    let names = [
        "keep-guard-with-binding",
        "keep-dependent-bindings-together",
    ];

    assert_settles_in(
        &stanza_with(&names),
        &[
            "keep-guard-with-binding",
            "separate-declaration-runs",
            "separate-multi-line-constructs",
        ],
        &[(
            "fn f() -> Option<u8> {
    audit();
    let v7 = id + text;
    let a = find(id);
    let b = parse(a);
    if b.is_none() {
        return None;
    }
    return v7;
}
",
            "fn f() -> Option<u8> {
    audit();

    let v7 = id + text;

    let a = find(id);
    let b = parse(a);
    if b.is_none() {
        return None;
    }

    return v7;
}
",
        )],
    );
}

// The rules of a level with the named rules on beside them.
fn level_with(level: &str, names: &[&str]) -> Vec<stanza_rust::Rule> {
    let rank = |name: &str| {
        ["minimal", "recommended", "stanza", "opt-in"]
            .iter()
            .position(|word| *word == name)
    };

    ALL_RULES
        .iter()
        .filter(|rule| rank(rule.level.name()) <= rank(level) || names.contains(&rule.name))
        .copied()
        .collect()
}

// Fixes a text with a level and the named rules on, `db` the receiver root, and checks the fix settles in one pass.
fn assert_receiver_cases(level: &str, cases: &[(&str, &str)]) {
    let options = stanza_rust::Options {
        receiver_roots: stanza_rust::ReceiverRoots::Names(vec!["db".to_string()]),
        ..stanza_rust::Options::default()
    };
    let rules = level_with(level, &["separate-receiver-groups"]);

    for (before, after) in cases {
        let fixed = stanza_rust::fix_text_with(before, &rules, &options, MAX_PASSES)
            .expect("the text parses");

        assert_eq!(&fixed.text, after, "{level}: {before}");
        assert_eq!(fixed.passes, 1, "{level}: {before}");
    }
}

// The rule that reports the gap above the given line, with `db` the receiver root, at a level.
fn receiver_owner(level: &str, text: &str, line: usize) -> Vec<&'static str> {
    let options = stanza_rust::Options {
        receiver_roots: stanza_rust::ReceiverRoots::Names(vec!["db".to_string()]),
        ..stanza_rust::Options::default()
    };
    let rules = level_with(level, &["separate-receiver-groups"]);

    stanza_rust::check_text_with(text, &rules, &options)
        .expect("the text parses")
        .iter()
        .filter(|finding| finding.line == line)
        .map(|finding| finding.rule)
        .collect()
}

#[test]
fn a_receiver_group_is_set_apart_from_a_jump_or_a_tail_whoever_owns_the_gap() {
    for level in ["minimal", "recommended", "stanza"] {
        assert_receiver_cases(
            level,
            &[
                (
                    "fn f(db: Db) -> u8 {\n    audit();\n    db.write(1);\n    db.close();\n    return 1;\n}\n",
                    "fn f(db: Db) -> u8 {\n    audit();\n\n    db.write(1);\n    db.close();\n\n    return 1;\n}\n",
                ),
                (
                    "fn f(db: Db) -> u8 {\n    audit();\n    db.write(1);\n    db.close();\n    1\n}\n",
                    "fn f(db: Db) -> u8 {\n    audit();\n\n    db.write(1);\n    db.close();\n\n    1\n}\n",
                ),
            ],
        );
    }

    // The jump rule, on at Stanza, owns the gap above the `return`; below that level the receiver rule does.
    let text = "fn f(db: Db) -> u8 {
    audit();
    db.write(1);
    db.close();
    return 1;
}
";

    assert_eq!(
        receiver_owner("stanza", text, 4),
        ["separate-jump-statements"]
    );
    assert_eq!(
        receiver_owner("recommended", text, 4),
        ["separate-receiver-groups"]
    );
}

#[test]
fn a_receiver_group_is_set_apart_across_a_comment_at_every_level() {
    for level in ["minimal", "recommended", "stanza"] {
        assert_receiver_cases(
            level,
            &[
                (
                    "fn f(db: Db) {\n    audit();\n    // c\n    db.write(1);\n    db.close();\n    audit();\n}\n",
                    "fn f(db: Db) {\n    audit();\n\n    // c\n    db.write(1);\n    db.close();\n\n    audit();\n}\n",
                ),
                (
                    "fn f(db: Db) {\n    audit();\n    db.write(1);\n    db.close();\n    // c\n    audit();\n}\n",
                    "fn f(db: Db) {\n    audit();\n\n    db.write(1);\n    db.close();\n\n    // c\n    audit();\n}\n",
                ),
            ],
        );
    }
}

#[test]
fn a_multi_line_call_ends_a_run_of_calls_as_csharp_reads_it() {
    for rules in [
        level_with(
            "recommended",
            &["separate-multi-line-constructs", "separate-invocation-runs"],
        ),
        level_with("stanza", &[]),
    ] {
        assert_settles_in(
            &rules,
            &[],
            &[(
                "fn m(id: u32) -> Option<u8> {\n    audit();\n    let a = find(id);\n    log(a);\n    log(\n        a,\n    );\n    None\n}\n",
                "fn m(id: u32) -> Option<u8> {\n    audit();\n    let a = find(id);\n    log(a);\n\n    log(\n        a,\n    );\n\n    None\n}\n",
            )],
        );
    }
}

#[test]
fn a_statement_that_shares_its_line_keeps_its_run_key_as_csharp_reads_it() {
    let body = |lines: &[&str]| {
        let mut text = String::from("fn m(id: u32) -> Option<u8> {\n");

        for line in lines {
            if !line.is_empty() {
                text.push_str("    ");
                text.push_str(line);
            }

            text.push('\n');
        }

        text + "}\n"
    };
    let p = "parse(a);";
    let three = "parse(a); parse(a); parse(a);";

    for (before, after) in [
        // C#'s rows s1 and s1b: the shared line runs with the calls beside it, and the `let` above is a lone one.
        (
            body(&["audit();", "let a = find(id);", three, p, p, "None"]),
            body(&[
                "audit();",
                "",
                "let a = find(id);",
                "",
                three,
                p,
                p,
                "",
                "None",
            ]),
        ),
        (
            body(&["audit();", "let a = find(id);", p, p, three, "None"]),
            body(&[
                "audit();",
                "",
                "let a = find(id);",
                "",
                p,
                p,
                three,
                "",
                "None",
            ]),
        ),
        // C#'s row s5: two `let`s on one line run with the `let` below them.
        (
            body(&[
                "audit();",
                "let a = find(id); let b = find(id);",
                "let c = find(id);",
                "parse(c);",
                "None",
            ]),
            body(&[
                "audit();",
                "",
                "let a = find(id); let b = find(id);",
                "let c = find(id);",
                "",
                "parse(c);",
                "None",
            ]),
        ),
    ] {
        assert_settles_in(
            &level_with(
                "recommended",
                &["separate-invocation-runs", "separate-declaration-runs"],
            ),
            &[],
            &[(before.as_str(), after.as_str())],
        );
    }
}

#[test]
fn a_keeper_that_asks_about_the_gap_above_its_group_settles_at_every_level() {
    // The initialization keeper asks whether the gap above `let s` takes a blank line, which asks the run of calls below,
    // which asks whether the keeper joins the gap below `let s`: that read never calls the keeper back.
    let text = "fn m(id: u32, text: &str) -> Option<String> {
    audit();
    let s = Svc::new();

    s.go(1);
    s.go(2);
    None
}
";
    let keeper = ["keep-initialization-with-calls"];

    for table in [
        level_with("recommended", &keeper),
        level_with("stanza", &keeper),
        ALL_RULES.to_vec(),
    ] {
        let fixed = fix_with(text, &table);

        assert_eq!(fix_with(&fixed, &table), fixed, "{fixed}");
    }
}

#[test]
fn every_keeper_beside_a_lone_let_and_a_run_settles_without_calling_itself() {
    // Two statements above a run of two, with or without a blank line above and below the second,
    // which is where a keeper's claim and a run rule's claim ask about each other's gaps.
    let pool = [
        "audit();",
        "let s = Svc::new();",
        "let a = find(id);",
        "let mut b = parse(a);",
        "if b.is_none() { return None; }",
        "x = 1;",
        "// note",
        "for item in a { n += item; }",
    ];
    let runs = [
        ["s.go(1);", "s.go(2);"],
        ["x = a;", "y = b;"],
        ["let c = a;", "let d = b;"],
        ["let mut n = 0;", "let mut m = 1;"],
        ["assert!(a);", "assert!(b);"],
    ];
    let tables = [
        level_with("recommended", &stanza_rust::rules::GROUP_KEEPERS),
        level_with("stanza", &stanza_rust::rules::GROUP_KEEPERS),
        ALL_RULES.to_vec(),
    ];

    for upper in pool {
        for lower in pool {
            for [first, second] in runs {
                for blanks in 0..4 {
                    let above = if blanks & 1 == 0 { "" } else { "\n" };
                    let below = if blanks & 2 == 0 { "" } else { "\n" };
                    let text = format!(
                        "fn m(id: u32) -> Option<u8> {{\n    {upper}\n{above}    {lower}\n{below}    {first}\n    {second}\n    None\n}}\n"
                    );

                    for table in &tables {
                        fix_text(&text, table, MAX_PASSES).expect("the text parses");
                    }
                }
            }
        }
    }
}

#[test]
fn a_let_a_keeper_joins_to_the_unit_above_it_is_no_lone_one_in_every_order() {
    // `let mut b` reads `a`, so the dependent bindings keeper joins it to `let a`, and the run of calls below asks nothing above it.
    let names = [
        "keep-dependent-bindings-together",
        "separate-declaration-runs",
        "separate-invocation-runs",
    ];

    assert_settles_in(
        &level_with("recommended", &names),
        &[
            "keep-dependent-bindings-together",
            "separate-declaration-runs",
        ],
        &[(
            "fn f() -> Option<u8> {\n    audit();\n    let a = find(id);\n    let mut b = a + text;\n    let c = parse(text);\n    let d = parse(text);\n    return d;\n}\n",
            "fn f() -> Option<u8> {\n    audit();\n    let a = find(id);\n    let mut b = a + text;\n\n    let c = parse(text);\n    let d = parse(text);\n\n    return d;\n}\n",
        )],
    );
}

#[test]
fn a_lone_let_reads_the_comment_and_the_multi_line_gaps_below_it_as_csharp_does() {
    let names = [
        "separate-invocation-runs",
        "separate-commented-siblings",
        "separate-multi-line-constructs",
    ];
    let table: Vec<stanza_rust::Rule> = ALL_RULES
        .iter()
        .filter(|rule| names.contains(&rule.name))
        .copied()
        .collect();

    assert_settles_in(
        &table,
        &names,
        &[
            // The commented siblings rule sets the comment apart, so the `let` above it is no lone one.
            (
                "fn f() {\n    audit();\n    let v = id + 1;\n    // note\n    log(v);\n    log(id);\n}\n",
                "fn f() {\n    audit();\n    let v = id + 1;\n\n    // note\n    log(v);\n    log(id);\n}\n",
            ),
            // The multi-line call ends the run below, so it is no run of two.
            (
                "fn f() {\n    audit();\n    let v = id + 1;\n    log(\n        v,\n    );\n    log(id);\n}\n",
                "fn f() {\n    audit();\n    let v = id + 1;\n\n    log(\n        v,\n    );\n\n    log(id);\n}\n",
            ),
        ],
    );
}

#[test]
fn a_macro_guard_reads_the_name_before_an_inequality() {
    for operand in [
        "answer",
        "r#answer",
        "answer /* note */",
        "r#answer /* note */",
    ] {
        let text = format!(
            "fn f() {{\n    let answer = 1;\n    if matches!(2, x if {operand} != x) {{ return; }}\n}}\n"
        );

        assert_settles(
            &["separate-checked-stanzas", "keep-guard-with-binding"],
            &[(&text, &text)],
        );
    }
}

#[test]
fn a_checked_stanza_settles_with_its_keepers_in_every_order() {
    assert_settles(
        &[
            "separate-checked-stanzas",
            "keep-guard-with-binding",
            "keep-guard-clauses-together",
            "separate-multi-line-constructs",
            "separate-jump-statements",
        ],
        &[
            // The keepers join the stanza, and the blank lines around it stay where the checked rule asks for them.
            (
                "fn f(id: u32) -> bool {
    audit(id);
    let order = find(id);

    let status = state(&order);
    if order.is_none() {
        return false;
    }

    if status.closed {
        return false;
    }
    send(order);
    return true;
}
",
                "fn f(id: u32) -> bool {
    audit(id);

    let order = find(id);
    let status = state(&order);
    if order.is_none() {
        return false;
    }
    if status.closed {
        return false;
    }

    send(order);
    return true;
}
",
            ),
            // A jump below the chain takes the blank line the checked rule asks for too.
            (
                "fn f(id: u32) -> u32 {
    audit(id);
    let order = find(id);
    if order == 0 { return 0; }
    return order;
}
",
                "fn f(id: u32) -> u32 {
    audit(id);

    let order = find(id);
    if order == 0 { return 0; }

    return order;
}
",
            ),
        ],
    );
}

#[test]
fn a_loose_run_inside_a_region_gathers_and_its_markers_keep_their_blank_lines() {
    assert_settles(
        &["gather-loose-statements"],
        &[(
            "fn f() {\n    // #region Steps\n    one();\n\n    two();\n\n    three();\n\n    four();\n    // #endregion\n}\n",
            "fn f() {\n    // #region Steps\n\n    one();\n    two();\n    three();\n    four();\n\n    // #endregion Steps\n}\n",
        )],
    );
}

#[test]
fn a_loose_run_of_members_gathers_up_to_the_blank_lines_the_group_rules_ask_for() {
    assert_gathers(
        &["gather-loose-members"],
        &[
            // `separate-item-groups` keeps the blank line between the constants and the statics, so each run holds two.
            (
                "const SUM: u32 = 9;\n\nconst COUNT: u32 = 8;\n\nstatic MAX: u32 = 7;\n\nstatic MIN: u32 = 6;\n",
                "const SUM: u32 = 9;\n\nconst COUNT: u32 = 8;\n\nstatic MAX: u32 = 7;\n\nstatic MIN: u32 = 6;\n",
            ),
            // The blank line `separate-item-groups` writes below the statics counts as written, so the constants below gather.
            (
                "static MAX: u32 = 7;\nstatic MIN: u32 = 6;\nconst A: u32 = 1;\n\nconst B: u32 = 2;\n\nconst C: u32 = 3;\n\nconst D: u32 = 4;\n",
                "static MAX: u32 = 7;\nstatic MIN: u32 = 6;\n\nconst A: u32 = 1;\nconst B: u32 = 2;\nconst C: u32 = 3;\nconst D: u32 = 4;\n",
            ),
            // `separate-visibility-groups` parts the public constants from the private ones.
            (
                "pub const A: u32 = 1;\n\npub const B: u32 = 2;\n\nconst C: u32 = 3;\n\nconst D: u32 = 4;\n",
                "pub const A: u32 = 1;\n\npub const B: u32 = 2;\n\nconst C: u32 = 3;\n\nconst D: u32 = 4;\n",
            ),
            // The imports keep the blank line `separate-import-section` asks for below them.
            (
                "use std::fmt;\n\nconst A: u32 = 1;\n\nconst B: u32 = 2;\n\nconst C: u32 = 3;\n\nconst D: u32 = 4;\n",
                "use std::fmt;\n\nconst A: u32 = 1;\nconst B: u32 = 2;\nconst C: u32 = 3;\nconst D: u32 = 4;\n",
            ),
            // `separate-multi-line-fields-and-variants` sets the multi-line variant apart, and the four above it gather.
            (
                "enum Step {\n    Read,\n\n    Parse,\n\n    Check,\n\n    Write,\n    Done {\n        code: u8,\n    },\n}\n",
                "enum Step {\n    Read,\n    Parse,\n    Check,\n    Write,\n\n    Done {\n        code: u8,\n    },\n}\n",
            ),
        ],
    );
}

#[test]
fn a_loose_run_of_members_inside_a_region_gathers_and_its_markers_keep_their_blank_lines() {
    assert_settles(
        &["gather-loose-members"],
        &[(
            "impl Limits {\n    // #region Limits\n    const A: u32 = 1;\n\n    const B: u32 = 2;\n\n    const C: u32 = 3;\n\n    const D: u32 = 4;\n    // #endregion\n}\n",
            "impl Limits {\n    // #region Limits\n\n    const A: u32 = 1;\n    const B: u32 = 2;\n    const C: u32 = 3;\n    const D: u32 = 4;\n\n    // #endregion Limits\n}\n",
        )],
    );
}

#[test]
fn a_pair_stays_together_where_a_separating_rule_would_part_it() {
    assert_settles(
        &["keep-two-units-together"],
        &[
            // `separate-guard-clauses` leaves the gap below a guard to the pair, blank or tight.
            (
                "fn f(x: Option<u8>) -> u8 {\n    let Some(y) = x else { return 0 };\n\n    y + 1\n}\n",
                "fn f(x: Option<u8>) -> u8 {\n    let Some(y) = x else { return 0 };\n    y + 1\n}\n",
            ),
            (
                "fn f(x: Option<u8>) -> u8 {\n    let Some(y) = x else { return 0 };\n    y + 1\n}\n",
                "fn f(x: Option<u8>) -> u8 {\n    let Some(y) = x else { return 0 };\n    y + 1\n}\n",
            ),
            // A jump below a single line asks for nothing, so the pair joins.
            (
                "fn f() -> u8 {\n    let a = one();\n\n    return a;\n}\n",
                "fn f() -> u8 {\n    let a = one();\n    return a;\n}\n",
            ),
            // Where a comment silences the pair rule, `separate-guard-clauses` takes the gap.
            (
                "fn f(x: Option<u8>) -> u8 {\n    let Some(y) = x else { return 0 };\n    y + 1 // stanza: ignore keep-two-units-together\n}\n",
                "fn f(x: Option<u8>) -> u8 {\n    let Some(y) = x else { return 0 };\n\n    y + 1 // stanza: ignore keep-two-units-together\n}\n",
            ),
            // A region makes the body no pair, so its markers keep their blank lines and the two calls keep theirs.
            (
                "fn f() {\n    // #region Calls\n    one();\n\n    two();\n    // #endregion\n}\n",
                "fn f() {\n    // #region Calls\n\n    one();\n\n    two();\n\n    // #endregion Calls\n}\n",
            ),
        ],
    );
}

#[test]
fn a_pair_is_no_loose_run_and_a_run_of_three_beside_a_pair_stays() {
    assert_settles(
        &["keep-two-units-together", "gather-loose-statements"],
        &[(
            "fn f() {\n    one();\n\n    two();\n}\n\nfn g() {\n    one();\n\n    two();\n\n    three();\n}\n",
            "fn f() {\n    one();\n    two();\n}\n\nfn g() {\n    one();\n\n    two();\n\n    three();\n}\n",
        )],
    );
}

#[test]
fn an_empty_region_settles_as_the_text_without_it_in_every_order() {
    assert_settles(
        &["remove-empty-regions", "separate-jump-statements"],
        &[
            // The call above the region is no part of the stanza above the jump.
            (
                "fn f() {\n    foo(\n        1,\n    );\n    // #region R\n    // #endregion\n    a();\n    return;\n}\n",
                "fn f() {\n    foo(\n        1,\n    );\n\n    a();\n    return;\n}\n",
            ),
            (
                "fn f() {\n    x();\n\n    // #region R\n    // #endregion\n    a();\n    return;\n}\n",
                "fn f() {\n    x();\n\n    a();\n    return;\n}\n",
            ),
            (
                "fn f() {\n    // #region R\n\n    // #endregion\n    break;\n    return;\n}\n",
                "fn f() {\n    break;\n    return;\n}\n",
            ),
            (
                "fn f() {\n    z.await;\n    // #region R\n    // #endregion\n    return;\n}\n",
                "fn f() {\n    z.await;\n    return;\n}\n",
            ),
        ],
    );
}

#[test]
fn nested_empty_regions_go_in_one_pass_and_an_outer_region_with_a_comment_stays() {
    for (text, settled) in [
        (
            "fn f() {\n    a();\n    // #region A\n    // #region B\n    // #endregion\n    // #endregion\n    b();\n}\n",
            "fn f() {\n    a();\n    b();\n}\n",
        ),
        // An outer region that holds two empty regions goes with them, and one blank line stays where it stood.
        (
            "fn f() {\n    a();\n    a();\n\n    // #region A\n    // #region B\n    // #endregion\n\n    // #region C\n    // #endregion\n    // #endregion\n\n    b();\n}\n",
            "fn f() {\n    a();\n    a();\n\n    b();\n}\n",
        ),
    ] {
        let (text, passes) = fix(text);

        assert_eq!(text, settled);
        assert_eq!(passes, 1);
    }

    // An outer region that holds a comment stays, and is then empty of regions but not of the comment.
    let (text, _) = fix(
        "fn f() {\n    a();\n    // #region A\n    // note\n    // #region B\n    // #endregion\n    // #endregion\n    b();\n}\n",
    );

    assert_eq!(
        text,
        "fn f() {\n    a();\n\n    // #region A\n\n    // note\n    // #endregion A\n\n    b();\n}\n"
    );
}

#[test]
fn a_comment_above_an_empty_region_keeps_its_lines_and_the_blank_line_below() {
    assert_settles(
        &["remove-empty-regions"],
        &[
            // At the top of a body.
            (
                "fn f() {\n    // note\n    // #region E\n    // #endregion\n\n    x = 2;\n}\n",
                "fn f() {\n    // note\n\n    x = 2;\n}\n",
            ),
            // At the top of a file.
            (
                "// note\n// #region E\n// #endregion\n\nfn last() {}\n",
                "// note\n\nfn last() {}\n",
            ),
            // Above two neighboring regions, which go in one deletion.
            (
                "fn f() {\n    // note\n    // #region E\n    // #endregion\n    // #region F\n    // #endregion\n\n    x = 2;\n}\n",
                "fn f() {\n    // note\n\n    x = 2;\n}\n",
            ),
            // Below a blank line.
            (
                "fn f() {\n    a();\n\n    // note\n    // #region E\n    // #endregion\n\n    b();\n}\n",
                "fn f() {\n    a();\n\n    // note\n\n    b();\n}\n",
            ),
            // Directly below a statement.
            (
                "fn f() {\n    a();\n    // note\n    // #region E\n    // #endregion\n\n    b();\n}\n",
                "fn f() {\n    a();\n    // note\n\n    b();\n}\n",
            ),
        ],
    );
}

#[test]
fn an_empty_region_that_ends_the_file_or_a_body_takes_the_blank_lines_beside_it() {
    // The text, the text it settles to, and the removals the check reports.
    for (text, settled, removals) in [
        (
            "fn f() {}\n\n// #region E\n// #endregion\n",
            "fn f() {}\n",
            1,
        ),
        // With no line ending after the last marker, the text keeps none.
        ("fn f() {}\n// #region E\n// #endregion", "fn f() {}", 1),
        (
            "fn f() {}\n\n// #region A\n// #region B\n// #endregion\n// #endregion\n// #region C\n// #endregion",
            "fn f() {}",
            1,
        ),
        // A region set apart from the region that ends the file ends the text too, so neither takes the other's blank lines.
        (
            "fn f() {}\n\n// #region A\n// #endregion\n\n// #region B\n// #endregion\n",
            "fn f() {}\n",
            2,
        ),
        (
            "// #region A\n// #endregion\n\n// #region B\n// #endregion\n",
            "",
            2,
        ),
        (
            "fn f() {}\n\n// #region A\n// #endregion\n\n// #region B\n// #endregion\n\n// #region C\n// #endregion\n",
            "fn f() {}\n",
            3,
        ),
        // The blank lines below the last marker go too, so the file ends with one line ending.
        (
            "fn a() {}\n\n// #region A\n// #endregion A\n\n",
            "fn a() {}\n",
            1,
        ),
        (
            "fn a() {}\n\n// #region A\n// #endregion A\n\n// #region B\n// #endregion B\n\n\n",
            "fn a() {}\n",
            2,
        ),
        // A region that ends a body takes the blank lines above it, and those below it up to the closing brace.
        (
            "fn f() {\n    a();\n\n    // #region A\n    // #endregion\n}\n",
            "fn f() {\n    a();\n}\n",
            1,
        ),
        (
            "fn f() {\n    a();\n\n    // #region A\n    // #endregion\n\n}\n",
            "fn f() {\n    a();\n}\n",
            1,
        ),
        (
            "fn f() {\n    a();\n\n    // #region A\n    // #endregion\n\n    // #region B\n    // #endregion\n}\n",
            "fn f() {\n    a();\n}\n",
            2,
        ),
        (
            "mod m {\n    fn f() {}\n\n    // #region A\n    // #endregion\n\n    // #region B\n    // #endregion\n}\n",
            "mod m {\n    fn f() {}\n}\n",
            2,
        ),
        // Regions that end a body and regions that end the file go in one pass.
        (
            "fn f() {}\n\n// #region A\n// #endregion\n\nfn g() {\n    a();\n\n    // #region B\n    // #endregion\n}\n\n// #region C\n// #endregion\n",
            "fn f() {}\n\nfn g() {\n    a();\n}\n",
            3,
        ),
    ] {
        // Every region here is empty. A hand that deletes the marker lines gets the same text,
        // apart from the blank lines and the line ending that end the file, which no rule judges.
        let by_hand: String = text
            .split_inclusive('\n')
            .filter(|line| !line.contains("// #"))
            .collect();

        assert_eq!(
            fix(&by_hand).0.trim_end_matches('\n'),
            settled.trim_end_matches('\n'),
            "{text:?}"
        );

        let crlf = |text: &str| format!("\u{feff}{}", text.replace('\n', "\r\n"));

        for (text, settled) in [
            (text.to_string(), settled.to_string()),
            (crlf(text), crlf(settled)),
        ] {
            let fixed = fix_text(&text, &ALL_RULES, MAX_PASSES).expect("the file parses");

            assert_eq!(fixed.text, settled, "{text:?}");
            assert_eq!(fixed.passes, 1, "{text:?}");

            let findings = check_text(&text, &ALL_RULES).expect("the file parses");

            assert_eq!(findings.len(), removals, "{text:?}");
            assert!(
                findings
                    .iter()
                    .all(|finding| finding.rule == "remove-empty-regions"),
                "{text:?}"
            );
        }
    }
}

#[test]
fn a_removed_region_takes_the_blank_lines_below_it_above_a_comment_that_silences_the_unit_below() {
    assert_settles(
        &["remove-empty-regions", "collapse-extra-blank-lines"],
        &[
            (
                "fn f() {\n    a();\n\n    // #region A\n    // #endregion\n\n    // stanza: ignore\n    b();\n}\n",
                "fn f() {\n    a();\n\n    // stanza: ignore\n    b();\n}\n",
            ),
            (
                "fn f() {}\n\n// #region A\n// #endregion\n\n// stanza: ignore\n// #region B\n// #endregion\n",
                "fn f() {}\n\n// stanza: ignore\n// #region B\n// #endregion B\n",
            ),
        ],
    );
}

#[test]
fn an_empty_region_above_the_comment_that_ends_a_body_or_the_file_leaves_the_blank_line_above_it() {
    let cases = [
        (
            "fn f() {\n    a();\n\n    // #region A\n    // #endregion\n\n    // TODO: more\n}\n",
            "fn f() {\n    a();\n\n    // TODO: more\n}\n",
        ),
        (
            "fn f() {\n    a();\n\n    // #region A\n    // #endregion\n    // TODO: more\n}\n",
            "fn f() {\n    a();\n\n    // TODO: more\n}\n",
        ),
        (
            "fn f() {\n    a();\n\n    // #region A\n    // #endregion\n\n    /* end */\n}\n",
            "fn f() {\n    a();\n\n    /* end */\n}\n",
        ),
        (
            "mod m {\n    fn a() {}\n\n    // #region A\n    // #endregion\n\n    // TODO: more\n}\n",
            "mod m {\n    fn a() {}\n\n    // TODO: more\n}\n",
        ),
        (
            "fn f() {\n    a();\n\n    // #region A\n    // #endregion\n\n    // #region B\n    // #endregion\n\n    // TODO: more\n}\n",
            "fn f() {\n    a();\n\n    // TODO: more\n}\n",
        ),
        (
            "fn f() {\n    a();\n\n    // #region A\n    // #endregion\n\n    // c\n\n    // #region B\n    // #endregion\n\n    // TODO: more\n}\n",
            "fn f() {\n    a();\n\n    // c\n\n    // TODO: more\n}\n",
        ),
        (
            "fn f() {\n    a();\n\n    // #region A\n    // #endregion\n\n    // TODO: more\n}",
            "fn f() {\n    a();\n\n    // TODO: more\n}",
        ),
        (
            "fn f() {\n    // #region A\n    // #endregion\n\n    // TODO\n}\n",
            "fn f() {\n    // TODO\n}\n",
        ),
        (
            "fn a() {}\n\n// #region A\n// #endregion\n\n// end of file\n",
            "fn a() {}\n\n// end of file\n",
        ),
        (
            "fn a() {}\n\n// #region A\n// #endregion\n// end of file\n",
            "fn a() {}\n\n// end of file\n",
        ),
        // Runs on both sides go in the same pass, down to the one blank line a hand's text collapses to.
        (
            "fn a() {}\n\n\n// #region A\n// #endregion\n\n\n// end\n",
            "fn a() {}\n\n// end\n",
        ),
        (
            "fn f() {\n    a();\n\n\n    // #region A\n    // #endregion\n\n\n    // end\n}\n",
            "fn f() {\n    a();\n\n    // end\n}\n",
        ),
        (
            "fn f() {\n    // m\n\n\n    // #region E\n    // #endregion\n\n    //! inner\n}\n",
            "fn f() {\n    // m\n\n    //! inner\n}\n",
        ),
    ];
    // A hand that deletes the markers keeps the two blank lines above a comment that silences the rule that would collapse them.
    let silenced = [(
        "fn f() {\n    a();\n\n    // #region A\n    // #endregion\n\n    // stanza: ignore\n}\n",
        "fn f() {\n    a();\n\n    // stanza: ignore\n}\n",
    )];

    assert_settles(
        &["remove-empty-regions", "collapse-extra-blank-lines"],
        &[cases.as_slice(), &silenced].concat(),
    );

    let crlf = |text: &str| format!("\u{feff}{}", text.replace('\n', "\r\n"));

    for (text, settled) in cases.iter().chain(&silenced) {
        for (text, settled) in [
            (text.to_string(), settled.to_string()),
            (crlf(text), crlf(settled)),
        ] {
            assert_eq!(fix(&text), (settled, 1), "{text:?}");
        }
    }

    // A hand that deletes the marker lines gets the same text.
    for (text, settled) in cases {
        let by_hand: String = text
            .split_inclusive('\n')
            .filter(|line| !line.contains("// #"))
            .collect();

        assert_eq!(fix(&by_hand).0, settled, "{text:?}");
    }
}

#[test]
fn a_body_that_holds_only_comments_loses_the_blank_lines_beside_its_braces_in_every_order() {
    let cases = [
        (
            "fn f() {\n\n    // TODO\n\n}\n",
            "fn f() {\n    // TODO\n}\n",
        ),
        ("mod m {\n\n\n    // a\n}\n", "mod m {\n    // a\n}\n"),
        // The blank lines between the comments, and inside a block comment, stay.
        (
            "fn f() {\n\n    // a\n\n    // b\n\n}\n",
            "fn f() {\n    // a\n\n    // b\n}\n",
        ),
        (
            "impl S {\n\n    /* a\n\n    b */\n\n}\n",
            "impl S {\n    /* a\n\n    b */\n}\n",
        ),
        // A comment after the opening brace, and an empty body, keep the body as written.
        (
            "fn f() { // a\n\n    // b\n}\n",
            "fn f() { // a\n\n    // b\n}\n",
        ),
        ("fn f() {\n\n}\n", "fn f() {\n\n}\n"),
    ];

    assert_settles(
        &["remove-block-padding", "collapse-extra-blank-lines"],
        &cases,
    );

    let crlf = |text: &str| format!("\u{feff}{}", text.replace('\n', "\r\n"));

    for (text, settled) in cases {
        for (text, settled) in [
            (text.to_string(), settled.to_string()),
            (crlf(text), crlf(settled)),
        ] {
            let passes = usize::from(text != settled);

            assert_eq!(fix(&text), (settled, passes), "{text:?}");
        }
    }
}

#[test]
fn the_run_between_the_last_item_and_the_comments_that_end_a_file_collapses_in_every_order() {
    let cases = [
        (
            "fn a() {}\n\n\n// end of file\n",
            "fn a() {}\n\n// end of file\n",
        ),
        (
            "fn a() {} // a\n\n\n// end\n\n\n\n// more\n",
            "fn a() {} // a\n\n// end\n\n// more\n",
        ),
        // The blank lines inside a block comment and below the last comment stay.
        (
            "fn a() {}\n\n\n/* x\n\n\n y */\n\n\n",
            "fn a() {}\n\n/* x\n\n\n y */\n\n\n",
        ),
        // A comment that silences the rule keeps the run above it.
        (
            "fn a() {}\n\n\n// stanza: ignore\n",
            "fn a() {}\n\n\n// stanza: ignore\n",
        ),
    ];

    assert_settles(
        &["collapse-extra-blank-lines", "remove-block-padding"],
        &cases,
    );

    let crlf = |text: &str| format!("\u{feff}{}", text.replace('\n', "\r\n"));

    for (text, settled) in cases {
        for (text, settled) in [
            (text.to_string(), settled.to_string()),
            (crlf(text), crlf(settled)),
        ] {
            let passes = usize::from(text != settled);

            assert_eq!(fix(&text), (settled, passes), "{text:?}");
        }
    }
}

#[test]
fn the_run_between_comments_that_stand_beside_no_unit_collapses_in_every_order() {
    let cases = [
        // Between the comments of a body that holds only comments, and of a file with no item.
        (
            "fn f() {\n    // a\n\n\n    // b\n}\n",
            "fn f() {\n    // a\n\n    // b\n}\n",
        ),
        (
            "fn f() {\n\n    // a\n\n\n\n    // b\n\n}\n",
            "fn f() {\n    // a\n\n    // b\n}\n",
        ),
        ("// a\n\n\n// b\n", "// a\n\n// b\n"),
        ("//! Header.\n\n\n// b\n", "//! Header.\n\n// b\n"),
        // Above the first item of a file with no header.
        ("// a\n\n\n// b\nfn x() {}\n", "// a\n\n// b\nfn x() {}\n"),
        (
            "// a\n\n\n// b\n\n\nfn x() {}\n",
            "// a\n\n// b\n\nfn x() {}\n",
        ),
        // The blank lines inside a block comment stay, and so does a run above a comment that silences the rule.
        (
            "fn f() {\n    // a\n\n\n    /* b\n\n\n    */\n}\n",
            "fn f() {\n    // a\n\n    /* b\n\n\n    */\n}\n",
        ),
        (
            "// a\n\n\n// stanza: ignore\nfn x() {}\n",
            "// a\n\n\n// stanza: ignore\nfn x() {}\n",
        ),
    ];

    assert_settles(
        &["collapse-extra-blank-lines", "remove-block-padding"],
        &cases,
    );

    // An empty region between such comments goes as a hand would delete it, and the fix of the hand's text agrees.
    let regions = [
        (
            "fn f() {\n    // a\n\n    // #region A\n    // #endregion\n\n    // b\n}\n",
            "fn f() {\n    // a\n\n\n    // b\n}\n",
        ),
        (
            "// a\n\n// #region A\n// #endregion\n\n// b\n",
            "// a\n\n\n// b\n",
        ),
        (
            "// a\n\n\n// #region A\n// #endregion\n\n\nfn x() {}\n",
            "// a\n\n\n\n\nfn x() {}\n",
        ),
    ];

    for (text, by_hand) in regions {
        assert_eq!(fix(text).0, fix(by_hand).0, "{text:?}");
    }

    let crlf = |text: &str| format!("\u{feff}{}", text.replace('\n', "\r\n"));

    for (text, settled) in cases {
        for (text, settled) in [
            (text.to_string(), settled.to_string()),
            (crlf(text), crlf(settled)),
        ] {
            let passes = usize::from(text != settled);

            assert_eq!(fix(&text), (settled, passes), "{text:?}");
        }
    }
}

// Fixes a text with every rule in an order and returns the text and the passes.
fn fix_in(text: &str, rules: &[stanza_rust::Rule]) -> (String, usize) {
    let fixed = fix_text(text, rules, MAX_PASSES).expect("the text parses");

    assert!(fixed.settled, "the fix settles");

    (fixed.text, fixed.passes)
}

#[test]
fn the_blank_lines_below_a_doc_comment_at_the_top_of_a_file_go_in_one_pass_in_every_order() {
    let cases = [
        ("/// doc\n\n\nfn x() {}\n", "/// doc\nfn x() {}\n"),
        (
            "/// a\n\n\n#[cfg(x)]\nfn x() {}\n",
            "/// a\n#[cfg(x)]\nfn x() {}\n",
        ),
        (
            "// a\n/// doc\n\n\nfn x() {}\n",
            "// a\n/// doc\nfn x() {}\n",
        ),
        (
            "// a\n/** doc */\n\n\nfn x() {}\n",
            "// a\n/** doc */\nfn x() {}\n",
        ),
        (
            "// a\n\n\n/// doc\n\n\n#[cfg(x)]\nfn x() {}\n",
            "// a\n\n/// doc\n#[cfg(x)]\nfn x() {}\n",
        ),
    ];

    for (text, settled) in cases {
        for (index, rules) in orders(&["keep-doc-comment-with-item"]).iter().enumerate() {
            assert_eq!(
                fix_in(text, rules),
                (settled.to_string(), 1),
                "order {index}: {text}"
            );
        }
    }
}

#[test]
fn the_blank_lines_below_a_doc_comment_between_two_items_go_in_one_pass_in_every_order() {
    let cases = [
        (
            "use a;\n/// d\n\n\nfn x() {}\n",
            "use a;\n\n/// d\nfn x() {}\n",
        ),
        (
            "fn a() {\n    b();\n}\n/// d\n\n\nfn c() {}\n",
            "fn a() {\n    b();\n}\n\n/// d\nfn c() {}\n",
        ),
        (
            "use a;\n// c\n/// d\n\n\nfn x() {}\n",
            "use a;\n\n// c\n/// d\nfn x() {}\n",
        ),
        (
            "fn y() {}\n// a\n/// doc\n\n\nfn x() {}\n",
            "fn y() {}\n\n// a\n/// doc\nfn x() {}\n",
        ),
    ];

    for (text, settled) in cases {
        for (index, rules) in orders(&["keep-doc-comment-with-item", "collapse-extra-blank-lines"])
            .iter()
            .enumerate()
        {
            assert_eq!(
                fix_in(text, rules),
                (settled.to_string(), 1),
                "order {index}: {text}"
            );
        }
    }
}

#[test]
fn a_comment_that_silences_the_collapse_anywhere_below_a_removed_region_keeps_the_run_above_it() {
    let cases = [
        (
            "fn a() {}\n\n\n// #region A\n// #endregion\n\n\n// x\n// stanza: ignore collapse-extra-blank-lines\n",
            "fn a() {}\n\n\n// x\n// stanza: ignore collapse-extra-blank-lines\n",
        ),
        (
            "fn a() {}\n\n\n// #region A\n// #endregion\n\n\n/* x */\n// stanza: ignore collapse-extra-blank-lines\n",
            "fn a() {}\n\n\n/* x */\n// stanza: ignore collapse-extra-blank-lines\n",
        ),
        (
            "fn f() {\n    a();\n\n\n    // #region A\n    // #endregion\n\n\n    // x\n    // stanza: ignore collapse-extra-blank-lines\n}\n",
            "fn f() {\n    a();\n\n\n    // x\n    // stanza: ignore collapse-extra-blank-lines\n}\n",
        ),
        // In a body of comments alone, the run below the brace reads the comment past the region as well.
        (
            "fn f() {\n    // a\n\n\n    // #region A\n    // #endregion\n\n\n    // x\n    // stanza: ignore collapse-extra-blank-lines\n}\n",
            "fn f() {\n    // a\n\n\n    // x\n    // stanza: ignore collapse-extra-blank-lines\n}\n",
        ),
    ];

    for (text, settled) in cases {
        for (index, rules) in orders(&["remove-empty-regions", "collapse-extra-blank-lines"])
            .iter()
            .enumerate()
        {
            assert_eq!(
                fix_in(text, rules),
                (settled.to_string(), 1),
                "order {index}: {text}"
            );
        }
    }
}

#[test]
fn a_blank_line_above_a_closing_region_marker_separates_the_gap_below_it() {
    assert_settles(
        &[
            "separate-multi-line-match-arms",
            "separate-multi-line-constructs",
        ],
        &[
            (
                "fn f(x: u8) {\n    match x {\n        // #region A\n        1 => {\n            a();\n        }\n\n        // #endregion\n        2 => b(),\n    }\n}\n",
                "fn f(x: u8) {\n    match x {\n        // #region A\n        1 => {\n            a();\n        }\n\n        // #endregion\n        2 => b(),\n    }\n}\n",
            ),
            (
                "fn f(x: u8) {\n    match x {\n        // #region A\n        1 => {\n            a();\n        }\n        // #endregion\n\n        2 => b(),\n    }\n}\n",
                "fn f(x: u8) {\n    match x {\n        // #region A\n        1 => {\n            a();\n        }\n        // #endregion\n\n        2 => b(),\n    }\n}\n",
            ),
            (
                "fn f() {\n    loop {\n        a();\n    }\n\n    // #endregion\n    b();\n}\n",
                "fn f() {\n    loop {\n        a();\n    }\n\n    // #endregion\n    b();\n}\n",
            ),
        ],
    );
}

#[test]
fn an_unpaired_closing_marker_is_a_plain_comment() {
    // The marker leads the comment below it, as any comment does, so no blank line goes between them.
    assert_settles(
        &["separate-commented-siblings"],
        &[(
            "fn f() {\n    a();\n    // #endregion\n    // note\n    b();\n}\n",
            "fn f() {\n    a();\n    // #endregion\n    // note\n    b();\n}\n",
        )],
    );
}
