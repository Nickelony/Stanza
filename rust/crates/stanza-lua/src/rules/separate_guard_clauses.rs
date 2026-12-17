//! `separate-guard-clauses`: adds a blank line below the guard clauses that open a block.

use stanza_core::model::{ContainerKind, UnitKind};

use super::{ClaimContext, Role, Rule, RuleLevel, or_above_kept_group};

// The gap is the one below the row of guards that opens the block, so a chain of guards stays together.
fn claim(context: &ClaimContext) -> bool {
    if context.container.kind != ContainerKind::Block {
        return false;
    }

    let first = &context.model.units[context.container.units.start];

    first.kind == UnitKind::Guard && context.offset + 1 == first.run_length
}

pub const RULE: Rule = Rule {
    name: "separate-guard-clauses",
    message: "Add a blank line between the guard clauses and the code below them.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
