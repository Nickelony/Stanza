//! `separate-documented-fields-and-variants`: adds a blank line above a doc comment that documents a single-line field or variant.
//!
//! `separate-documented-siblings` judges items, and this rule the fields of a `struct` or a `union`
//! and the variants of an `enum`, so a team that keeps those tight turns it off alone.

use super::{ClaimContext, Role, Rule, RuleLevel};
use crate::source::is_doc_comment;
use stanza_core::model::ContainerKind;

// Both neighbors span one line, because `separate-multi-line-fields-and-variants` owns the other gaps.
// A doc comment makes no field multi-line, and a run of comments that holds one travels with its field, so the line goes above the run.
fn claim(context: &ClaimContext) -> bool {
    matches!(
        context.container.kind,
        ContainerKind::FieldDeclarations | ContainerKind::Variants
    ) && !context.previous().is_multi_line()
        && !context.following().is_multi_line()
        && context
            .gap()
            .lead_comments
            .iter()
            .any(|comment| is_doc_comment(&comment.text))
}

pub const RULE: Rule = Rule {
    name: "separate-documented-fields-and-variants",
    message: "Add a blank line above this doc comment, which documents the field or variant below it.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim,
};
