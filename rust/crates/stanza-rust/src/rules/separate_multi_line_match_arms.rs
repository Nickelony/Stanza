//! `separate-multi-line-match-arms`: separates a match arm that spans several lines from the arms beside it.

use super::{ClaimContext, Role, Rule, RuleLevel};
use stanza_core::model::ContainerKind;

fn claim(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Arms
        && (context.previous().is_multi_line() || context.following().is_multi_line())
}

pub const RULE: Rule = Rule {
    name: "separate-multi-line-match-arms",
    message: "Add a blank line between this multi-line match arm and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim,
};
