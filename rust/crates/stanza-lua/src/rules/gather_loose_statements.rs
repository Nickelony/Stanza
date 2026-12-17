//! `gather-loose-statements`: removes the blank lines between the statements of a loose run
//! that holds more than `MAX_LOOSE_RUN_SIZE` statements.

use stanza_core::model::{ContainerKind, Unit, UnitKind};

use super::{ClaimContext, Role, Rule, RuleLevel, in_long_loose_run};

const NAME: &str = "gather-loose-statements";

// A jump is no part of a run, because gathering the stanza above it can make `separate-jump-statements` ask for the gap.
// An import, a region marker and the comment of a suppression block are no statements.
fn joins(unit: &Unit) -> bool {
    !matches!(
        unit.kind,
        UnitKind::Jump
            | UnitKind::Import
            | UnitKind::RegionOpen
            | UnitKind::RegionClose
            | UnitKind::SuppressionOpen
            | UnitKind::SuppressionClose
            | UnitKind::DocComment
    )
}

fn claim(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Block && in_long_loose_run(context, NAME, joins)
}

pub const RULE: Rule = Rule {
    name: NAME,
    message: "Remove the blank lines inside this run of loose statements.",
    role: Role::Gather,
    level: RuleLevel::Stanza,
    claim,
};
