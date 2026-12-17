//! `separate-multi-line-tail-expressions`: adds a blank line above the expression that ends a block, its value,
//! when it spans several lines.

use super::{ClaimContext, Role, Rule, RuleLevel, or_above_kept_group};
use stanza_core::model::{ContainerKind, UnitKind};

fn claim(context: &ClaimContext) -> bool {
    let following = context.following();

    context.container.kind == ContainerKind::Block
        && following.kind == UnitKind::Tail
        && following.is_multi_line()
}

pub const RULE: Rule = Rule {
    name: "separate-multi-line-tail-expressions",
    message: "Add a blank line above this multi-line value of the block.",
    role: Role::Separate,
    level: RuleLevel::OptIn,
    claim: |context| or_above_kept_group(context, claim),
};
