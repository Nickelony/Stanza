//! The helpers the rules of every language share: how a run ends, where a kept group stands and where its blank line goes,
//! how a keeping rule joins the sections of a run, and the loose runs a gather rule reads.
//!
//! A language names the rules these helpers ask about in a `RunEnds`, and a rule that sets a blank line
//! inside a kept group above it passes its claim to `or_above_kept_group`.

use std::cell::{OnceCell, RefCell};
use std::collections::{HashMap, HashSet};
use std::ops::Range;
use std::rc::Rc;

use crate::model::{ContainerKind, Facts, ReturnGap, Unit, UnitKind};
use crate::options::ReturnGaps;
use crate::regions::tight_inside;
use crate::rules::{Claim, ClaimContext, Role};

/// The rules that hold a group of statements together, as `ZA0057` to `ZA0064` do in C#.
/// A blank line a separating rule asks for inside such a group goes above the group instead.
/// A language that has no rule of a name here reads no group of it.
pub const GROUP_KEEPERS: [&str; 8] = [
    "keep-guard-clauses-together",
    "keep-guard-with-binding",
    "keep-jump-with-binding",
    "keep-assertion-with-binding",
    "keep-dependent-bindings-together",
    "keep-initialization-with-calls",
    "keep-accumulator-with-loop",
    "keep-receiver-groups-together",
];

/// The claims, without the move above a kept group, of the separating rules that end a run or border a lone declaration,
/// as a language defines them. A language that has no such rule gives a claim that claims nothing.
#[derive(Clone, Copy)]
pub struct RunEnds {
    pub checked_stanzas: Claim,
    pub multi_line_constructs: Claim,
    pub commented_siblings: Claim,
    pub documented_siblings: Claim,
}

// The first gap of a block and the kept group the claim reads as joined, if any.
type StartsKey = (usize, Option<(usize, usize)>);

// Indices belong to one model. A claim can ask another claim about a gap, so no borrow spans a claim.
#[derive(Default)]
pub(crate) struct RunCache {
    keepers_on: OnceCell<bool>,
    groups: RefCell<HashMap<usize, Range<usize>>>,
    moved: RefCell<HashMap<(usize, usize), bool>>,
    stanzas: RefCell<HashMap<usize, (usize, usize)>>,
    guards: RefCell<HashMap<usize, Option<usize>>>,
    checks: RefCell<HashMap<usize, Option<usize>>>,
    chains: RefCell<HashMap<usize, Rc<Chains>>>,
    starts: RefCell<HashMap<StartsKey, Vec<usize>>>,
}

fn keepers_on(context: &ClaimContext) -> bool {
    *context
        .cache
        .keepers_on
        .get_or_init(|| GROUP_KEEPERS.iter().any(|name| is_enabled(context, name)))
}

// While finding a group, read the text before any blank line moves.
fn reading_group<'a>(context: &ClaimContext<'a>, held: (usize, usize)) -> ClaimContext<'a> {
    ClaimContext {
        reading_group: Some(held),
        ..*context
    }
}

// The offsets of the gaps of the group below a gap that a `GROUP_KEEPERS` rule holds, each kept by such a rule, or an empty range.
fn kept_group_below(context: &ClaimContext) -> Range<usize> {
    let index = context.container.gaps.start + context.offset;

    if let Some(group) = context.cache.groups.borrow().get(&index).cloned() {
        return group;
    }

    let reading = reading_group(context, (0, 0));

    let gaps = context.container.gaps.len();
    let first = context.offset + 1;
    let mut end = first;

    while end < gaps && holds_group(&reading.at(end)) {
        end += 1;
    }

    context.cache.groups.borrow_mut().insert(index, first..end);

    first..end
}

// Tells whether an enabled `GROUP_KEEPERS` rule claims a gap and no comment silences it, as `keeping_rule` reads a keeper,
// whatever `Keep` rule comes first in the table, so the group is the same in any table order, as C#'s `IsGapClaimed` reads it.
fn holds_group(context: &ClaimContext) -> bool {
    context
        .keeping_rule_among(|rule| GROUP_KEEPERS.contains(&rule.name))
        .is_some()
}

