//! `gather-loose-members`: removes the blank lines between the items, fields or variants of a loose run
//! that holds more than `MAX_LOOSE_RUN_SIZE` of them.

use super::{ClaimContext, Role, Rule, RuleLevel, in_long_loose_run};
use stanza_core::model::{ContainerKind, Unit, UnitKind};

const NAME: &str = "gather-loose-members";

// An import belongs to the import rules, and a region marker and the line of a brace are no members.
fn joins(unit: &Unit) -> bool {
    !matches!(
        unit.kind,
        UnitKind::Import
            | UnitKind::RegionOpen
            | UnitKind::RegionClose
            | UnitKind::Delimiter
            | UnitKind::DocComment
            | UnitKind::Attribute
    )
}

fn claim(context: &ClaimContext) -> bool {
    matches!(
        context.container.kind,
        ContainerKind::Module
            | ContainerKind::Items
            | ContainerKind::FieldDeclarations
            | ContainerKind::Variants
    ) && in_long_loose_run(context, NAME, joins)
}

pub const RULE: Rule = Rule {
    name: NAME,
    message: "Remove the blank lines inside this run of loose members.",
    role: Role::Gather,
    level: RuleLevel::Stanza,
    claim,
};
