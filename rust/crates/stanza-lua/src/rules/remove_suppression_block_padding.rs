//! `remove-suppression-block-padding`: removes the blank lines below a paired `-- stylua: ignore start` comment
//! and above its `-- stylua: ignore end` comment.

use stanza_core::model::{ContainerKind, UnitKind};

use super::{ClaimContext, Role, Rule, RuleLevel};

// The reader puts the start comment above the first statement of the block, and the end comment below its last,
// in the attached container of that statement, so the claim reads the kinds.
fn claim(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Attached
        && (context.previous().kind == UnitKind::SuppressionOpen
            || context.following().kind == UnitKind::SuppressionClose)
}

pub const RULE: Rule = Rule {
    name: "remove-suppression-block-padding",
    message: "Remove the blank lines inside this suppression block.",
    role: Role::Keep,
    level: RuleLevel::Stanza,
    claim,
};
