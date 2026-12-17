//! `separate-receiver-groups`: separates a group of two operations or more on one selected receiver
//! from the statements beside it.

use super::{ClaimContext, Role, Rule, RuleLevel, or_above_kept_group, separate_jump_statements};
use stanza_core::groups::borders_receiver_group;

fn claim(context: &ClaimContext) -> bool {
    borders_receiver_group(context, &separate_jump_statements::RULE)
}

pub const RULE: Rule = Rule {
    name: "separate-receiver-groups",
    message: "Add a blank line beside this group of operations on one receiver.",
    role: Role::Separate,
    level: RuleLevel::OptIn,
    claim: |context| or_above_kept_group(context, claim),
};
