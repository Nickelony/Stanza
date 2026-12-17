//! `keep-dependent-bindings-together`: removes the blank lines between single-line `let` statements
//! whose values read the name bound directly above.

use super::{ClaimContext, Role, Rule, RuleLevel, facts_at, joins_sections, shares_line};
use stanza_core::model::ContainerKind;

// Two single-line `let` statements of one plain name each, the second reading the first outside its closures and nested functions,
// as C#'s ZA0061 reads a value, with nothing between them.
fn links(context: &ClaimContext) -> bool {
    let gap = context.gap();
    let above = facts_at(context, context.offset);
    let below = facts_at(context, context.offset + 1);
    let units = &context.model.units[context.container.units.clone()];

    // A binding that shares its line with another statement is no binding, as C#'s `FindBinding` reads it.
    !shares_line(units, context.offset)
        && !shares_line(units, context.offset + 1)
        && !gap.has_comment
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