/// Tells whether a separating rule claims a gap: `claim` claims it, or the gap stands directly above a kept group
/// and `claim` claims a gap inside that group, which the rule that keeps the group wins.
/// The blank line goes above the group then, as in C#, unless a comment stands in the gap above it or a `Keep` rule takes that gap.
/// A group that opens its body takes no blank line.
///
/// The group is read as the rules read the text before the move, so a claim that asks about other gaps never calls itself.
#[must_use]
pub fn or_above_kept_group(context: &ClaimContext, claim: Claim) -> bool {
    claim(context) || moved_above_kept_group(context, claim)
}

/// Tells whether `claim` claims a gap inside the kept group directly below a gap, so its blank line goes above the group.
#[must_use]
pub fn moved_above_kept_group(context: &ClaimContext, claim: Claim) -> bool {
    if context.reading_group.is_some()
        || context.container.kind != ContainerKind::Block
        || context.gap().has_comment
        || !keepers_on(context)
    {
        return false;
    }

    let group = kept_group_below(context);

    if group.is_empty() {
        return false;
    }

    // A claim reads the same group once for each text, however many rules ask about the gap above it.
    let key = (
        context.container.gaps.start + context.offset,
        claim as usize,
    );

    if let Some(moved) = context.cache.moved.borrow().get(&key).copied() {
        return moved;
    }

    let start = context.container.gaps.start;
    let held = (start + group.start, start + group.end);
    let reading = reading_group(context, held);
    let moved = group.into_iter().any(|offset| claim(&reading.at(offset)));

    context.cache.moved.borrow_mut().insert(key, moved);
    moved
}

/// Tells whether a gap bounds a group: the units on one side of it and a further neighbor share a group,
/// and the two units beside the gap do not. `same` decides whether two units share a group.
#[must_use]
pub fn bounds_group(context: &ClaimContext, same: fn(&Unit, &Unit) -> bool) -> bool {
    let units = &context.model.units[context.container.units.clone()];
    let (previous, following) = (context.previous(), context.following());

    if same(previous, following) {
        return false;
    }

    let previous_in_group = context.offset > 0 && same(&units[context.offset - 1], previous);
    let following_in_group = units
        .get(context.offset + 2)
        .is_some_and(|next| same(following, next));

    previous_in_group || following_in_group
}

/// Tells whether the unit at an index of a container's units shares a line with the unit before or after it,
/// which C#'s `FindKey` gives no receiver key, so it joins no receiver group.
#[must_use]
pub fn shares_line(units: &[Unit], index: usize) -> bool {
    let unit = &units[index];

    index
        .checked_sub(1)
        .is_some_and(|before| units[before].last_line == unit.first_line)
        || units
            .get(index + 1)
            .is_some_and(|after| after.first_line == unit.last_line)
}

/// Tells whether a gap of a block bounds a run: a unit of a kind the rule judges stands in a run of two or more
/// on one side, and the other side is no unit of that run.
/// A gap that ends a run, as `ends_run` reads it, parts the run in two, as a C# run rule reads the gaps other owners keep.
#[must_use]
pub fn bounds_run(context: &ClaimContext, judges: fn(&Unit) -> bool, ends: &RunEnds) -> bool {
    if context.container.kind != ContainerKind::Block {
        return false;
    }

    let units = &context.model.units[context.container.units.clone()];
    let offset = context.offset;
    let same = |one: usize, other: usize| same_key(units, one, other);
    let judged = |index: usize| judges(&units[index]);

    if same(offset, offset + 1) {
        return false;
    }

    if above_lone_declaration(context, judges, ends) {
        return true;
    }

    if !(judged(offset) || judged(offset + 1)) {
        return false;
    }

    // The unit beside the gap and the one past it share a run, and no gap that ends a run parts them.
    let upper = judged(offset)
        && offset > 0
        && same(offset - 1, offset)
        && !ends_run(context, offset - 1, ends);

    upper
        || judged(offset + 1)
            && offset + 2 < units.len()
            && same(offset + 1, offset + 2)
            && !ends_run(context, offset + 1, ends)
}

// Tells whether two units of a container share a run key: one kind and one key.
// A statement that shares its line keeps its run key, as C#'s `GetDeclarationRunKey` keeps it; only its receiver goes.
fn same_key(units: &[Unit], one: usize, other: usize) -> bool {
    units[one].kind == units[other].kind && units[one].key == units[other].key
}

