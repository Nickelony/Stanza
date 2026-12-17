//! `separate-multi-line-arguments`: separates an argument of a call that spans several lines from the arguments beside it.
//!
//! The rule is opt-in, because StyLua removes every blank line between arguments and lays the call out anew,
//! so `stylua --check` reports a line this rule writes, and no level turns the rule on.

use stanza_core::model::ContainerKind;

use super::{ClaimContext, Role, Rule, RuleLevel};

fn claim(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Arguments
        && (context.previous().is_multi_line() || context.following().is_multi_line())
}

pub const RULE: Rule = Rule {
    name: "separate-multi-line-arguments",
    message: "Add a blank line between this multi-line argument and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::OptIn,
    claim,
};
