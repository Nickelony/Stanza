//! `separate-multi-line-constructs`: separates a statement or item that spans several lines from its neighbors.

use super::{ClaimContext, Role, Rule, RuleLevel, or_above_kept_group};
use stanza_core::model::UnitKind;

pub fn claim(context: &ClaimContext) -> bool {
    if !context.container.kind.holds_siblings() {
        return false;
    }

    let (previous, following) = (context.previous(), context.following());

    if !(previous.is_multi_line() || following.is_multi_line()) {
        return false;
    }

    // A multi-line value of a block below a single-line unit belongs to `separate-multi-line-tail-expressions`, which is opt-in.
    if following.kind == UnitKind::Tail && !previous.is_multi_line() {
        return false;
    }

    // A row of `use` declarations is one block of imports, however long each is.
    !(previous.kind == UnitKind::Import && following.kind == UnitKind::Import)
}

pub const RULE: Rule = Rule {
    name: "separate-multi-line-constructs",
    message: "Add a blank line between this multi-line construct and its neighbor.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
