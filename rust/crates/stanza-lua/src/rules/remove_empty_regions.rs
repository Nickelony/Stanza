//! `remove-empty-regions`: removes a pair of region markers with nothing but blank lines between them.

use stanza_core::model::UnitKind;

use super::{ClaimContext, Role, Rule, RuleLevel};

// An opening marker directly followed by a closing marker in one block closes with it, because the closing marker
// pairs with the innermost open one. The session hands the rule only a gap with no comment and no code.
fn claim(context: &ClaimContext) -> bool {
    context.previous().kind == UnitKind::RegionOpen
        && context.following().kind == UnitKind::RegionClose
}

pub const RULE: Rule = Rule {
    name: "remove-empty-regions",
    message: "Remove this empty region.",
    role: Role::Remove,
    level: RuleLevel::Stanza,
    claim,
};
