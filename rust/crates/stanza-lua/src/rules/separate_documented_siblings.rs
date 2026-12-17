//! `separate-documented-siblings`: adds a blank line above a doc comment that documents a single-line statement.

use super::{ClaimContext, Role, Rule, RuleLevel, or_above_kept_group};
use crate::read::is_doc_comment;

// Both neighbors span one line, because the multi-line rule owns the other gaps.
// A run of comments that holds a doc comment travels with its statement, so the line goes above the whole run.
pub fn claim(context: &ClaimContext) -> bool {
    context.container.kind.holds_siblings()
        && !context.previous().is_multi_line()
        && !context.following().is_multi_line()
        && context
            .gap()
            .lead_comments
            .iter()
            .any(|comment| is_doc_comment(&comment.text))
}

pub const RULE: Rule = Rule {
    name: "separate-documented-siblings",
    message: "Add a blank line above this doc comment, which documents the statement below it.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
