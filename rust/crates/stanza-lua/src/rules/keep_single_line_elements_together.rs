//! `keep-single-line-elements-together`: removes the blank lines between two single-line fields of a table constructor,
//! or two single-line arguments of a call.

use stanza_core::model::ContainerKind;

use super::{ClaimContext, Role, Rule, RuleLevel};

fn claim(context: &ClaimContext) -> bool {
    matches!(
        context.container.kind,
        ContainerKind::Elements | ContainerKind::Arguments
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
