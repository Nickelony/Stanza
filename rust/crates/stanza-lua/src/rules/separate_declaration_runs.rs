//! `separate-declaration-runs`: sets a run of two or more `local` statements apart from the statements beside it.

use stanza_core::model::{Unit, UnitKind};

use super::{ClaimContext, Role, Rule, RuleLevel, bounds_run, or_above_kept_group};

// A `local` with `<close>` is a kind apart, so a run of each is set apart from the other.
// An import and a `local` that holds a function are kinds of their own, which this rule does not judge.
fn claim(context: &ClaimContext) -> bool {
    bounds_run(context, |unit: &Unit| {
        matches!(unit.kind, UnitKind::Declaration | UnitKind::ToBeClosed)
    })
}

pub const RULE: Rule = Rule {
    name: "separate-declaration-runs",
    message: "Add a blank line between this run of local statements and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
