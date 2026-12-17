//! `keep-jump-with-binding`: removes the blank lines between a lone single-line binding
//! and the `return` below it that uses what it binds.

use super::keep_guard_with_binding::{is_binding, reads_binding};
use super::{ClaimContext, Role, Rule, RuleLevel, stands_alone};
use stanza_core::model::{ContainerKind, UnitKind};

// The binding stands alone, so the rule never moves a blank line from one gap to another.
// Only a `return` reads a name, so a `break`, a `continue` or a `goto` never joins.
fn claim(context: &ClaimContext) -> bool {
    let (previous, following) = (context.previous(), context.following());

    context.container.kind == ContainerKind::Block
        && following.kind == UnitKind::Jump
        && is_binding(previous)
        && !previous.is_multi_line()
        && !following.is_multi_line()
        && reads_binding(context)
        && stands_alone(context)
}

pub const RULE: Rule = Rule {
    name: "keep-jump-with-binding",
    message: "Remove the blank lines between this binding and the jump that uses it.",
    role: Role::Keep,
    level: RuleLevel::OptIn,
    claim,
};
