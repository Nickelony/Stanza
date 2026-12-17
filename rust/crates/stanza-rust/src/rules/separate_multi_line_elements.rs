//! `separate-multi-line-elements`: separates an element of a list that spans several lines from the elements beside it:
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
    ) && (context.previous().is_multi_line() || context.following().is_multi_line())
}

pub const RULE: Rule = Rule {
    name: "separate-multi-line-elements",
    message: "Add a blank line between this multi-line element and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim,
};