// Tells whether a gap stands above a lone declaration that stands directly above a run the rule judges, as C#'s `LoneVariableBoundary` reads it,
// while the gap below it holds no blank line, a rule keeps that gap blank, a keeper joins it, or a `Gather` rule asks, so the line the run rule
// writes there never frees the gap above to be gathered in the next pass. A declaration that ends a run of its own, or that a keeper joins
// to the unit above it, asks for nothing, nor does one above a comment that `separate-commented-siblings` or `separate-documented-siblings` sets apart.
fn above_lone_declaration(
    context: &ClaimContext,
    judges: fn(&Unit) -> bool,
    ends: &RunEnds,
) -> bool {
    let units = &context.model.units[context.container.units.clone()];
    let offset = context.offset;
    let lone = context.following();

    if offset + 3 >= units.len() {
        return false;
    }

    let first = &units[offset + 2];

    // Two units share a run across a gap when they share a key and the gap ends no run.
    let joins = |gap: usize| same_key(units, gap, gap + 1) && !ends_run(context, gap, ends);
    let below = context.at(offset + 1);

    matches!(
        lone.kind,
        UnitKind::Declaration | UnitKind::MutableDeclaration
    ) && judges(first)
        && !rule_asks(&below, "separate-commented-siblings", &|at| {
            (ends.commented_siblings)(at)
        })
        && !rule_asks(&below, "separate-documented-siblings", &|at| {
            (ends.documented_siblings)(at)
        })
        && joins(offset + 2)
        && !joins(offset + 1)
        && !joins(offset)
        && !kept_together(context)
        && (context.gathering
            || !below.gap().is_blank
            || ends_run(context, offset + 1, ends)
            || kept_together(&below))
}

// Tells whether a group keeper joins a gap, for a run rule that reads the gap as open. A keeper's claim may ask whether the gaps around
// its own take a blank line, which asks the run rules again, so the keeper is read as the text before any move, and a read inside it
// takes no gap as joined but those of the kept group a moved claim reads: that never calls back into the keeper.
fn kept_together(context: &ClaimContext) -> bool {
    if let Some((start, end)) = context.reading_group {
        let index = context.container.gaps.start + context.offset;

        return (start..end).contains(&index);
    }

    keepers_on(context) && holds_group(&reading_group(context, (0, 0)))
}

// Tells whether a run rule reads a gap as the end of a run, as C# reads the gaps it calls owned or kept blank:
// a guard or assertion stanza asks for it, or `separate-multi-line-constructs` does, beside a multi-line unit
// or because the gap stands above a kept group, so a run rule reads the line moved there as the blank line it becomes.
fn ends_run(context: &ClaimContext, offset: usize, ends: &RunEnds) -> bool {
    let at = context.at(offset);

    // A gap a keeper joins is no end, as C# reads a joined gap as open, though the group below it asks above itself.
    if at.gap().is_joined || kept_together(&at) {
        return false;
    }

    rule_asks(&at, "separate-checked-stanzas", &|at| {
        or_above_kept_group(at, ends.checked_stanzas)
    }) || rule_asks(&at, "separate-narrowing-assertion-stanzas", &|at| {
        or_above_kept_group(at, starts_assertion_stanza)
    }) || rule_asks(&at, "separate-multi-line-constructs", &|at| {
        or_above_kept_group(at, ends.multi_line_constructs)
    })
}

/// Tells whether the rule of a name is on, `claim` claims the gap for it, and no comment silences it there.
/// It returns false inside a tight region, where no `Separate` rule writes a blank line.
#[must_use]
pub fn rule_asks(
    context: &ClaimContext,
    name: &str,
    claim: &dyn Fn(&ClaimContext) -> bool,
) -> bool {
    context
        .rules
        .iter()
        .find(|rule| rule.name == name)
        .is_some_and(|rule| {
            !tight_inside(context) && claim(context) && !context.silences_separate(rule)
        })
}

/// Tells whether a gap bounds a run, as `bounds_run` does, in a container of any kind,
/// with no gap read as the end of a run and no lone declaration set apart.
#[must_use]
pub fn bounds_any_run(context: &ClaimContext, judges: fn(&Unit) -> bool) -> bool {
    let (previous, following) = (context.previous(), context.following());
    let in_run = |unit: &Unit| judges(unit) && unit.run_length >= 2;
    let same = previous.kind == following.kind && previous.key == following.key;

    (in_run(previous) || in_run(following)) && !same
}

