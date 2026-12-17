//! `keep-member-runs-together`: removes the blank lines inside a run of single-line items, fields or variants
//! that the enabled group rules read as one.

use super::{ClaimContext, Role, Rule, RuleLevel, is_enabled, joins_sections, separator_asks};
use crate::read::ITEM_KIND_BITS;
use stanza_core::model::{ContainerKind, Unit, UnitKind};

// The run an item stands in: its kind and visibility while `separate-visibility-groups` is on, else its kind while
// `separate-item-groups` is on. The fields of a struct and the variants of an enum are one run while
// `separate-multi-line-fields-and-variants` is on. An import is left to the import rules.
fn run(context: &ClaimContext, unit: &Unit) -> Option<u64> {
    if matches!(
        unit.kind,
        UnitKind::Import
            | UnitKind::RegionOpen
            | UnitKind::RegionClose
            | UnitKind::DocComment
            | UnitKind::Attribute
            | UnitKind::Delimiter
    ) {
        return None;
    }

    match context.container.kind {
        ContainerKind::Module | ContainerKind::Items => {
            if is_enabled(context, "separate-visibility-groups") {
                Some(unit.key)
            } else if is_enabled(context, "separate-item-groups") {
                Some(unit.key & ITEM_KIND_BITS)
            } else {
                None
            }
        }
        ContainerKind::FieldDeclarations | ContainerKind::Variants => {
            is_enabled(context, "separate-multi-line-fields-and-variants").then_some(0)
        }
        _ => None,
    }
}

// Two single-line members of one run, with no comment between them and no blank line another rule asks for.
fn links(context: &ClaimContext) -> bool {
    let (previous, following) = (context.previous(), context.following());

    !context.gap().has_comment
        && !previous.is_multi_line()
        && !following.is_multi_line()
        && previous.kind == following.kind
        && run(context, previous).is_some_and(|run| Some(run) == self::run(context, following))
        && !separator_asks(context)
}

fn claim(context: &ClaimContext) -> bool {
    joins_sections(context, links)
}

pub const RULE: Rule = Rule {
    name: "keep-member-runs-together",
    message: "Remove the blank lines inside this run of items.",
    role: Role::Keep,
    level: RuleLevel::OptIn,
    claim,
};
