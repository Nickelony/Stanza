//! `separate-item-groups`: sets a run of two or more items of one kind apart from the items beside it.

use super::{ClaimContext, Role, Rule, RuleLevel, between_items, bounds_group};
use crate::read::ITEM_KIND_BITS;
use stanza_core::model::{Unit, UnitKind};

// The imports form one group whatever their origin, and the visibility of an item does not split its group.
fn group(unit: &Unit) -> (UnitKind, u64) {
    match unit.kind {
        UnitKind::Import => (UnitKind::Import, 0),
        kind => (kind, unit.key & ITEM_KIND_BITS),
    }
}

// The reader keys an item by its syntax kind, so a run of one key is a group: the `const` items, the `fn` items, and so on.
fn claim(context: &ClaimContext) -> bool {
    between_items(context) && bounds_group(context, |a: &Unit, b: &Unit| group(a) == group(b))
}

pub const RULE: Rule = Rule {
    name: "separate-item-groups",
    message: "Add a blank line between this group of items and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim,
};