/// Tells whether a unit binds names a statement below may read: a declaration, a Lua `local` with `<close>`, or an assignment.
#[must_use]
pub fn is_binding(unit: &Unit) -> bool {
    matches!(
        unit.kind,
        UnitKind::Declaration
            | UnitKind::MutableDeclaration
            | UnitKind::ToBeClosed
            | UnitKind::Assignment
    )
}

/// Tells whether the unit below a gap reads a name the unit above it binds.
#[must_use]
pub fn reads_binding(context: &ClaimContext) -> bool {
    let binding = facts_at(context, context.offset);
    let user = facts_at(context, context.offset + 1);

    binding.binds.iter().any(|name| user.reads.contains(name))
}

/// Tells whether the unit at an offset of the container is a check of a checked stanza, as `ZA0023` reads one:
/// a guard, or a single-line assertion that narrows a name, as Lua's `assert(x)` does, outside an assert phase.
/// A run of single-line assertions with no comment between them that holds one narrowing nothing is an assert phase,
/// so none of it is a check. A Rust assertion narrows nothing, so a Rust check is a guard.
#[must_use]
pub fn is_check(context: &ClaimContext, offset: usize) -> bool {
    chains(context).check[offset]
}

// The checks of a container: whether each unit is one, and for each check the last check of its chain
// and whether the chain from its first check down to it holds assertions alone.
struct Chains {
    check: Vec<bool>,
    last: Vec<usize>,
    asserts_only: Vec<bool>,
}

// Reads the checks of a container once for each text, as C#'s `ReadKinds` does, in a walk down and a walk up,
// so a long chain costs time in proportion to its length however many gaps ask about it.
fn chains(context: &ClaimContext) -> Rc<Chains> {
    let key = context.container.units.start;

    if let Some(chains) = context.cache.chains.borrow().get(&key).cloned() {
        return chains;
    }

    let units = &context.model.units[context.container.units.clone()];
    let gaps = &context.model.gaps[context.container.gaps.clone()];
    let count = units.len();
    let is_assertion =
        |at: usize| units[at].kind == UnitKind::Assertion && !units[at].is_multi_line();

    let mut check: Vec<bool> = units
        .iter()
        .map(|unit| unit.kind == UnitKind::Guard)
        .collect();
    let mut start = 0;

    // A run of single-line assertions with no comment between them is all checks, or none when one narrows nothing.
    while start < count {
        if !is_assertion(start) {
            start += 1;
            continue;
        }

        let mut end = start + 1;

        while end < count && !gaps[end - 1].has_comment && is_assertion(end) {
            end += 1;
        }

        let narrows = (start..end).all(|at| facts_at(context, at).narrowing);
        check[start..end].fill(narrows);
        start = end;
    }

    let links = |gap: usize| check[gap] && check[gap + 1] && !gaps[gap].has_comment;
    let mut last: Vec<usize> = (0..count).collect();
    let mut asserts_only: Vec<bool> = units
        .iter()
        .map(|unit| unit.kind == UnitKind::Assertion)
        .collect();

    for at in 1..count {
        if links(at - 1) {
            asserts_only[at] &= asserts_only[at - 1];
        }
    }

    for at in (1..count).rev() {
        if links(at - 1) {
            last[at - 1] = last[at];
        }
    }

    let chains = Rc::new(Chains {
        check,
        last,
        asserts_only,
    });

    context
        .cache
        .chains
        .borrow_mut()
        .insert(key, Rc::clone(&chains));
    chains
}

