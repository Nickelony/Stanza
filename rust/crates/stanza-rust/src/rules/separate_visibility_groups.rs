//! `separate-visibility-groups`: separates a run of two or more items of one kind and one visibility
//! from the items beside it.

use super::{ClaimContext, Role, Rule, RuleLevel, between_items, bounds_group};
use stanza_core::model::{Unit, UnitKind};

// The key of an item holds its kind and its visibility, so equal keys make one group. Imports are left to the import rules.
fn claim(context: &ClaimContext) -> bool {
    between_items(context)
        && context.previous().kind != UnitKind::Import
        && context.following().kind != UnitKind::Import
        && bounds_group(context, |a: &Unit, b: &Unit| {
            a.kind == b.kind && a.key == b.key
        })
}

pub const RULE: Rule = Rule {
    name: "separate-visibility-groups",
    message: "Add a blank line between this group of items and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim,
};
