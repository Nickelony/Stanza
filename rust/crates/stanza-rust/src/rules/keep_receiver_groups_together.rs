//! `keep-receiver-groups-together`: removes the blank lines inside a group of single-line operations on one selected receiver.

use super::{Role, Rule, RuleLevel};
use stanza_core::groups::joins_receiver_group as claim;

pub const RULE: Rule = Rule {
    name: "keep-receiver-groups-together",
    message: "Remove the blank lines inside this group of operations on one receiver.",
    role: Role::Keep,
    level: RuleLevel::OptIn,
    claim,
};
