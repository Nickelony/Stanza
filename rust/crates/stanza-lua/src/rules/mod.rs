//! The rules, each a plain `fn` that answers one question about one gap.
//!
//! A rule is a value in a table, not a trait object, so adding one means writing a file and a table entry.
//! The shape of a rule is in `stanza-core`.

mod collapse_extra_blank_lines;
mod gather_loose_statements;
mod keep_accumulator_with_loop;
mod keep_assertion_with_binding;
mod keep_dependent_bindings_together;
mod keep_doc_comment_with_declaration;
mod keep_guard_clauses_together;
mod keep_guard_with_binding;
mod keep_initialization_with_calls;
mod keep_jump_with_binding;
mod keep_receiver_groups_together;
mod keep_single_line_elements_together;
mod keep_statement_runs_together;
mod keep_two_units_together;
pub mod name_closing_region_marker;
mod remove_block_padding;
mod remove_empty_regions;
mod remove_suppression_block_padding;
mod separate_assertion_runs;
mod separate_assignment_runs;
mod separate_checked_stanzas;
mod separate_clause_keywords;
mod separate_commented_siblings;
mod separate_declaration_runs;
mod separate_documented_siblings;
mod separate_file_header;
mod separate_guard_clauses;
mod separate_import_section;
mod separate_invocation_runs;
mod separate_jump_statements;
mod separate_local_function_runs;
mod separate_multi_line_arguments;
mod separate_multi_line_constructs;
mod separate_multi_line_table_fields;
mod separate_narrowing_assertion_stanzas;
mod separate_receiver_groups;
mod separate_region_markers;
mod separate_suppression_blocks;

pub use stanza_core::{Claim, ClaimContext, Role, Rule, RuleLevel};

pub use stanza_core::runs::{
    MAX_LOOSE_RUN_SIZE, bounds_any_run, facts_at, in_long_loose_run, is_enabled, joins_sections,
    or_above_kept_group, rule_asks, separator_asks, shares_line, stands_alone,
};

use stanza_core::model::{Unit, UnitKind};
use stanza_core::runs::RunEnds;

// The Lua rules that end a run or border a lone `local`, as `stanza_core::runs` asks about them.
const RUN_ENDS: RunEnds = RunEnds {
    checked_stanzas: separate_checked_stanzas::claim,
    multi_line_constructs: separate_multi_line_constructs::claim,
    commented_siblings: separate_commented_siblings::claim,
    documented_siblings: separate_documented_siblings::claim,
};

/// Tells whether a gap of a block bounds a run, as `stanza_core::runs::bounds_run` reads it with the Lua rules that end a run:
/// a unit of a kind the rule judges stands in a run of two or more on one side, and the other side is no unit of that run.
#[must_use]
pub fn bounds_run(context: &ClaimContext, judges: fn(&Unit) -> bool) -> bool {
    stanza_core::runs::bounds_run(context, judges, &RUN_ENDS)
}

/// Tells whether a unit is a paired region marker or a paired suppression comment.
#[must_use]
pub fn is_marker_or_suppression(unit: &Unit) -> bool {
    matches!(
        unit.kind,
        UnitKind::RegionOpen
            | UnitKind::RegionClose
            | UnitKind::SuppressionOpen
            | UnitKind::SuppressionClose
    )
}

/// Every rule, in owner order: where two rules ask for one gap, the earlier one reports it.
pub const ALL_RULES: [Rule; 38] = [
    remove_empty_regions::RULE,
    separate_region_markers::RULE,
    separate_suppression_blocks::RULE,
    separate_file_header::RULE,
    separate_import_section::RULE,
    separate_guard_clauses::RULE,
    separate_multi_line_constructs::RULE,
    remove_block_padding::RULE,
    keep_doc_comment_with_declaration::RULE,
    keep_single_line_elements_together::RULE,
    keep_two_units_together::RULE,
    keep_guard_clauses_together::RULE,
    keep_guard_with_binding::RULE,
    keep_jump_with_binding::RULE,
    keep_assertion_with_binding::RULE,
    keep_dependent_bindings_together::RULE,
    keep_initialization_with_calls::RULE,
    keep_accumulator_with_loop::RULE,
    keep_receiver_groups_together::RULE,
    keep_statement_runs_together::RULE,
    remove_suppression_block_padding::RULE,
    gather_loose_statements::RULE,
    collapse_extra_blank_lines::RULE,
    separate_declaration_runs::RULE,
    separate_invocation_runs::RULE,
    separate_assertion_runs::RULE,
    separate_assignment_runs::RULE,
    separate_local_function_runs::RULE,
    separate_jump_statements::RULE,
    separate_checked_stanzas::RULE,
    separate_narrowing_assertion_stanzas::RULE,
    separate_receiver_groups::RULE,
    separate_multi_line_table_fields::RULE,
    separate_multi_line_arguments::RULE,
    separate_documented_siblings::RULE,
    separate_commented_siblings::RULE,
    separate_clause_keywords::RULE,
    name_closing_region_marker::RULE,
];
