//! `separate-region-markers`: writes a blank line on each side of a paired `// #region` or `// #endregion` comment.

use super::{ClaimContext, Role, Rule, RuleLevel, or_above_kept_group};
use stanza_core::model::{Unit, UnitKind};

pub(super) fn is_marker(unit: &Unit) -> bool {
    matches!(unit.kind, UnitKind::RegionOpen | UnitKind::RegionClose)
}

// A marker beside another marker gets no blank line, so the two markers of an empty region stay tight.
// A marker beside a brace stands in a header or footer container, which holds no siblings.
// A body that loses an empty region in a pass is judged in the next pass, so no marker here is one that goes.
fn claim(context: &ClaimContext) -> bool {
    context.container.kind.holds_siblings()
        && is_marker(context.previous()) != is_marker(context.following())
}

pub const RULE: Rule = Rule {
    name: "separate-region-markers",
    message: "Add a blank line between this region marker and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
