//! `name-closing-region-marker`: copies the name of a `--#region` comment to its `--#endregion` comment.
//!
//! The rule rewrites a line and judges no gap, so `find_renames` finds its findings and the claim answers no.

use stanza_core::source::Source;
use stanza_core::{Finding, Suppressions};

use super::{ClaimContext, Role, Rule, RuleLevel};
use crate::regions::{Marker, closes_with};

fn claim(_context: &ClaimContext) -> bool {
    false
}

pub const RULE: Rule = Rule {
    name: "name-closing-region-marker",
    message: "Name this closing region marker as its opening marker.",
    role: Role::Rewrite,
    level: RuleLevel::Stanza,
    claim,
};

/// The closing markers whose name differs from the name of their opening marker, each with the line that names it.
#[must_use]
pub fn find_renames(
    source: &Source,
    markers: &[Marker],
    suppressions: &Suppressions,
) -> Vec<Finding> {
    stanza_core::regions::find_renames(markers, suppressions, &RULE, |close, name| {
        // The closing marker keeps its own spelling up to the keyword, `--#endregion` or `-- #endregion`,
        // and a `-- stanza:` comment that trails it. Any other text after the keyword is the old name, which goes.
        let text = source.line_text(close.line);
        let keyword = text.find("#endregion")? + "#endregion".len();
        let renamed = match &close.directive {
            Some(directive) => format!("{} {} {directive}", &text[..keyword], name),
            None => format!("{} {}", &text[..keyword], name),
        };

        // The token check leaves marker lines out, so the new line must read back as the marker it names.
        closes_with(&renamed, name).then_some(renamed)
    })
}
