//! `separate-file-header`: separates the header of a file from the first statement below it.

use stanza_core::model::ContainerKind;

use super::{ClaimContext, Role, Rule, RuleLevel};

// The reader builds the one header container of a file, so the claim only picks the kind.
fn claim(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::FileHeader
}

pub const RULE: Rule = Rule {
    name: "separate-file-header",
    message: "Add a blank line between the file header and the code below it.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim,
};