/// The first and last check of the chain whose first check stands at an offset of the container,
/// and the offset of the first binding of its group: the bindings directly above that check that bind a name the chain reads.
/// The chain is the checks below its first one with no comment between them, as `ZA0058` and `ZA0023` read it,
/// and a comment ends the group.
#[must_use]
pub fn checked_stanza(context: &ClaimContext, first: usize) -> (usize, usize) {
    let index = context.container.units.start + first;

    if let Some(stanza) = context.cache.stanzas.borrow().get(&index).copied() {
        return stanza;
    }

    let units = &context.model.units[context.container.units.clone()];
    let gaps = &context.model.gaps[context.container.gaps.clone()];
    let clean = |offset: usize| !gaps[offset].has_comment;

    let last = chains(context).last[first];

    // Only a check with a binding directly above it reads the names of its chain, and that check is the first of its chain,
    // so the names of a long chain are read once.
    let reads: HashSet<&String> = if first > 0 && clean(first - 1) && is_binding(&units[first - 1])
    {
        (first..=last)
            .flat_map(|at| &facts_at(context, at).reads)
            .collect()
    } else {
        HashSet::new()
    };
    let mut start = first;

    while start > 0
        && clean(start - 1)
        && is_binding(&units[start - 1])
        && facts_at(context, start - 1)
            .binds
            .iter()
            .any(|name| reads.contains(name))
    {
        start -= 1;
    }

    context
        .cache
        .stanzas
        .borrow_mut()
        .insert(index, (start, last));

    (start, last)
}

/// Tells whether the chain whose first check stands at an offset of the container holds assertions alone.
#[must_use]
pub fn asserts_only(context: &ClaimContext, first: usize) -> bool {
    let chains = chains(context);

    chains.asserts_only[chains.last[first]]
}

/// The offset of the first guard at or below an offset of the container, past bindings alone.
#[must_use]
pub fn guard_below(context: &ClaimContext, offset: usize) -> Option<usize> {
    let base = context.container.units.start;

    if let Some(guard) = context.cache.guards.borrow().get(&(base + offset)).copied() {
        return guard;
    }

    let units = &context.model.units[context.container.units.clone()];
    let end = (offset..units.len())
        .find(|&at| units[at].kind == UnitKind::Guard || !is_binding(&units[at]))
        .unwrap_or(units.len());
    let guard = units
        .get(end)
        .filter(|unit| unit.kind == UnitKind::Guard)
        .map(|_| end);

    // Each binding on the way down has the same guard below it.
    context
        .cache
        .guards
        .borrow_mut()
        .extend((offset..end).map(|at| (base + at, guard)));

    guard
}

/// The offset of the first check at or below an offset of the container, past bindings alone, as `guard_below` finds a guard.
#[must_use]
pub fn check_below(context: &ClaimContext, offset: usize) -> Option<usize> {
    let base = context.container.units.start;

    if let Some(check) = context.cache.checks.borrow().get(&(base + offset)).copied() {
        return check;
    }

    let units = &context.model.units[context.container.units.clone()];
    let end = (offset..units.len())
        .find(|&at| is_check(context, at) || !is_binding(&units[at]))
        .unwrap_or(units.len());
    let check = (end < units.len() && is_check(context, end)).then_some(end);

    // Each binding on the way down has the same check below it.
    context
        .cache
        .checks
        .borrow_mut()
        .extend((offset..end).map(|at| (base + at, check)));

    check
}

// A comment travels with the statement below it and starts a new chain even between checks.
fn starts_stanza(context: &ClaimContext, assertions: bool) -> bool {
    let offset = context.offset;

    if is_check(context, offset) && is_check(context, offset + 1) && !context.gap().has_comment {
        return false;
    }

    check_below(context, offset + 1).is_some_and(|first| {
        checked_stanza(context, first).0 == offset + 1 && asserts_only(context, first) == assertions
    })
}

/// Tells whether a gap lies above or below a chain with a guard and the bindings it checks.
#[must_use]
pub fn borders_checked_stanza(context: &ClaimContext) -> bool {
    let offset = context.offset;

    context.container.kind == ContainerKind::Block
        && (starts_stanza(context, false)
            || (is_check(context, offset)
                && !chains(context).asserts_only[offset]
                && (!is_check(context, offset + 1) || context.gap().has_comment)))
}

/// Tells whether a gap lies above a chain of narrowing assertions with no guard and the bindings it checks.
#[must_use]
pub fn starts_assertion_stanza(context: &ClaimContext) -> bool {
    context.container.kind == ContainerKind::Block && starts_stanza(context, true)
}

/// The most units a loose run holds before a gather rule gathers it, the default of the C# option `stanza_max_loose_run_size`.
pub const MAX_LOOSE_RUN_SIZE: usize = 3;

