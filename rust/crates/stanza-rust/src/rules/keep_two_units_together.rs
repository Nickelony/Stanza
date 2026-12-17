//! `keep-two-units-together`: removes the blank line between the only two units of a body when each spans one line.

use super::{ClaimContext, Role, Rule, RuleLevel};
use stanza_core::model::{ContainerKind, Unit, UnitKind};

// A pair counts statements or members: an import, a region marker and a nested `fn` of a block make the container no pair.
fn counts(unit: &Unit, kind: ContainerKind) -> bool {
    match unit.kind {
        UnitKind::Import
        | UnitKind::RegionOpen
        | UnitKind::RegionClose
        | UnitKind::Delimiter
        | UnitKind::DocComment
        | UnitKind::Attribute => false,
        UnitKind::Function => kind != ContainerKind::Block,
        _ => true,
    }
}

// The claim holds whether or not the gap is blank, so no rule that adds a line takes the gap of a pair while this rule is on.
fn claim(context: &ClaimContext) -> bool {
    let kind = context.container.kind;
    let units = &context.model.units[context.container.units.clone()];

    matches!(
        kind,
        ContainerKind::Block
            | ContainerKind::Module
            | ContainerKind::Items
            | ContainerKind::FieldDeclarations
            | ContainerKind::Variants
    ) && units.len() == 2
        && units
            .iter()
            .all(|unit| counts(unit, kind) && !unit.is_multi_line())
        && !context.gap().has_comment
}

pub const RULE: Rule = Rule {
    name: "keep-two-units-together",
    message: "Remove the blank line between the only two units of this body.",
    role: Role::Keep,
    level: RuleLevel::Stanza,
    claim,
};
