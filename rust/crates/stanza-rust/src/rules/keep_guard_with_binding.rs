//! `keep-guard-with-binding`: removes the blank lines between a statement that binds a name
//! and the guard clause below it that tests that name.

use super::{ClaimContext, Role, Rule, RuleLevel};
use stanza_core::model::ContainerKind;

pub use stanza_core::runs::{checked_stanza, guard_below, is_binding, reads_binding};

// The gap lies inside a group: the bindings of a checked stanza and the first guard of its chain.
fn claim(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Block
        && guard_below(context, context.offset + 1)
            .is_some_and(|first| checked_stanza(context, first).0 <= context.offset)
}

pub const RULE: Rule = Rule {
    name: "keep-guard-with-binding",
    message: "Remove the blank lines between this binding and the guard that tests it.",
    role: Role::Keep,
    level: RuleLevel::OptIn,
    claim,
};