/// Tells whether a gap lies inside a loose run of more than `MAX_LOOSE_RUN_SIZE` single-line units that `joins` takes,
/// each two parted by blank lines alone that no rule keeps, no rule would write back and no comment silences `name` at.
/// A unit tight against a neighbor stays out, so the blank line that sets that group apart stays,
/// and a gap that a `Separate` rule would fill counts as blank, so a unit beside it still joins.
#[must_use]
pub fn in_long_loose_run(context: &ClaimContext, name: &str, joins: fn(&Unit) -> bool) -> bool {
    let units = &context.model.units[context.container.units.clone()];
    let gaps = &context.model.gaps[context.container.gaps.clone()];

    let is_loose = |offset: usize| {
        let (gap, at) = (&gaps[offset], context.at(offset).gathered());
        let spoken_for = gap.blank_lines.end..=units[offset + 1].first_line;

        !gap.blank_lines.is_empty()
            && !gap.has_comment
            && at.keeping_rule().is_none()
            && !at.asks_for_line(None)
            && !context.suppressions.silences(name, &spoken_for)
    };

    let is_apart = |offset: usize| {
        let at = context.at(offset).gathered();

        at.keeping_rule().is_none() && (gaps[offset].is_blank || at.asks_for_line(None))
    };

    let is_candidate = |index: usize| {
        let unit = &units[index];

        joins(unit)
            && !unit.is_multi_line()
            && (index == 0 || is_apart(index - 1))
            && (index + 1 == units.len() || is_apart(index))
    };

    let offset = context.offset;

    if !(is_loose(offset) && is_candidate(offset) && is_candidate(offset + 1)) {
        return false;
    }

    let (mut first, mut last) = (offset, offset + 1);

    while last - first < MAX_LOOSE_RUN_SIZE
        && first > 0
        && is_loose(first - 1)
        && is_candidate(first - 1)
    {
        first -= 1;
    }

    while last - first < MAX_LOOSE_RUN_SIZE
        && last + 1 < units.len()
        && is_loose(last)
        && is_candidate(last + 1)
    {
        last += 1;
    }

    last - first + 1 > MAX_LOOSE_RUN_SIZE
}

/// The stanza above a jump starts at the beginning of the block or after the nearest gap that stays or becomes blank.
/// A line a `Keep` rule removes does not count.
/// A line added in this pass counts like an existing blank line, even above an earlier jump.
#[must_use]
pub fn separates_jump(context: &ClaimContext, name: &str, is_judged: fn(&Unit) -> bool) -> bool {
    if context.container.kind != ContainerKind::Block || !is_judged(context.following()) {
        return false;
    }

    let key = (context.container.gaps.start, context.reading_group);
    let starts = &context.cache.starts;

    // Fill the starts in order. An earlier gap may ask this rule again and fill the same prefix.
    loop {
        let (offset, start) = {
            let mut starts = starts.borrow_mut();
            let known = starts.entry(key).or_insert_with(|| vec![0]);
            if let Some(&start) = known.get(context.offset) {
                return jump_needs_line(context, start);
            }

            (known.len() - 1, known[known.len() - 1])
        };

        let at = context.at(offset);
        let own = is_judged(at.following()) && jump_needs_line(&at, start);
        let stays_blank = at.gap().is_blank && at.keeping_rule().is_none();
        let next = if stays_blank || at.gap_takes_line(Some((name, own))) {
            offset + 1
        } else {
            start
        };

        let mut starts = starts.borrow_mut();
        let known = starts.get_mut(&key).expect("the block has a start");

        if known.len() == offset + 1 {
            known.push(next);
        }
    }
}

