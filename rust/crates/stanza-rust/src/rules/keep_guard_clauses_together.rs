//! `keep-guard-clauses-together`: removes the blank lines between two neighboring guard clauses.

use super::{ClaimContext, Role, Rule, RuleLevel};
use stanza_core::model::{ContainerKind, UnitKind};

// A guard is what `separate-guard-clauses` reads as one: a `let ... else`, or an `if` with no `else` whose body only leaves the block.
fn claim(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Block
        && context.previous().kind == UnitKind::Guard
        && context.following().kind == UnitKind::Guard
}

pub const RULE: Rule = Rule {
    name: "keep-guard-clauses-together",
    message: "Remove the blank lines between these guard clauses.",
    role: Role::Keep,
    level: RuleLevel::OptIn,
    claim,
};
