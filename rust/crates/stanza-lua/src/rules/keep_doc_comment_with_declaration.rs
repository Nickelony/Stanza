//! `keep-doc-comment-with-declaration`: removes the blank lines between a `---` doc comment and the statement or field below it.

use stanza_core::model::{ContainerKind, UnitKind};

use super::{ClaimContext, Role, Rule, RuleLevel};

// The attached container of a statement holds its doc comments and the rest of it, so the gap below the last doc comment is the one.
// A gap between two doc comments keeps its blank line, because each run may document something of its own.
fn claim(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Attached
        && context.previous().kind == UnitKind::DocComment
        && context.following().kind == UnitKind::Other
}

pub const RULE: Rule = Rule {
    name: "keep-doc-comment-with-declaration",
    message: "Remove the blank lines between this doc comment and its declaration.",
    role: Role::Keep,
    level: RuleLevel::Minimal,
    claim,
};
