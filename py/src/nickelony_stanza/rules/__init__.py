"""The rules, the order that decides which of them reports a gap several of them ask for, and the call rules."""

from __future__ import annotations

from nickelony_stanza.rules import (
    collapse_extra_blank_lines,
    gather_loose_members,
    gather_loose_statements,
    keep_accumulator_with_loop,
    keep_assertion_with_binding,
    keep_clause_keywords_adjacent,
    keep_decorator_with_definition,
    keep_dependent_bindings_together,
    keep_docstring_with_body,
    keep_guard_clauses_together,
    keep_guard_with_binding,
    keep_initialization_with_calls,
    keep_jump_with_binding,
    keep_member_runs_together,
    keep_multi_line_arguments_together,
    keep_multi_line_cases_together,
    keep_multi_line_collection_elements_together,
    keep_multi_line_parameters_together,
    keep_receiver_groups_together,
    keep_single_line_arguments_together,
    keep_single_line_cases_together,
    keep_single_line_collection_elements_together,
    keep_single_line_parameters_together,
    keep_statement_runs_together,
    keep_two_units_together,
    name_call_arguments,
    name_closing_region_marker,
    name_literal_arguments,
    remove_block_padding,
    remove_empty_regions,
    remove_suppression_block_padding,
    separate_assertion_runs,
    separate_assignment_runs,
    separate_await_runs,
    separate_base_call,
    separate_checked_stanzas,
    separate_class_docstring,
    separate_clause_keywords,
    separate_commented_siblings,
    separate_declaration_runs,
    separate_docstring_from_body,
    separate_file_header,
    separate_guard_clauses,
    separate_import_groups,
    separate_import_section,
    separate_invocation_runs,
    separate_jump_statements,
    separate_member_groups,
    separate_multi_line_arguments,
    separate_multi_line_cases,
    separate_multi_line_collection_elements,
    separate_multi_line_constructs,
    separate_multi_line_parameters,
    separate_narrowing_assertion_stanzas,
    separate_receiver_groups,
    separate_region_markers,
    separate_same_type_declaration_runs,
    separate_subscription_runs,
    separate_suppression_blocks,
    separate_yield_runs,
)
from nickelony_stanza.rules.base import LEVELS, Level, Rule

PAIR_RULE = keep_two_units_together.RULE

# The rules that add a blank line, in the order that decides which of them reports a gap several of them ask for.
OWNER_ORDER: tuple[Rule, ...] = (
    separate_region_markers.RULE,
    separate_suppression_blocks.RULE,
    separate_file_header.RULE,
    separate_import_section.RULE,
    separate_import_groups.RULE,
    separate_multi_line_constructs.RULE,
    separate_multi_line_cases.RULE,
    separate_commented_siblings.RULE,
    separate_clause_keywords.RULE,
    separate_base_call.RULE,
    separate_guard_clauses.RULE,
    separate_checked_stanzas.RULE,
    separate_narrowing_assertion_stanzas.RULE,
    separate_jump_statements.RULE,
    separate_member_groups.RULE,
    separate_class_docstring.RULE,
    separate_docstring_from_body.RULE,
    separate_declaration_runs.RULE,
    separate_same_type_declaration_runs.RULE,
    separate_invocation_runs.RULE,
    separate_assertion_runs.RULE,
    separate_await_runs.RULE,
    separate_yield_runs.RULE,
    separate_subscription_runs.RULE,
    separate_assignment_runs.RULE,
    separate_receiver_groups.RULE,
)

# The rules that remove a blank line, in the order that decides which of them reports a gap several of them ask for.
KEEP_ORDER: tuple[Rule, ...] = (
    PAIR_RULE,
    keep_clause_keywords_adjacent.RULE,
    remove_block_padding.RULE,
    keep_docstring_with_body.RULE,
    keep_multi_line_cases_together.RULE,
    keep_single_line_cases_together.RULE,
    keep_assertion_with_binding.RULE,
    keep_guard_clauses_together.RULE,
    keep_jump_with_binding.RULE,
    keep_guard_with_binding.RULE,
    keep_accumulator_with_loop.RULE,
    keep_initialization_with_calls.RULE,
    keep_receiver_groups_together.RULE,
    keep_dependent_bindings_together.RULE,
    keep_statement_runs_together.RULE,
    keep_member_runs_together.RULE,
    gather_loose_statements.RULE,
    gather_loose_members.RULE,
)

# Only an unrelated value return can ask to separate a pair while ZA3054 is off.
TWO_UNIT_RULES: tuple[Rule, ...] = (
    separate_jump_statements.RULE,
    keep_assertion_with_binding.RULE,
    keep_guard_clauses_together.RULE,
    keep_jump_with_binding.RULE,
    keep_guard_with_binding.RULE,
    keep_accumulator_with_loop.RULE,
    keep_initialization_with_calls.RULE,
    keep_receiver_groups_together.RULE,
    keep_dependent_bindings_together.RULE,
)

# The rules that name the arguments of a call, in the order that decides which of them reports a call both ask for.
CALL_RULES: tuple[Rule, ...] = (name_call_arguments.RULE, name_literal_arguments.RULE)

# The rules that name or remove a region marker, or remove the padding of a suppression block,
# which the engine reads the markers for and which claim no gap.
REGION_RULES: tuple[Rule, ...] = (
    name_closing_region_marker.RULE,
    remove_empty_regions.RULE,
    remove_suppression_block_padding.RULE,
)

# The rules of each kind of list between brackets: the separating rule, its tight half and the single-line rule.
# They judge the lines inside brackets, which no rule of a body judges, so they share no gap with the orders above.
ELEMENT_TRIOS: dict[str, tuple[Rule, Rule, Rule]] = {
    "collection": (
        separate_multi_line_collection_elements.RULE,
        keep_multi_line_collection_elements_together.RULE,
        keep_single_line_collection_elements_together.RULE,
    ),

    "arguments": (
        separate_multi_line_arguments.RULE,
        keep_multi_line_arguments_together.RULE,
        keep_single_line_arguments_together.RULE,
    ),

    "parameters": (
        separate_multi_line_parameters.RULE,
        keep_multi_line_parameters_together.RULE,
        keep_single_line_parameters_together.RULE,
    ),
}

ELEMENT_RULES: tuple[Rule, ...] = tuple(rule for trio in ELEMENT_TRIOS.values() for rule in trio)

# The rules that remove blank lines no gap holds: below a decorator, and past the cap of a run anywhere in a file.
LINE_RULES: tuple[Rule, ...] = (keep_decorator_with_definition.RULE, collapse_extra_blank_lines.RULE)

# The rules of the package, sorted by code.
ALL_RULES: tuple[Rule, ...] = tuple(
    sorted(
        (*OWNER_ORDER, *KEEP_ORDER, *CALL_RULES, *REGION_RULES, *ELEMENT_RULES, *LINE_RULES),
        key=lambda rule: rule.code,
    )
)

BY_CODE = {rule.code: rule for rule in ALL_RULES}
BY_NAME = {rule.name: rule for rule in ALL_RULES}


def resolve_rule(identifier: str) -> Rule:
    """Finds a rule by its code or its name, ignoring case."""
    key = identifier.strip()
    rule = BY_CODE.get(key.upper()) or BY_NAME.get(key.lower())
    if rule is None:
        raise KeyError(identifier)

    return rule


def rules_of_level(level: Level) -> tuple[Rule, ...]:
    """Lists the rules a level enables: those of every level up to it, and none of the opt-in rules."""
    reach = LEVELS.index(level)
    return tuple(rule for rule in ALL_RULES if rule.level != "opt-in" and LEVELS.index(rule.level) <= reach)
