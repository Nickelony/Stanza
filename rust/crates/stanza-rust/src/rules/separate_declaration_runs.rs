//! `separate-declaration-runs`: sets a run of two or more `let` statements apart from the statements beside it.

use super::{ClaimContext, Role, Rule, RuleLevel, bounds_run, or_above_kept_group};
use stanza_core::model::{Unit, UnitKind};

// A `let` and a `let mut` are kinds apart, so a run of each is set apart from the other.
fn claim(context: &ClaimContext) -> bool {
    bounds_run(context, |unit: &Unit| {
        matches!(
            unit.kind,
            UnitKind::Declaration | UnitKind::MutableDeclaration
        )
    })
}

pub const RULE: Rule = Rule {
    name: "separate-declaration-runs",
    message: "Add a blank line between this run of let statements and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
