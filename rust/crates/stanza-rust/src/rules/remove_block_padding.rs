//! `remove-block-padding`: removes the blank lines between a brace and the first or last line of its body.

use super::{ClaimContext, Role, Rule, RuleLevel};
use stanza_core::model::ContainerKind;

// The reader builds header and footer containers for every braced body, so the claim only picks the kind.
fn claim(context: &ClaimContext) -> bool {
    matches!(
        context.container.kind,
        ContainerKind::Header | ContainerKind::Footer
    )
}

pub const RULE: Rule = Rule {
    name: "remove-block-padding",
    message: "Remove the blank lines at the start or end of this block.",
    role: Role::Keep,
    level: RuleLevel::Minimal,
    claim,
};
