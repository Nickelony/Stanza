//! `separate-import-section`: separates the `use` declarations that open a body from the first unit below them.

use super::{ClaimContext, Role, Rule, RuleLevel, or_above_kept_group};
use stanza_core::model::UnitKind;

// The gap is the one below the row of imports that opens the container.
fn claim(context: &ClaimContext) -> bool {
    if !context.container.kind.holds_siblings() {
        return false;
    }

    let units = &context.model.units[context.container.units.clone()];

    // The imports of each origin form a run of their own, so the section is read by kind alone.
    context.following().kind != UnitKind::Import
        && units[..=context.offset]
            .iter()
            .all(|unit| unit.kind == UnitKind::Import)
}

pub const RULE: Rule = Rule {
    name: "separate-import-section",
    message: "Add a blank line between the imports and the code below them.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
