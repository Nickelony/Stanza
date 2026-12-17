//! `separate-checked-stanzas`: sets a chain of guards and the bindings directly above it that the chain reads
//! apart from the statements around them.

use super::{ClaimContext, Role, Rule, RuleLevel, or_above_kept_group};
use stanza_core::runs::borders_checked_stanza;

// The gap above the first statement of a stanza and the gap below the last check of a chain, as C# reads them,
// as `borders_checked_stanza` of `stanza_core::runs` reads them for every language.
pub fn claim(context: &ClaimContext) -> bool {
    borders_checked_stanza(context)
}

pub const RULE: Rule = Rule {
    name: "separate-checked-stanzas",
    message: "Add a blank line beside this chain of guards and the bindings it checks.",
    role: Role::Separate,
    level: RuleLevel::OptIn,
    claim: |context| or_above_kept_group(context, claim),
};
