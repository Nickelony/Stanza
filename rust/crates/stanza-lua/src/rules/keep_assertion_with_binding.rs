//! `keep-assertion-with-binding`: removes the blank lines between the bindings of a checked stanza
//! and the single-line assertion that narrows a name they bind and leads the stanza's chain.

use super::keep_guard_with_binding::checked_stanza;
use super::{ClaimContext, Role, Rule, RuleLevel};
use stanza_core::model::{ContainerKind, UnitKind};
use stanza_core::runs::{asserts_only, check_below};

// An assertion narrows a name when it is `assert(x)`, `assert(x ~= nil)`, `assert(nil ~= x)` or `assert(type(x) == "string")`,
// with a message or not: the facts of an assertion read that name and no other, and those of one that checks a value read nothing.
// The gap lies among the bindings of a checked stanza or below the last of them, and the stanza goes to this rule as C#'s
// `ReadConnectedBindingGaps` gives it to `ZA0060`: its checks are all assertions, or its first check is one that leads no assert phase.
fn claim(context: &ClaimContext) -> bool {
    let units = &context.model.units[context.container.units.clone()];

    context.container.kind == ContainerKind::Block
        && check_below(context, context.offset + 1).is_some_and(|first| {
            units[first].kind == UnitKind::Assertion
                && checked_stanza(context, first).0 <= context.offset
                && (asserts_only(context, first) || leads_no_phase(context, first))
        })
}

// Tells whether the assertion at an offset of the container has no assertion directly below it, a blank line between them or not,
// as `ZA0060` reads it. A comment between the two parts them.
fn leads_no_phase(context: &ClaimContext, offset: usize) -> bool {
    let units = &context.model.units[context.container.units.clone()];
    let gaps = &context.model.gaps[context.container.gaps.clone()];

    offset + 1 == units.len()
        || gaps[offset].has_comment
        || units[offset + 1].kind != UnitKind::Assertion
}

pub const RULE: Rule = Rule {
    name: "keep-assertion-with-binding",
    message: "Remove the blank lines between this binding and the assertion that narrows it.",
    role: Role::Keep,
    level: RuleLevel::OptIn,
    claim,
};
