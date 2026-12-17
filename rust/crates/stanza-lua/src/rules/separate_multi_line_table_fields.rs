//! `separate-multi-line-table-fields`: separates a field of a table constructor that spans several lines from the fields beside it.

use stanza_core::model::ContainerKind;

use super::{ClaimContext, Role, Rule, RuleLevel};

fn claim(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Elements
        && (context.previous().is_multi_line() || context.following().is_multi_line())
}

pub const RULE: Rule = Rule {
    name: "separate-multi-line-table-fields",
    message: "Add a blank line between this multi-line field and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim,
};
