//! `keep-multi-line-match-arms-together`: removes the blank lines between two match arms when either spans several lines.

use super::{ClaimContext, Role, Rule, RuleLevel};
use stanza_core::model::ContainerKind;

// The tight half of `separate-multi-line-match-arms`. The claim holds whether or not the gap is blank,
// so that rule writes no line where this one is on.
fn claim(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Arms
        && (context.previous().is_multi_line() || context.following().is_multi_line())
}

pub const RULE: Rule = Rule {
    name: "keep-multi-line-match-arms-together",
    message: "Remove the blank lines between these match arms.",
    role: Role::Keep,
    level: RuleLevel::OptIn,
    claim,
};
