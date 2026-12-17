//! `separate-multi-line-fields-and-variants`: separates a field of a `struct` or a variant of an `enum`
//! that spans several lines from its neighbors.
//!
//! It is a rule apart from `separate-multi-line-constructs`, so a team that keeps fields and variants tight turns it off alone.

use super::{ClaimContext, Role, Rule, RuleLevel};
use stanza_core::model::ContainerKind;

fn claim(context: &ClaimContext) -> bool {
    matches!(
        context.container.kind,
        ContainerKind::FieldDeclarations | ContainerKind::Variants
    ) && (context.previous().is_multi_line() || context.following().is_multi_line())
}

pub const RULE: Rule = Rule {
    name: "separate-multi-line-fields-and-variants",
    message: "Add a blank line between this multi-line field or variant and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim,
};
