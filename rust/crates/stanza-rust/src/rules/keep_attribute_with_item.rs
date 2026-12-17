//! `keep-attribute-with-item`: removes the blank lines below an outer attribute.

use super::{ClaimContext, Role, Rule, RuleLevel};
use stanza_core::model::{ContainerKind, UnitKind};

fn claim(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Attached
        && context.previous().kind == UnitKind::Attribute
}

pub const RULE: Rule = Rule {
    name: "keep-attribute-with-item",
    message: "Remove the blank lines between this attribute and its item.",
    role: Role::Keep,
    level: RuleLevel::Minimal,
    claim,
};
