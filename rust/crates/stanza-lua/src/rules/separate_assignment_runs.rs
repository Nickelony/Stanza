//! `separate-assignment-runs`: sets a run of two or more assignments apart from the statements beside it.

use stanza_core::model::{Unit, UnitKind};

use super::{ClaimContext, Role, Rule, RuleLevel, bounds_run, or_above_kept_group};

fn claim(context: &ClaimContext) -> bool {
    bounds_run(context, |unit: &Unit| unit.kind == UnitKind::Assignment)
}

pub const RULE: Rule = Rule {
    name: "separate-assignment-runs",
    message: "Add a blank line between this run of assignments and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
