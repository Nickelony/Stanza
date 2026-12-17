//! `separate-documented-siblings`: adds a blank line above a doc comment that documents a single-line item.
//! A doc comment that documents nothing is a plain comment, which `separate-commented-siblings` judges.

use super::{ClaimContext, Role, Rule, RuleLevel, facts_at, or_above_kept_group};

use crate::source::is_doc_comment;

// Both neighbors span one line, because the multi-line rule owns the other gaps.
// A run of comments that holds a doc comment travels with its unit, so the line goes above the whole run.
pub fn claim(context: &ClaimContext) -> bool {
    context.container.kind.holds_siblings()
        && !context.previous().is_multi_line()
        && !context.following().is_multi_line()
        && is_documented(context)
}

/// Tells whether the comments that lead the unit below the gap hold a doc comment that documents it.
pub fn is_documented(context: &ClaimContext) -> bool {
    !facts_at(context, context.offset + 1).doc_is_plain
        && context
            .gap()
            .lead_comments
            .iter()
            .any(|comment| is_doc_comment(&comment.text))
}

pub const RULE: Rule = Rule {
    name: "separate-documented-siblings",
    message: "Add a blank line above this doc comment, which documents the unit below it.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
