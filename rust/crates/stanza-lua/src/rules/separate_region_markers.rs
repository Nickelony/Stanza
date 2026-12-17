//! `separate-region-markers`: writes a blank line on each side of a paired `--#region` or `--#endregion` comment.

use stanza_core::model::{Unit, UnitKind};

use super::{ClaimContext, Role, Rule, RuleLevel, is_marker_or_suppression, or_above_kept_group};

fn is_marker(unit: &Unit) -> bool {
    matches!(unit.kind, UnitKind::RegionOpen | UnitKind::RegionClose)
}

// A marker beside another marker or a suppression comment gets no blank line, so the two markers of an empty region stay tight.
// A marker beside the keyword of a block stands in a header or footer container, which holds no siblings.
fn claim(context: &ClaimContext) -> bool {
    let (previous, following) = (context.previous(), context.following());

    context.container.kind.holds_siblings()
        && (is_marker(previous) || is_marker(following))
        && !(is_marker_or_suppression(previous) && is_marker_or_suppression(following))
}

pub const RULE: Rule = Rule {
    name: "separate-region-markers",
    message: "Add a blank line between this region marker and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
