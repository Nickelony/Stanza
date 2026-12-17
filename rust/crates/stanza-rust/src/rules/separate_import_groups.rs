//! `separate-import-groups`: adds a blank line between two neighboring imports of different origins:
//! `std`, `core` and `alloc`; other crates; and `crate`, `self` and `super`.

use super::{ClaimContext, Role, Rule, RuleLevel, or_above_kept_group};
use stanza_core::model::{ContainerKind, UnitKind};

// The reader keys an import by its origin.
fn claim(context: &ClaimContext) -> bool {
    let (previous, following) = (context.previous(), context.following());

    context.container.kind.holds_siblings()
        && context.container.kind != ContainerKind::Header
        && previous.kind == UnitKind::Import
        && following.kind == UnitKind::Import
        && previous.key != following.key
}

pub const RULE: Rule = Rule {
    name: "separate-import-groups",
    message: "Add a blank line between these imports of different origins.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
