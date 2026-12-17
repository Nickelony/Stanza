//! `collapse-extra-blank-lines`: cuts a run of blank lines to one.

use super::{ClaimContext, Role, Rule, RuleLevel};

// The session hands the rule only a gap that holds a run of two or more, so every gap of every container counts:
// between statements, fields and arguments, beside the keywords of a block, and above the comments that end a block or the file.
fn claim(_context: &ClaimContext) -> bool {
    true
}

pub const RULE: Rule = Rule {
    name: "collapse-extra-blank-lines",
    message: "Remove the extra blank lines of this run.",
    role: Role::Collapse,
    level: RuleLevel::Minimal,
    claim,
};
