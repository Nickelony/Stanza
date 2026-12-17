//! `keep-single-line-match-arms-together`: removes the blank lines between two match arms that each fit on one line.

use super::{ClaimContext, Role, Rule, RuleLevel};
use stanza_core::model::ContainerKind;

fn claim(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Arms
        && !context.previous().is_multi_line()
        && !context.following().is_multi_line()
}

pub const RULE: Rule = Rule {
    name: "keep-single-line-match-arms-together",
    message: "Remove the blank lines between these single-line match arms.",
    role: Role::Keep,
    level: RuleLevel::Stanza,
    claim,
};
