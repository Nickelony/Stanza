//! `keep-dependent-bindings-together`: removes the blank lines between single-line `local` statements
//! whose values read the name bound directly above.

use super::{ClaimContext, Role, Rule, RuleLevel, facts_at, joins_sections};
use stanza_core::model::ContainerKind;

// Two single-line `local` statements of one name each, the second reading the first, with nothing between them.
// A read inside a nested function does not count, as `ZA0061` reads it.
fn links(context: &ClaimContext) -> bool {
    let gap = context.gap();
    let above = facts_at(context, context.offset);
    let below = facts_at(context, context.offset + 1);

    !gap.has_comment
        && !gap.is_joined
        && !context.previous().is_multi_line()
        && !context.following().is_multi_line()
        && below.initialized_local_name.is_some()
        && above
            .initialized_local_name
            .as_ref()
            .is_some_and(|name| below.direct_reads.contains(name))
}

fn claim(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Block && joins_sections(context, links)
}

pub const RULE: Rule = Rule {
    name: "keep-dependent-bindings-together",
    message: "Remove the blank lines between these bindings, each of which reads the one above.",
    role: Role::Keep,
    level: RuleLevel::OptIn,
    claim,
};
