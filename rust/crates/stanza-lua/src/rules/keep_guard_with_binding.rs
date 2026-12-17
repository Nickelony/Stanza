//! `keep-guard-with-binding`: removes the blank lines between the bindings directly above a chain of guards
//! that bind a name the chain reads, and the first guard of that chain.

use super::{ClaimContext, Role, Rule, RuleLevel};
use stanza_core::model::ContainerKind;

pub use stanza_core::runs::{checked_stanza, guard_below, is_binding, reads_binding};

// The gap lies inside a group: the bindings of a checked stanza and the first guard of its chain, as `ZA0058` reads them.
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