/// Judges the stanza starting at `start` above a jump, including an earlier jump whose gap another claim predicts.
#[must_use]
pub fn jump_needs_line(context: &ClaimContext, start: usize) -> bool {
    let units = &context.model.units[context.container.units.clone()];
    let multiline = context.previous().last_line > units[start].first_line;
    let mode = context.model.return_gaps;

    if mode == ReturnGaps::Multiline {
        return multiline;
    }

    let jump = facts_at(context, context.offset + 1);
    let Some(ReturnGap::Value {
        name,
        reads: returned,
    }) = jump.return_gap.as_deref()
    else {
        return multiline;
    };

    let mut stanza = start..=context.offset;
    if multiline {
        let (ReturnGaps::Unrelated, Some(name)) = (mode, name) else {
            return true;
        };

        return stanza.any(|offset| {
            units[offset].is_multi_line()
                || !matches!(
                    facts_at(context, offset).return_gap.as_deref(),
                    Some(ReturnGap::Statement { receiver: Some(receiver), .. }) if receiver == name
                )
        });
    }

    // Several statements may share the one line.
    !stanza.any(|offset| {
        let facts = facts_at(context, offset);
        let reads = match facts.return_gap.as_deref() {
            Some(ReturnGap::Statement { reads, .. } | ReturnGap::Value { reads, .. }) => reads,
            _ => &facts.reads,
        };
        facts
            .binds
            .iter()
            .chain(reads)
            .any(|path| returned.iter().any(|value| related_paths(path, value)))
    })
}

// A shorter path must end at a segment boundary, so `order.id` and `order.identifier` stay apart.
fn related_paths(one: &str, other: &str) -> bool {
    let (short, long) = if one.len() <= other.len() {
        (one, other)
    } else {
        (other, one)
    };
    long.strip_prefix(short)
        .is_some_and(|rest| rest.is_empty() || rest.starts_with('.'))
}

/// The facts of the unit at an offset of the container of a gap.
#[must_use]
pub fn facts_at<'a>(context: &ClaimContext<'a>, offset: usize) -> &'a Facts {
    context.model.facts(context.container.units.start + offset)
}

/// Tells whether an enabled rule is on in this run.
#[must_use]
pub fn is_enabled(context: &ClaimContext, name: &str) -> bool {
    context.rules.iter().any(|rule| rule.name == name)
}

/// Tells whether a `Separate` rule asks for this gap, whether or not it holds a blank line, and no comment silences it.
/// A keeping rule that never removes a blank line another rule asks for reads it, and it reads no `Keep` rule, so it never calls itself.
#[must_use]
pub fn separator_asks(context: &ClaimContext) -> bool {
    !context.gap().is_joined
        && !tight_inside(context)
        && context
            .rules
            .iter()
            .find(|rule| rule.role == Role::Separate && (rule.claim)(context))
            .is_some_and(|rule| !context.silences_separate(rule))
}

/// Tells whether a unit opens a stanza of its own: it opens its body, or the gap above it holds a blank line that no `Keep` rule removes,
/// or a `Separate` rule writes one there in this pass. A rule that keeps a lone unit with the unit below asks this of the unit above its gap.
#[must_use]
pub fn stands_alone(context: &ClaimContext) -> bool {
    if context.offset == 0 {
        return true;
    }

    let above = context.at(context.offset - 1);

    (above.gap().is_blank && above.keeping_rule().is_none()) || above.gap_takes_line(None)
}

/// Tells whether a keeping rule joins a gap of a run, where `links` tells whether a gap joins its two units into one run.
/// A section is the units of a run with no blank line between them. The rule claims a gap inside a section,
/// and a blank gap unless both sections beside it hold two units, or a lone unit stands between two such sections.
/// Joining only grows a section, so a gap the rule leaves stays left in the next pass.
#[must_use]
pub fn joins_sections(context: &ClaimContext, links: fn(&ClaimContext) -> bool) -> bool {
    let offset = context.offset;
    let gaps = context.container.gaps.len();

    if !links(context) {
        return false;
    }

    if !context.gap().is_blank {
        return true;
    }

    let tight = |gap: usize| {
        let at = context.at(gap);

        links(&at) && !at.gap().is_blank
    };

    let apart = |gap: usize| {
        let at = context.at(gap);

        links(&at) && at.gap().is_blank
    };

    // The section above holds two units when the gap above this one is tight, and the one below when the gap below is.
    let above_is_long = offset > 0 && tight(offset - 1);
    let below_is_long = offset + 1 < gaps && tight(offset + 1);

    // A lone unit stands between two long sections when the gap past it is blank and the gap past that is tight.
    let above_is_wedged = !above_is_long && offset > 1 && apart(offset - 1) && tight(offset - 2);
    let below_is_wedged =
        !below_is_long && offset + 2 < gaps && apart(offset + 1) && tight(offset + 2);

    let keeps = (above_is_long && below_is_long)
        || (above_is_wedged && below_is_long)
        || (below_is_wedged && above_is_long);

    !keeps
}
