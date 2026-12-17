//! The rules that keep a group of statements together read the facts each language supplies.

use crate::model::ContainerKind;
use crate::rules::{ClaimContext, Rule};
use crate::runs::{facts_at, joins_sections, rule_asks, shares_line, stands_alone};

// A seed is a single-line binding of one name to a value that reads no variable, such as `let mut total = 0;`.
fn seed<'a>(context: &ClaimContext<'a>, offset: usize) -> Option<&'a String> {
    let unit = &context.model.units[context.container.units.start + offset];

    facts_at(context, offset)
        .seeds
        .as_ref()
        .filter(|_| !unit.is_multi_line())
}

/// The unit above the gap starts a run of seeds that ends directly above a loop, and the loop builds every seed of the run.
/// A comment in a gap ends the run.
#[must_use]
pub fn joins_accumulator(context: &ClaimContext) -> bool {
    if context.container.kind != ContainerKind::Block {
        return false;
    }

    let units = context.container.units.len();
    let gaps = &context.model.gaps[context.container.gaps.clone()];
    let mut seeds = Vec::new();
    let mut offset = context.offset;

    while let Some(name) = seed(context, offset) {
        seeds.push(name);

        if offset + 1 == units || gaps[offset].has_comment {
            return false;
        }

        offset += 1;
    }

    if seeds.is_empty() {
        return false;
    }

    let builds = &facts_at(context, offset).builds;

    seeds.iter().all(|name| builds.contains(name))
}

/// The first call must use the name bound by a call that opens a stanza.
#[must_use]
pub fn joins_initialization(context: &ClaimContext) -> bool {
    if context.container.kind != ContainerKind::Block
        || context.previous().is_multi_line()
        || context.following().is_multi_line()
    {
        return false;
    }

    let initialization = facts_at(context, context.offset);
    let call = facts_at(context, context.offset + 1);

    initialization.value_is_call
        && initialization.initialized_local_name.is_some()
        && call.calls_on == initialization.initialized_local_name
        && stands_alone(context)
}

/// Tells whether a gap lies inside a receiver group: two single-line operations on one receiver that `receiver-roots` selects,
/// on lines of their own, with no comment between them. A statement that shares its line has no receiver, as in C#.
#[must_use]
fn links(context: &ClaimContext) -> bool {
    let gap = context.gap();
    let receiver = facts_at(context, context.offset).receiver;
    let units = &context.model.units[context.container.units.clone()];

    !gap.has_comment
        && !gap.is_joined
        && !shares_line(units, context.offset)
        && !shares_line(units, context.offset + 1)
        && !context.previous().is_multi_line()
        && !context.following().is_multi_line()
        && receiver.is_some()
        && receiver == facts_at(context, context.offset + 1).receiver
}

/// The receiver group takes precedence over runs of assignments and calls.
#[must_use]
pub fn joins_receiver_group(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Block && joins_sections(context, links)
}

/// Two or more operations on one selected receiver form a group if each stands alone on its line and no comment separates them.
/// As in C#'s `ZA0010`, a blank line separates the group from each neighbor and goes above any intervening comment.
#[must_use]
pub fn borders_receiver_group(context: &ClaimContext, jump: &Rule) -> bool {
    if context.container.kind != ContainerKind::Block {
        return false;
    }

    let gap = context.gap();

    // The gap above a jump is left to `separate-jump-statements` where that rule is on and asks for it, as C# leaves it to ZA0013.
    if gap.is_joined || links(context) || rule_asks(context, jump.name, &jump.claim) {
        return false;
    }

    let gaps = context.container.gaps.len();
    let above_is_group = context.offset > 0 && links(&context.at(context.offset - 1));
    let below_is_group = context.offset + 1 < gaps && links(&context.at(context.offset + 1));

    above_is_group || below_is_group
}
