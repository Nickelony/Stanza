//! `keep-accumulator-with-loop`: removes the blank lines between the statements that seed names
//! and the loop below them that builds those names.

use super::{Role, Rule, RuleLevel};
use stanza_core::groups::joins_accumulator as claim;

pub const RULE: Rule = Rule {
    name: "keep-accumulator-with-loop",
    message: "Remove the blank lines between these seeds and the loop that builds them.",
    role: Role::Keep,
    level: RuleLevel::OptIn,
    claim,
};
