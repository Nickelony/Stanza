//! `keep-single-line-elements-together`: removes the blank lines between two single-line elements of a list:
//! the fields of a struct literal, the elements of an array, the arguments of a call and the parameters of a function.

use super::{ClaimContext, Role, Rule, RuleLevel};
use stanza_core::model::ContainerKind;

fn claim(context: &ClaimContext) -> bool {
    matches!(
        context.container.kind,
        ContainerKind::Fields
            | ContainerKind::Elements
            | ContainerKind::Arguments
            | ContainerKind::Parameters
    ) && !context.previous().is_multi_line()
        && !context.following().is_multi_line()
}

pub const RULE: Rule = Rule {
    name: "keep-single-line-elements-together",
    message: "Remove the blank lines between these single-line elements.",
    role: Role::Keep,
    level: RuleLevel::Stanza,
    claim,
};
