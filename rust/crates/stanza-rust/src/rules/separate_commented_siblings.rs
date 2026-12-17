//! `separate-commented-siblings`: adds a blank line above a plain comment that leads a single-line statement or item.

use super::separate_documented_siblings::is_documented;
use super::{ClaimContext, Role, Rule, RuleLevel, facts_at, or_above_kept_group};
use crate::regions::is_marker_text;
use crate::source::is_doc_comment;

// A doc comment documents its item and a `stanza:` comment silences a rule, so neither leads a group.
// A doc comment that documents nothing is a plain comment that leads one.
fn is_heading(text: &str, doc_is_plain: bool) -> bool {
    let plain = !text.starts_with("//!")
        && !text.starts_with("/*!")
        && (doc_is_plain || !is_doc_comment(text));

    let body = text.trim_start_matches(['/', '*']).trim_start();

    plain && !body.starts_with("stanza:") && !is_marker_text(text)
}

// Both neighbors span one line, because the multi-line rule owns the other gaps.
// A run of comments that holds a doc comment of the unit below belongs to `separate-documented-siblings`,
// whether or not that rule is on.
pub fn claim(context: &ClaimContext) -> bool {
    let doc_is_plain = facts_at(context, context.offset + 1).doc_is_plain;

    context.container.kind.holds_siblings()
        && !context.previous().is_multi_line()
        && !context.following().is_multi_line()
        && context
            .gap()
            .lead_comments
            .first()
            .is_some_and(|comment| is_heading(&comment.text, doc_is_plain))
        && !is_documented(context)
}

pub const RULE: Rule = Rule {
    name: "separate-commented-siblings",
    message: "Add a blank line above this comment, which leads a group.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
