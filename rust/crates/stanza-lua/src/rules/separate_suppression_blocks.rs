//! `separate-suppression-blocks`: writes a blank line above a paired `-- stylua: ignore start` comment
//! and below its `-- stylua: ignore end` comment.

use stanza_core::model::UnitKind;

use super::{ClaimContext, Role, Rule, RuleLevel, is_marker_or_suppression};

// The gap above the start comment and the gap below the end comment, unless the other side is a region marker
// or the comment of another block. A comment directly above the start comment moves with it, as a comment that leads a unit does.
fn claim(context: &ClaimContext) -> bool {
    let (previous, following) = (context.previous(), context.following());

    context.container.kind.holds_siblings()
        && (following.kind == UnitKind::SuppressionOpen
            || previous.kind == UnitKind::SuppressionClose)
        && !(is_marker_or_suppression(previous) && is_marker_or_suppression(following))
}

pub const RULE: Rule = Rule {
    name: "separate-suppression-blocks",
    message: "Add a blank line between this suppression block and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim,
};
