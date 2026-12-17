//! Generated bodies and files full of region markers, each fixed with every rule.
//!
//! Each text settles, a second fix keeps it, the order of the rule table does not change the result,
//! a text with CRLF endings and a byte order mark settles as its LF form does,
//! and a text with empty regions settles as the text with those regions deleted by hand does.

use stanza_rust::{ALL_RULES, MAX_PASSES, Rule, check_text, fix_text};

const CASES: u64 = 800;

// A linear congruential generator, so every run sees the same texts.
struct Random(u64);

impl Random {
    fn next(&mut self) -> usize {
        self.0 = self
            .0
            .wrapping_mul(6_364_136_223_846_793_005)
            .wrapping_add(1_442_695_040_888_963_407);

        usize::try_from(self.0 >> 33).expect("the value fits")
    }

    fn pick<'a>(&mut self, pieces: &[&'a str]) -> &'a str {
        pieces[self.next() % pieces.len()]
    }
}

// The empty regions a text may hold. Each is also left out of the text a hand would write.
const EMPTY: &[&str] = &[
    "// #region E\n// #endregion",
    "// #region E\n\n// #endregion",
    "// #region E\n// #region F\n// #endregion\n// #endregion",
    "// #region E\n// #region F\n// #endregion\n// #region G\n\n// #endregion\n// #endregion",
];

const STATEMENTS: &[&str] = &[
    "a();",
    "b();",
    "let x = 1;",
    "let y = 2;",
    "x = 2;",
    "foo(\n    1,\n);",
    "return;",
    "break;",
    "continue;",
    "",
    "",
    "// #region R",
    "// #endregion",
    "// note",
    "// stanza: ignore separate-jump-statements",
    "// stanza: ignore",
    "// stanza: ignore remove-empty-regions",
    "if c { return; }",
    "assert!(x);",
    "#[allow(unused)]\nlet z = 3;",
    "loop {\n    a();\n    b();\n    break;\n}",
    "z.await;",
    "let w = foo(\n    1,\n);",
    "#[allow(unused)]\n// #region R\n// #endregion\nlet z = 3;",
    "if c {\n    a();\n    // #region R\n    // #endregion\n    return;\n}",
];

const ITEMS: &[&str] = &[
    "fn a() {}",
    "struct S;",
    "use a::b;",
    "use c::d;",
    "",
    "",
    "// #region R",
    "// #endregion",
    "// note",
    "/// Doc.\nfn d() {}",
    "#[derive(Debug)]\nstruct T;",
    "// stanza: ignore",
    "pub fn p() {}",
    "fn m() {\n    a();\n}",
    "const C: u8 = 1;",
    "/// Doc.\n// #region R\n// #endregion\nfn d() {}",
];

// A text, and the text with its empty regions deleted by hand when it holds one.
fn generate(random: &mut Random) -> (String, Option<String>) {
    let in_body = !random.next().is_multiple_of(3);
    let count = 2 + random.next() % 9;
    let (pieces, indent) = if in_body {
        (STATEMENTS, "    ")
    } else {
        (ITEMS, "")
    };

    let (mut text, mut by_hand) = (String::new(), String::new());
    let mut has_empty = false;

    if in_body {
        text.push_str("fn f() {\n");
        by_hand.push_str("fn f() {\n");
    }

    for _ in 0..count {
        let empty = random.next().is_multiple_of(4);
        let piece = if empty {
            random.pick(EMPTY)
        } else {
            random.pick(pieces)
        };

        has_empty |= empty;

        for line in piece.split('\n') {
            let line = if line.is_empty() {
                "\n".to_string()
            } else {
                format!("{indent}{line}\n")
            };

            text.push_str(&line);

            if !empty {
                by_hand.push_str(&line);
            }
        }
    }

    let tail = if in_body {
        "    return;\n}\n"
    } else {
        "fn last() {}\n"
    };

    text.push_str(tail);
    by_hand.push_str(tail);

    let comparable = has_empty && !text.contains("stanza:");

    // No text starts with a blank line, which no rule judges.
    let text = text.trim_start_matches('\n').to_string();

    (text, comparable.then_some(by_hand))
}

fn fix(text: &str, rules: &[Rule]) -> String {
    let fixed = fix_text(text, rules, MAX_PASSES).expect("the text parses and keeps its tokens");

    assert!(fixed.settled, "the fix settles:\n{text}");
    assert!(
        check_text(&fixed.text, rules)
            .expect("the fixed text parses")
            .is_empty(),
        "the fixed text is clean:\n{text}"
    );

    fixed.text
}

// The table in its own order, reversed, with the removing rule last, and with the jump rule first.
fn orders() -> Vec<Vec<Rule>> {
    let named = |name: &'static str| move |rule: &&Rule| rule.name == name;
    let not_named = |name: &'static str| move |rule: &&Rule| rule.name != name;

    let moved = |name: &'static str, first: bool| -> Vec<Rule> {
        let chosen = ALL_RULES.iter().filter(named(name));
        let others = ALL_RULES.iter().filter(not_named(name));

        if first {
            chosen.chain(others).copied().collect()
        } else {
            others.chain(chosen).copied().collect()
        }
    };

    vec![
        ALL_RULES.iter().rev().copied().collect(),
        moved("remove-empty-regions", false),
        moved("separate-jump-statements", true),
    ]
}

#[test]
fn generated_texts_with_regions_settle_as_one_text() {
    let mut random = Random(12345);
    let orders = orders();
    let mut compared = 0;

    for _ in 0..CASES {
        let (text, by_hand) = generate(&mut random);

        if check_text(&text, &ALL_RULES).is_err() {
            continue;
        }

        let fixed = fix(&text, &ALL_RULES);

        assert_eq!(
            fix(&fixed, &ALL_RULES),
            fixed,
            "a second fix keeps:\n{text}"
        );

        let crlf = format!("\u{feff}{}", text.replace('\n', "\r\n"));
        let fixed_crlf = fix(&crlf, &ALL_RULES);

        assert_eq!(
            fixed_crlf
                .trim_start_matches('\u{feff}')
                .replace("\r\n", "\n"),
            fixed,
            "CRLF and a byte order mark settle as LF does:\n{text}"
        );

        // A comment that silences a rule speaks for one gap, which another table order may give to another rule.
        if !text.contains("stanza:") {
            for (index, rules) in orders.iter().enumerate() {
                assert_eq!(fix(&text, rules), fixed, "order {index}:\n{text}");
            }
        }

        if let Some(by_hand) = by_hand {
            compared += 1;

            // A region that opens a file may leave the blank lines below it, which no rule judges, where a hand would not.
            assert_eq!(
                fixed.trim_start_matches('\n'),
                fix(&by_hand, &ALL_RULES).trim_start_matches('\n'),
                "an empty region settles as its hand-deleted text:\n{text}"
            );
        }
    }

    assert!(
        compared > CASES / 10,
        "only {compared} texts held an empty region"
    );
}
