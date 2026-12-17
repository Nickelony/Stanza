//! `separate-commented-siblings`: adds a blank line above a plain comment that leads a single-line statement.

use super::{ClaimContext, Role, Rule, RuleLevel, or_above_kept_group};
use crate::read::{is_directive, is_doc_comment};
use crate::regions::is_marker_text;

// A doc comment documents its statement, a region marker belongs to the region rules,
// and a comment that directs a tool speaks for its own place, so none of them leads a group.
fn is_heading(text: &str) -> bool {
    text.starts_with("--") && !is_doc_comment(text) && !is_directive(text) && !is_marker_text(text)
}

// Both neighbors span one line, because the multi-line rule owns the other gaps.
// A run of comments that holds a doc comment belongs to `separate-documented-siblings`, whether or not that rule is on.
pub fn claim(context: &ClaimContext) -> bool {
    let gap = context.gap();

    context.container.kind.holds_siblings()
        && !context.previous().is_multi_line()
        && !context.following().is_multi_line()
        && gap
            .lead_comments
            .first()
            .is_some_and(|comment| is_heading(&comment.text))
        && !gap
            .lead_comments
            .iter()
            .any(|comment| is_doc_comment(&comment.text))
}

pub const RULE: Rule = Rule {
    name: "separate-commented-siblings",
    message: "Add a blank line above this comment, which leads a group.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
