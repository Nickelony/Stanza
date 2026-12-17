//! `separate-local-function-runs`: sets a run of two or more local functions apart from the statements beside it.

use stanza_core::model::{Unit, UnitKind};

use super::{ClaimContext, Role, Rule, RuleLevel, bounds_run, or_above_kept_group};

// `local function f` and `local f = function` are local functions. `function M.f()` assigns a field, so it stays out.
fn claim(context: &ClaimContext) -> bool {
    bounds_run(context, |unit: &Unit| unit.kind == UnitKind::Function)
}

pub const RULE: Rule = Rule {
    name: "separate-local-function-runs",
    message: "Add a blank line between this run of local functions and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
