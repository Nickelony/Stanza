//! `keep-doc-comment-with-item`: removes the blank lines between an outer doc comment and the attribute or item below it.

use super::{ClaimContext, Role, Rule, RuleLevel};
use stanza_core::model::{ContainerKind, UnitKind};

fn claim(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Attached
        && context.previous().kind == UnitKind::DocComment
        && context.following().kind != UnitKind::DocComment
}

pub const RULE: Rule = Rule {
    name: "keep-doc-comment-with-item",
    message: "Remove the blank lines between this doc comment and its item.",
    role: Role::Keep,
    level: RuleLevel::Minimal,
    claim,
};
