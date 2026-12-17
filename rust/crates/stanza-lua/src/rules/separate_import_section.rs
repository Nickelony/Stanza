//! `separate-import-section`: separates the `require` statements that open a file from the first statement below them.

use stanza_core::model::UnitKind;

use super::{ClaimContext, Role, Rule, RuleLevel, or_above_kept_group};

// The gap is the one below the row of imports that opens the container. The reader reads an import only at the top level of a file.
fn claim(context: &ClaimContext) -> bool {
    if !context.container.kind.holds_siblings() {
        return false;
    }

    let units = &context.model.units[context.container.units.clone()];

    context.following().kind != UnitKind::Import
        && units[..=context.offset]
            .iter()
            .all(|unit| unit.kind == UnitKind::Import)
}

pub const RULE: Rule = Rule {
    name: "separate-import-section",
    message: "Add a blank line between the imports and the code below them.",
    role: Role::Separate,
    level: RuleLevel::Recommended,
    claim: |context| or_above_kept_group(context, claim),
};
