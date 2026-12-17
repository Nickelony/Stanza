//! `remove-block-padding`: removes the blank lines between the line that opens a block and its first statement,
//! and between its last statement and the line that closes it.

use stanza_core::model::{ContainerKind, UnitKind};

use super::{ClaimContext, Role, Rule, RuleLevel};

// The reader builds header and footer containers for every block with a statement, and a footer container for a block of comments.
// StyLua keeps a blank line above `until`, so the claim leaves it.
fn claim(context: &ClaimContext) -> bool {
    matches!(
        context.container.kind,
        ContainerKind::Header | ContainerKind::Footer
    ) && context.following().kind != UnitKind::Until
}

pub const RULE: Rule = Rule {
    name: "remove-block-padding",
    message: "Remove the blank lines at the start or end of this block.",
    role: Role::Keep,
    level: RuleLevel::Minimal,
    claim,
};
