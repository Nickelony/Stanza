//! `separate-clause-keywords`: adds a blank line between the last statement of a branch
//! and the `elseif` or `else` that continues the `if` statement.

use stanza_core::model::{ContainerKind, UnitKind};

use super::{ClaimContext, Role, Rule, RuleLevel};
use crate::read::CLAUSE_KEY;

// The reader marks the closing line of a block that `elseif` or `else` closes with `CLAUSE_KEY`.
// `remove-block-padding` judges the same footer gap and is asked first, so while it is on it keeps the gap tight.
fn claim(context: &ClaimContext) -> bool {
    let following = context.following();

    context.container.kind == ContainerKind::Footer
        && following.kind == UnitKind::Delimiter
        && following.key == CLAUSE_KEY
}

pub const RULE: Rule = Rule {
    name: "separate-clause-keywords",
    message: "Add a blank line above this clause keyword.",
    role: Role::Separate,
    level: RuleLevel::OptIn,
    claim,
};
