//! `separate-multi-line-constructs`: separates a statement that spans several lines from its neighbors.

use super::{ClaimContext, Role, Rule, RuleLevel, or_above_kept_group};

pub fn claim(context: &ClaimContext) -> bool {
    context.container.kind.holds_siblings()
        && (context.previous().is_multi_line() || context.following().is_multi_line())
}

pub const RULE: Rule = Rule {
    name: "separate-multi-line-constructs",
    message: "Add a blank line between this multi-line construct and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
