//! `keep-two-units-together`: removes the blank line between the only two statements of a block when each spans one line.

use stanza_core::model::{ContainerKind, Unit, UnitKind};

use super::{ClaimContext, Role, Rule, RuleLevel};

// A pair counts statements: an import, a region marker, the comment of a suppression block and a local function make the block no pair.
fn counts(unit: &Unit) -> bool {
    !matches!(
        unit.kind,
        UnitKind::Import
            | UnitKind::RegionOpen
            | UnitKind::RegionClose
            | UnitKind::SuppressionOpen
            | UnitKind::SuppressionClose
            | UnitKind::DocComment
            | UnitKind::Function
    )
}

// The claim holds whether or not the gap is blank, so no rule that adds a line takes the gap of a pair while this rule is on.
fn claim(context: &ClaimContext) -> bool {
    let units = &context.model.units[context.container.units.clone()];

    context.container.kind == ContainerKind::Block
        && units.len() == 2
        && units
            .iter()
            .all(|unit| counts(unit) && !unit.is_multi_line())
        && !context.gap().has_comment
}

pub const RULE: Rule = Rule {
    name: "keep-two-units-together",
    message: "Remove the blank line between the only two statements of this block.",
    role: Role::Keep,
    level: RuleLevel::Stanza,
    claim,
};
