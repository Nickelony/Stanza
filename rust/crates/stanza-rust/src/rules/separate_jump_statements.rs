//! `separate-jump-statements` judges the stanza above a jump and applies `return-gaps` to value returns.

use super::{ClaimContext, Role, Rule, RuleLevel, or_above_kept_group};
use stanza_core::model::{Unit, UnitKind};
use stanza_core::runs::separates_jump;

const NAME: &str = "separate-jump-statements";

// A labeled `break` or `continue` carries a key, and the rule leaves it alone.
fn is_judged(unit: &Unit) -> bool {
    unit.kind == UnitKind::Jump && unit.key == 0
}

fn claim(context: &ClaimContext) -> bool {
    separates_jump(context, NAME, is_judged)
}

pub const RULE: Rule = Rule {
    name: NAME,
    message: "Add a blank line above this jump statement.",
    role: Role::Separate,
    level: RuleLevel::Stanza,
    claim: |context| or_above_kept_group(context, claim),
};
