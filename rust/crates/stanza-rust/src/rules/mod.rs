//! The rules, each a plain `fn` that answers one question about one gap.
//!
//! A rule is a value in a table, not a trait object, so adding one means writing a file and a table entry.
//! The shape of a rule is in `stanza-core`.

mod collapse_extra_blank_lines;
mod gather_loose_members;
mod gather_loose_statements;
mod keep_accumulator_with_loop;
mod keep_attribute_with_item;
mod keep_dependent_bindings_together;
mod keep_doc_comment_with_item;
mod keep_guard_clauses_together;
mod keep_guard_with_binding;
mod keep_initialization_with_calls;
mod keep_jump_with_binding;
mod keep_member_runs_together;
mod keep_multi_line_match_arms_together;
mod keep_receiver_groups_together;
mod keep_single_line_elements_together;
mod keep_single_line_match_arms_together;
mod keep_statement_runs_together;
mod keep_two_units_together;
pub mod name_closing_region_marker;
mod remove_block_padding;
mod remove_empty_regions;
mod separate_assertion_runs;
mod separate_assignment_runs;
mod separate_await_runs;
mod separate_checked_stanzas;
mod separate_commented_siblings;
mod separate_declaration_runs;
mod separate_documented_fields_and_variants;
mod separate_documented_siblings;
mod separate_file_header;
mod separate_guard_clauses;
mod separate_import_groups;
mod separate_import_section;
mod separate_invocation_runs;
mod separate_item_groups;
mod separate_jump_statements;
mod separate_local_function_runs;
mod separate_multi_line_constructs;
mod separate_multi_line_elements;
mod separate_multi_line_fields_and_variants;
mod separate_multi_line_match_arms;
mod separate_multi_line_tail_expressions;
mod separate_receiver_groups;
mod separate_region_markers;
mod separate_visibility_groups;

pub use stanza_core::{Claim, ClaimContext, Role, Rule, RuleLevel};

pub use stanza_core::runs::{
    MAX_LOOSE_RUN_SIZE, bounds_any_run, bounds_group, facts_at, in_long_loose_run, is_enabled,
    joins_sections, or_above_kept_group, rule_asks, separator_asks, shares_line, stands_alone,
};

use stanza_core::model::{ContainerKind, Unit};
use stanza_core::runs::RunEnds;

/// The rules that hold a group of statements together in Rust, of the group keepers of `stanza_core::runs`,
/// as `ZA0057` to `ZA0064` do in C#. A blank line a separating rule asks for inside such a group goes above the group instead.
pub const GROUP_KEEPERS: [&str; 7] = [
    "keep-guard-clauses-together",
    "keep-guard-with-binding",
    "keep-jump-with-binding",
    "keep-dependent-bindings-together",
    "keep-initialization-with-calls",
    "keep-accumulator-with-loop",
    "keep-receiver-groups-together",
];

// Region markers stand among the items, but only the region rules group them.
fn between_items(context: &ClaimContext) -> bool {
    matches!(
        context.container.kind,
        ContainerKind::Module | ContainerKind::Items
    ) && !separate_region_markers::is_marker(context.previous())
        && !separate_region_markers::is_marker(context.following())
}

// The Rust rules that end a run or border a lone `let`, as `stanza_core::runs` asks about them.
const RUN_ENDS: RunEnds = RunEnds {
    checked_stanzas: separate_checked_stanzas::claim,
    multi_line_constructs: separate_multi_line_constructs::claim,
    commented_siblings: separate_commented_siblings::claim,
    documented_siblings: separate_documented_siblings::claim,
};

/// Tells whether a gap of a block bounds a run, as `stanza_core::runs::bounds_run` reads it with the Rust rules that end a run.
#[must_use]
pub fn bounds_run(context: &ClaimContext, judges: fn(&Unit) -> bool) -> bool {
    stanza_core::runs::bounds_run(context, judges, &RUN_ENDS)
}

/// Every rule, in owner order: where two rules ask for one gap, the earlier one reports it.
pub const ALL_RULES: [Rule; 45] = [
    remove_empty_regions::RULE,
    separate_region_markers::RULE,
    separate_file_header::RULE,
    separate_import_section::RULE,
    separate_guard_clauses::RULE,
    separate_multi_line_constructs::RULE,
    separate_multi_line_match_arms::RULE,
    remove_block_padding::RULE,
    keep_doc_comment_with_item::RULE,
    keep_attribute_with_item::RULE,
    keep_single_line_match_arms_together::RULE,
    keep_multi_line_match_arms_together::RULE,
    keep_single_line_elements_together::RULE,
    keep_two_units_together::RULE,
    keep_guard_clauses_together::RULE,
    keep_guard_with_binding::RULE,
    keep_jump_with_binding::RULE,
    keep_dependent_bindings_together::RULE,
    keep_initialization_with_calls::RULE,
    keep_accumulator_with_loop::RULE,
    keep_receiver_groups_together::RULE,
    keep_statement_runs_together::RULE,
    keep_member_runs_together::RULE,
    gather_loose_statements::RULE,
    gather_loose_members::RULE,
    collapse_extra_blank_lines::RULE,
    separate_declaration_runs::RULE,
    separate_invocation_runs::RULE,
    separate_assertion_runs::RULE,
    separate_item_groups::RULE,
    separate_await_runs::RULE,
    separate_assignment_runs::RULE,
    separate_local_function_runs::RULE,
    separate_jump_statements::RULE,
    separate_checked_stanzas::RULE,
    separate_receiver_groups::RULE,
    separate_multi_line_elements::RULE,
    separate_multi_line_fields_and_variants::RULE,
    separate_documented_fields_and_variants::RULE,
    separate_import_groups::RULE,
    separate_visibility_groups::RULE,
    separate_documented_siblings::RULE,
    separate_commented_siblings::RULE,
    separate_multi_line_tail_expressions::RULE,
    name_closing_region_marker::RULE,
];
