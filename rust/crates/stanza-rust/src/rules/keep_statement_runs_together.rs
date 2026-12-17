//! `keep-statement-runs-together`: removes the blank lines inside a run of single-line statements
//! that the enabled run rules read as one.

use super::{ClaimContext, Role, Rule, RuleLevel, is_enabled, joins_sections, separator_asks};
use stanza_core::model::{ContainerKind, Unit, UnitKind};

// The run a statement stands in, as the rule of its kind reads it, while that rule is on.
fn run(context: &ClaimContext, unit: &Unit) -> Option<(UnitKind, u64)> {
    let rule = match unit.kind {
        UnitKind::Declaration | UnitKind::MutableDeclaration => "separate-declaration-runs",
        UnitKind::Call => "separate-invocation-runs",
        UnitKind::Assertion => "separate-assertion-runs",
        UnitKind::Await => "separate-await-runs",
        UnitKind::Assignment => "separate-assignment-runs",
        UnitKind::Function => "separate-local-function-runs",
        _ => return None,
    };

    is_enabled(context, rule).then_some((unit.kind, unit.key))
}

// Two single-line statements of one run, with no comment between them and no blank line another rule asks for.
fn links(context: &ClaimContext) -> bool {
    let (previous, following) = (context.previous(), context.following());

    !context.gap().has_comment
        && !previous.is_multi_line()
        && !following.is_multi_line()
        && run(context, previous).is_some_and(|run| Some(run) == self::run(context, following))
        && !separator_asks(context)
}

fn claim(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Block && joins_sections(context, links)
}

pub const RULE: Rule = Rule {
    name: "keep-statement-runs-together",
    message: "Remove the blank lines inside this run of statements.",
    role: Role::Keep,
    level: RuleLevel::OptIn,
    claim,
};
