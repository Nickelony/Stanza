//! `keep-initialization-with-calls`: removes the blank lines between a single-line `local` that opens a stanza
//! with the value of a call and the first method call on the name it binds, alone or at the start of a chain of method calls.

use super::{Role, Rule, RuleLevel};
use stanza_core::groups::joins_initialization as claim;

pub const RULE: Rule = Rule {
    name: "keep-initialization-with-calls",
    message: "Remove the blank lines between this initialization and its first call.",
    role: Role::Keep,
    level: RuleLevel::OptIn,
    claim,
};
