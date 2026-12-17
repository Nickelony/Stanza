//! Direct calls to the shared engine can reuse unit and gap indices across texts and rule tables.

use ra_ap_syntax::{Edition, SourceFile};
use stanza_core::{Rule, Suppressions, find_findings};
use stanza_rust::{ALL_RULES, read::read_model, source::read_source};

fn rule(name: &str) -> Rule {
    ALL_RULES
        .into_iter()
        .find(|rule| rule.name == name)
        .expect("a Rust rule")
}

fn lines(text: &str, rules: &[Rule]) -> Vec<usize> {
    let root = SourceFile::parse(text, Edition::CURRENT).syntax_node();
    let source = read_source(text, &root);
    let model = read_model(&source, &root);

    find_findings(&model, rules, &Suppressions::read(&source))
        .into_iter()
        .map(|finding| finding.line)
        .collect()
}

#[test]
fn checked_stanzas_and_jump_starts_belong_to_one_text() {
    let checks = [rule("separate-checked-stanzas")];
    assert_eq!(lines("fn f() {\na();\nif b { return; }\n}", &checks), [2]);
    assert!(lines("fn f() {\na();\nb();\n}", &checks).is_empty());

    let jumps = [rule("separate-jump-statements")];
    assert_eq!(lines("fn f() {\na();\nb();\nreturn;\n}", &jumps), [3]);
    assert!(lines("fn f() {\na();\n\nb();\nreturn;\n}", &jumps).is_empty());
}

#[test]
fn only_an_enabled_keeper_moves_the_claim_above_the_binding() {
    let text = "fn f() {\nstart();\nlet a = false;\nif a {\nreturn;\n}\n}";
    let separate = rule("separate-multi-line-constructs");
    let keep = rule("keep-guard-with-binding");

    assert_eq!(lines(text, &[separate]), [3]);
    assert_eq!(lines(text, &[separate, keep]), [2]);
    assert_eq!(lines(text, &[separate]), [3]);
}

#[test]
fn a_nested_check_reads_its_own_chain_and_leaves_the_outer_chain_intact() {
    let check = Rule {
        claim: |context| {
            let claim = rule("separate-checked-stanzas").claim;
            if !claim(context) {
                return false;
            }

            assert!(
                lines(
                    "fn f() {\na();\nb();\n}",
                    &[rule("separate-checked-stanzas")]
                )
                .is_empty()
            );
            claim(context)
        },
        ..rule("separate-checked-stanzas")
    };

    assert_eq!(lines("fn f() {\na();\nif b { return; }\n}", &[check]), [2]);
}
