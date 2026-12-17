//! `separate-await-runs`: sets a run of two or more `.await` statements apart from the statements beside it.

use super::{ClaimContext, Role, Rule, RuleLevel, bounds_run, or_above_kept_group};
use stanza_core::model::{Unit, UnitKind};

fn claim(context: &ClaimContext) -> bool {
    bounds_run(context, |unit: &Unit| unit.kind == UnitKind::Await)
}

pub const RULE: Rule = Rule {
    name: "separate-await-runs",
    message: "Add a blank line between this run of `.await` statements and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
