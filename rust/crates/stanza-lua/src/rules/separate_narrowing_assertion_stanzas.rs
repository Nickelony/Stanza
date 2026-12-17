//! `separate-narrowing-assertion-stanzas`: separates a chain of narrowing assertions and the bindings it checks from the statement above.

use super::{Role, Rule, RuleLevel, or_above_kept_group};
use stanza_core::runs::starts_assertion_stanza;

pub const RULE: Rule = Rule {
    name: "separate-narrowing-assertion-stanzas",
    message: "Add a blank line above this narrowing assertion stanza.",
    role: Role::Separate,
    level: RuleLevel::OptIn,
    claim: |context| or_above_kept_group(context, starts_assertion_stanza),
};
