//! Asks every enabled rule about every gap, and gives each gap to the first rule that wants it.

use std::collections::{BTreeSet, HashMap};

use crate::edit::Edit;
use crate::model::{ContainerKind, Model};
use crate::regions::tight_inside;
use crate::rules::{ClaimContext, Role, Rule};
use crate::runs::RunCache;
use crate::source::LineClass;
use crate::suppress::Suppressions;

/// One report: the rule, the line it points at and the edit that fixes it.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Finding {
    pub rule: &'static str,
    pub message: &'static str,

    /// The line the finding points at, counted from 0.
    pub line: usize,
    pub edit: Edit,
}

/// Finds what the enabled rules report, one finding for each gap that some rule owns.
///
/// A `Keep` rule owns only a gap that holds blank lines and a `Separate` rule only a gap that holds none,
/// and the `Keep` rules are asked first, so they win a gap both kinds want.
/// A `Gather` rule owns a gap with blank lines that no `Keep` rule takes and no `Separate` rule would write back.
/// A `Collapse` rule owns a gap with a run of two or more blank lines that no `Keep` or `Gather` rule takes.
/// Among rules of one role the table order decides.
///
/// A `stanza: ignore` comment silences a rule at a gap. A silenced `Keep` rule hands the gap on, as a C# pragma does,
/// so another rule may remove its blank line; a silenced `Separate` rule leaves the gap as written.
///
/// A container that loses units to a `Remove` rule reports only the removals in that pass.
/// The next pass judges its other gaps without the removed units, so a text settles as it does from the text without them.
/// A gap of another container whose unit below goes in that pass stands above the text below the removal,
/// so a comment that silences its `Collapse` rule speaks for it down to the next line of code, as it does for the removal.
#[must_use]
pub fn find_findings(model: &Model, rules: &[Rule], suppressions: &Suppressions) -> Vec<Finding> {
    let mut findings = Vec::new();

    let cache = RunCache::default();
    let context = |container| ClaimContext {
        cache: &cache,
        reading_group: None,
        model,
        container,
        offset: 0,
        rules,
        suppressions,
        gathering: false,
    };

    let removals: Vec<Vec<Finding>> = model
        .containers
        .iter()
        .map(|container| find_removals(&context(container)))
        .collect();

    // Index each covered line once, keeping the first removal when containers overlap.
    let mut removed = HashMap::new();
    for finding in removals.iter().flatten() {
        if let Edit::DeleteLines { lines } = &finding.edit {
            for line in lines.clone() {
                removed.entry(line).or_insert(lines.end);
            }
        }
    }

    for (container, removals) in model.containers.iter().zip(removals) {
        if removals.is_empty() {
            for offset in 0..container.gaps.len() {
                findings.extend(own_gap(&context(container).at(offset), &removed));
            }
        } else {
            findings.extend(removals);
        }
    }

    let mut attached = None;
    findings.retain(|finding| match finding.edit {
        Edit::InsertBlankLine { before } => {
            let ranges = attached.get_or_insert_with(|| attached_ranges(model));
            let count = ranges.partition_point(|&(first, _)| first < before);

            count == 0 || ranges[count - 1].1 < before
        }
        _ => true,
    });

    drop_conflicts(findings, rules)
}

// A blank line may stand above the first attached unit, but never between it and the node.
// Each start keeps the furthest end seen so far, so the last start above a line answers even for nested ranges.
fn attached_ranges(model: &Model) -> Vec<(usize, usize)> {
    let mut ranges: Vec<_> = model
        .containers
        .iter()
        .filter(|container| container.kind == ContainerKind::Attached)
        .map(|container| {
            let first = model.units[container.units.start].first_line;
            let last = model.units[container.units.end - 1].first_line;

            (first, last)
        })
        .collect();

    ranges.sort_unstable();
    let mut end = 0;

    for (_, last) in &mut ranges {
        end = end.max(*last);
        *last = end;
    }

    ranges
}

/// Keeps the findings whose edits touch no line that the edit of an earlier finding touches, and sorts them top to bottom.
/// A dropped finding waits for the next pass, where the text it judged may be gone.
///
/// Each gap has one owner, so only an edit that reaches past its gap meets another: the removal of an empty region,
/// which meets the edits of the gaps beside it in other containers.
/// The roles go in the order the session asks them, whatever their place in the table: removals, then `Keep`, `Gather`,
/// `Collapse` and `Separate` rules, then rewrites, so the removal wins in any table order.
/// Among the other findings the role ranks first and the table position second.
/// No two of their edits meet, so that ranking is a guard and decides nothing.
#[must_use]
pub fn drop_conflicts(mut findings: Vec<Finding>, rules: &[Rule]) -> Vec<Finding> {
    let rank = |finding: &Finding| {
        let position = rules.iter().position(|rule| rule.name == finding.rule);
        let precedence = position.map_or(usize::MAX, |index| match rules[index].role {
            Role::Remove => 0,
            Role::Keep => 1,
            Role::Gather => 2,
            Role::Collapse => 3,
            Role::Separate => 4,
            Role::Rewrite => 5,
        });

        (precedence, position)
    };
    findings.sort_by_key(|finding| (rank(finding), finding.line));

    let mut inserted = BTreeSet::new();
    let mut deleted = BTreeSet::new();
    let mut replaced = BTreeSet::new();

    findings.retain(|finding| match &finding.edit {
        // A blank line written directly below deleted lines would land where they stood.
        Edit::InsertBlankLine { before } => {
            !deleted.contains(before)
                && !before
                    .checked_sub(1)
                    .is_some_and(|line| deleted.contains(&line))
                && inserted.insert(*before)
        }
        Edit::DeleteLines { lines } => {
            let free = !inserted.contains(&lines.end)
                && lines.clone().all(|line| {
                    !deleted.contains(&line)
                        && !inserted.contains(&line)
                        && !replaced.contains(&line)
                });

            if free {
                deleted.extend(lines.clone());
            }

            free
        }
        Edit::ReplaceLine { line, .. } => !deleted.contains(line) && replaced.insert(*line),
    });

    // Containers nest, so the walk meets findings out of order; the report reads top to bottom.
    findings.sort_by_key(|finding| finding.line);

    findings
}

// The units a removal takes, from the first to the last by offset in their container, and the rule that takes them.
#[derive(Clone, Copy)]
struct Span<'a> {
    first: usize,
    last: usize,
    rule: &'a Rule,
}

// The removals of a container. Each gap a `Remove` rule owns takes the two units beside it.
// A pair of units of the same kinds around a row of removed units goes with them in one deletion,
// when no comment or code stands between and no comment silences the rule at the outer pair, so nested empty regions go in one pass.
fn find_removals(context: &ClaimContext) -> Vec<Finding> {
    let units = &context.model.units[context.container.units.clone()];
    let gaps = &context.model.gaps[context.container.gaps.clone()];
    let mut spans: Vec<Span> = Vec::new();

    for offset in 0..gaps.len() {
        if spans.last().is_some_and(|span| span.last >= offset) {
            continue;
        }

        if let Some(rule) = context.at(offset).removing_rule() {
            spans.push(Span {
                first: offset,
                last: offset + 1,
                rule,
            });
        }
    }

    let clean = |offset: usize| !gaps[offset].is_joined && !gaps[offset].has_comment;

    let wraps = |first: usize, last: usize, rule: &Rule| {
        let line = units[first - 1].first_line;
        let spoken_for = context.suppressions.lead_start(line)..=line;

        units[first - 1].kind == units[first].kind
            && units[last + 1].kind == units[last].kind
            && clean(first - 1)
            && clean(last)
            && !context.suppressions.silences(rule.name, &spoken_for)
    };

    // A row is a run of spans of one rule with a clean gap between each two, as a pair around it holds them.
    // A row that the pair of units around it wraps becomes one span with that pair, and the rows are read again.
    let joins = |spans: &[Span], index: usize| {
        spans[index].first == spans[index - 1].last + 1
            && spans[index].rule.name == spans[index - 1].rule.name
            && clean(spans[index - 1].last)
    };

    let mut start = 0;

    while start < spans.len() {
        let mut end = start;

        while end + 1 < spans.len() && joins(&spans, end + 1) {
            end += 1;
        }

        let (first, last, rule) = (spans[start].first, spans[end].last, spans[start].rule);

        if first > 0 && last + 1 < units.len() && wraps(first, last, rule) {
            let span = Span {
                first: first - 1,
                last: last + 1,
                rule,
            };

            spans.splice(start..=end, [span]);
            start = 0;
        } else {
            start = end + 1;
        }
    }

    // Neighboring spans with no blank line between them go in one deletion, so one blank line stays where they stood,
    // and a blank line between two of them stays, as it does when a hand deletes each.
    let mut merged: Vec<Span> = Vec::new();

    for (index, span) in spans.iter().enumerate() {
        match merged.last_mut() {
            Some(previous) if joins(&spans, index) && !gaps[previous.last].is_blank => {
                previous.last = span.last;
            }
            _ => merged.push(*span),
        }
    }

    // The last span first: a span whose removal leaves only removed lines below it ends the text as well,
    // so it takes the blank lines above it and none of the blank lines the span below takes.
    // The text ends at the closing brace of a body or at the end of the file, past the blank lines below the last unit,
    // and then where the removals below a span start, when they run to that end.
    // A comment below the last unit ends nothing, so no span reaches the end, as when a hand deletes the region above the comment.
    let classes = &context.model.lines;
    let below_last = units
        .last()
        .map_or(classes.len(), |unit| unit.last_line + 1);
    let mut text_end =
        match (below_last..classes.len()).find(|&line| classes[line] != LineClass::Blank) {
            Some(line) if classes[line] == LineClass::Comment => None,
            found => Some(found.unwrap_or(classes.len())),
        };
    let mut findings = Vec::new();

    for (index, span) in merged.iter().enumerate().rev() {
        let follows_span = index > 0 && merged[index - 1].last + 1 == span.first;
        let lines = removed_lines(context, span, text_end, follows_span);

        if Some(lines.end) == text_end {
            text_end = Some(lines.start);
        }

        // The report points at the opening marker, whatever blank lines go with it.
        findings.push(Finding {
            rule: span.rule.name,
            message: span.rule.message,
            line: units[span.first].first_line,
            edit: Edit::DeleteLines { lines },
        });
    }

    findings.reverse();
    findings
}

// The lines of the units of a span and the gaps between them, and the blank lines beside them, so one blank line stays where they stood.
// A span with only blank lines below it up to the closing brace or the end of the file takes them and the blank lines above it,
// so the text ends where the code above ends.
// Otherwise, when a blank line stands directly above the first unit, or that unit opens its body or the file,
// the span takes the blank lines directly below the last unit, whatever stands below them. A comment directly above the first unit keeps both.
// A span that stands above the comment that ends its body or the file, below a blank line under text, takes the blank lines on both sides
// but the last one below, as an enabled rule that collapses blank lines would cut the run a hand leaves to one,
// unless a span directly above takes the blank lines between them.
fn removed_lines(
    context: &ClaimContext,
    span: &Span,
    text_end: Option<usize>,
    follows_span: bool,
) -> std::ops::Range<usize> {
    let units = &context.model.units[context.container.units.clone()];
    let gaps = &context.model.gaps[context.container.gaps.clone()];
    let lines = &context.model.lines;
    let (start, end) = (units[span.first].first_line, units[span.last].last_line + 1);
    let blank = |line: usize| lines.get(line) == Some(&LineClass::Blank);
    let top = (0..start).rev().take_while(|&line| blank(line)).count();

    if let Some(text_end) = text_end
        && (end..text_end).all(blank)
    {
        return start - top..text_end;
    }

    let clear_above =
        start == 0 || blank(start - 1) || (span.first == 0 && opens_body(context.model, start));

    // A gap below the span with code in it holds no blank line that a hand would delete with the span.
    // A span with no gap below it stands above a comment that ends its body or the file, and takes the blank lines above that comment.
    let below = if gaps.get(span.last).is_none_or(|gap| !gap.is_joined) {
        (end..lines.len()).take_while(|&line| blank(line)).count()
    } else {
        0
    };

    // The removal covers the blank lines that a collapse of another container would cut there, so that collapse waits.
    // Blank lines directly below the opening brace or at the start of the file belong to the padding rule, which deletes them all.
    // A language with no such rule keeps the run as a hand leaves it, and so does a comment that silences the rule
    // anywhere the rule reads for that run: in the comments below it, down to the closing brace or the end of the file.
    let below_text =
        start > top && (span.first > 0 || lines[start - top - 1] == LineClass::Comment);
    let collapses = || {
        let read_to = (end + below..lines.len())
            .find(|&line| lines[line] == LineClass::Code)
            .unwrap_or(lines.len());
        context.rules.iter().any(|rule| {
            rule.role == Role::Collapse
                && !context.suppressions.silences(rule.name, &(end..=read_to))
        })
    };

    if top > 0
        && below > 0
        && below_text
        && gaps.get(span.last).is_none()
        && !follows_span
        && collapses()
    {
        start - top..end + below - 1
    } else if clear_above {
        start..end + below
    } else {
        start..end
    }
}

// Tells whether the unit on this line stands directly below the line that opens its body.
fn opens_body(model: &Model, line: usize) -> bool {
    model
        .containers
        .iter()
        .filter(|container| container.kind == ContainerKind::Header)
        .any(|container| {
            let (open, first) = (
                &model.units[container.units.start],
                &model.units[container.units.start + 1],
            );

            first.first_line == line && open.last_line + 1 == line
        })
}

// The first enabled rule of a role that claims a gap and no comment silences, a comment speaking for the gap
// from the end of the lines the rule deletes down to the unit below, or down to `to` when that reaches further.
fn first_unsilenced<'a>(
    context: &ClaimContext<'a>,
    role: Role,
    from: usize,
    to: usize,
) -> Option<&'a Rule> {
    let spoken_for = from..=context.following().first_line.max(to);

    context.rules.iter().find(|rule| {
        rule.role == role
            && (rule.claim)(context)
            && !context.suppressions.silences(rule.name, &spoken_for)
    })
}

// The findings of the rule that owns a gap of a container that loses no unit: one,
// or one for each run of blank lines that a `Collapse` rule cuts.
// `removed` holds the lines that removals of other containers delete in this pass.
fn own_gap(context: &ClaimContext, removed: &HashMap<usize, usize>) -> Vec<Finding> {
    let gap = context.gap();
    let following = context.following().first_line;

    let delete = |rule: &Rule, deleted: Vec<std::ops::Range<usize>>| -> Vec<Finding> {
        deleted
            .into_iter()
            .map(|lines| Finding {
                rule: rule.name,
                message: rule.message,
                line: lines.start,
                edit: Edit::DeleteLines { lines },
            })
            .collect()
    };

    if !gap.blank_lines.is_empty() {
        // A silenced rule hands the gap on, as a C# pragma does.
        if let Some(rule) = context.keeping_rule() {
            return delete(rule, vec![gap.blank_lines.clone()]);
        }

        // A gap that a rule would write back stays blank, so the two never take turns,
        // and so does one that `region-padding = "tight"` leaves to the text.
        if !context.gathered().asks_for_line(None)
            && !tight_inside(context)
            && let Some(rule) =
                first_unsilenced(context, Role::Gather, gap.blank_lines.end, following)
        {
            return delete(rule, vec![gap.blank_lines.clone()]);
        }
    }

    // When a removal takes the unit below, the run stands above the text below the removal,
    // so a comment speaks for it down to the next line of code, as it does for the blank lines the removal leaves.
    let lines = &context.model.lines;
    let read_to = removed.get(&following).map_or(following, |&end| {
        (end..lines.len())
            .find(|&line| lines[line] == LineClass::Code)
            .unwrap_or(lines.len())
    });

    if let Some(last) = gap.extra_blank_lines.last()
        && let Some(rule) = first_unsilenced(context, Role::Collapse, last.end, read_to)
    {
        return delete(rule, gap.extra_blank_lines.clone());
    }

    // A silenced rule that adds a line leaves the gap as written.
    match context.separating_rule(None) {
        Some(rule) if !context.silences_separate(rule) => vec![Finding {
            rule: rule.name,
            message: rule.message,
            line: context.following().first_line,
            edit: Edit::InsertBlankLine {
                before: gap.insert_line,
            },
        }],
        _ => Vec::new(),
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::levels::RuleLevel;
    use crate::model::{ContainerKind, Unit, UnitKind};
    use crate::read::add_siblings;
    use crate::source::Source;

    fn rule(name: &'static str, role: Role) -> Rule {
        Rule {
            name,
            message: "",
            role,
            level: RuleLevel::Minimal,
            claim: |_| true,
        }
    }

    fn unit(line: usize) -> Unit {
        Unit {
            kind: UnitKind::Other,
            first_line: line,
            last_line: line,
            run_length: 1,
            key: 0,
        }
    }

    #[test]
    fn an_insertion_may_stand_above_the_first_attachment_or_below_the_node() {
        let source = Source::new("a\nb\nc\nd\ne\nf\n");
        let mut model = Model::default();
        add_siblings(
            &mut model,
            &source,
            (0..6).map(unit).collect(),
            ContainerKind::Block,
        );

        // Visit the inner range first. Its end must not hide the last line of the outer range.
        for (first, last) in [(2, 3), (1, 4)] {
            add_siblings(
                &mut model,
                &source,
                vec![unit(first), unit(last)],
                ContainerKind::Attached,
            );
        }

        let findings = find_findings(
            &model,
            &[rule("separate", Role::Separate)],
            &Suppressions::none(),
        );
        assert_eq!(
            findings
                .iter()
                .map(|finding| finding.line)
                .collect::<Vec<_>>(),
            [1, 5]
        );
    }

    // Two statements with a blank line between them, and a comment after the second that silences the named rules.
    fn findings(comment: &str, rules: &[Rule]) -> Vec<&'static str> {
        let text = format!("a\n\nb {comment}\n");
        let mut source = Source::new(&text);

        if !comment.is_empty() {
            source.mark_comment(text.find("//").expect("the comment")..text.len() - 1);
        }

        let mut model = Model::default();
        add_siblings(
            &mut model,
            &source,
            vec![unit(0), unit(2)],
            ContainerKind::Block,
        );

        find_findings(&model, rules, &Suppressions::read(&source))
            .iter()
            .map(|finding| finding.rule)
            .collect()
    }

    #[test]
    fn a_silenced_rule_that_removes_blank_lines_hands_the_gap_to_the_next_one() {
        let rules = [rule("first", Role::Keep), rule("second", Role::Keep)];

        assert_eq!(findings("", &rules), ["first"]);
        assert_eq!(findings("// stanza: ignore first", &rules), ["second"]);
        assert!(findings("// stanza: ignore first second", &rules).is_empty());
        assert!(findings("// stanza: ignore", &rules).is_empty());
    }

    #[test]
    fn a_silenced_rule_that_adds_a_line_does_not_hand_the_gap_on() {
        let text = "a\nb // stanza: ignore first\n";
        let mut source = Source::new(text);
        source.mark_comment(text.find("//").expect("the comment")..text.len() - 1);

        let mut model = Model::default();
        add_siblings(
            &mut model,
            &source,
            vec![unit(0), unit(1)],
            ContainerKind::Block,
        );

        let rules = [
            rule("first", Role::Separate),
            rule("second", Role::Separate),
        ];

        assert!(find_findings(&model, &rules, &Suppressions::read(&source)).is_empty());
        assert_eq!(
            find_findings(&model, &rules, &Suppressions::none()).len(),
            1
        );
    }

    #[test]
    fn a_gather_rule_leaves_a_blank_line_that_a_separating_rule_would_write_back() {
        let gather = rule("gather", Role::Gather);

        assert_eq!(findings("", &[gather]), ["gather"]);
        assert!(findings("", &[gather, rule("separate", Role::Separate)]).is_empty());
        assert!(findings("", &[rule("separate", Role::Separate), gather]).is_empty());
        assert_eq!(
            findings(
                "// stanza: ignore separate",
                &[rule("separate", Role::Separate), gather]
            ),
            ["gather"]
        );
    }

    #[test]
    fn a_gap_a_keep_rule_claims_takes_no_blank_line() {
        let text = "a\nb\n";
        let source = Source::new(text);
        let mut model = Model::default();
        add_siblings(
            &mut model,
            &source,
            vec![unit(0), unit(1)],
            ContainerKind::Block,
        );

        let separate = rule("separate", Role::Separate);
        let none = Suppressions::none();

        assert_eq!(find_findings(&model, &[separate], &none).len(), 1);
        assert!(find_findings(&model, &[separate, rule("keep", Role::Keep)], &none).is_empty());
    }

    // The rules a block of an `a`, any blank lines given, a comment line and a `b` reports, with a keeper first.
    fn findings_beside_a_comment(blank: &str) -> Vec<&'static str> {
        let text = format!("a\n{blank}// note\nb\n");
        let mut source = Source::new(&text);
        let start = text.find("//").expect("the comment");
        source.mark_comment(start..start + "// note".len());

        let mut model = Model::default();
        add_siblings(
            &mut model,
            &source,
            vec![unit(0), unit(blank.len() + 2)],
            ContainerKind::Block,
        );

        let rules = [rule("keep", Role::Keep), rule("separate", Role::Separate)];

        find_findings(&model, &rules, &Suppressions::none())
            .iter()
            .map(|finding| finding.rule)
            .collect()
    }

    #[test]
    fn a_keep_rule_leaves_a_gap_that_holds_a_comment_to_its_other_owners() {
        assert_eq!(findings_beside_a_comment(""), ["separate"]);
        assert!(findings_beside_a_comment("\n").is_empty());
    }

    fn finding(rule: &'static str, edit: Edit) -> Finding {
        let line = match &edit {
            Edit::InsertBlankLine { before } => *before,
            Edit::DeleteLines { lines } => lines.start,
            Edit::ReplaceLine { line, .. } => *line,
        };

        Finding {
            rule,
            message: "",
            line,
            edit,
        }
    }

    #[test]
    fn the_earlier_role_keeps_a_line_both_edits_touch_in_any_table_order() {
        let rules = [rule("first", Role::Remove), rule("second", Role::Separate)];

        let kept = drop_conflicts(
            vec![
                finding("second", Edit::InsertBlankLine { before: 2 }),
                finding("first", Edit::DeleteLines { lines: 1..3 }),
                finding("second", Edit::InsertBlankLine { before: 5 }),
            ],
            &rules,
        );

        assert_eq!(
            kept.iter().map(|finding| &finding.edit).collect::<Vec<_>>(),
            [
                &Edit::DeleteLines { lines: 1..3 },
                &Edit::InsertBlankLine { before: 5 }
            ]
        );

        // The `Keep` rule goes before the `Separate` rule, either way round in the table.
        let conflicting = || {
            vec![
                finding("second", Edit::InsertBlankLine { before: 2 }),
                finding("first", Edit::DeleteLines { lines: 1..3 }),
            ]
        };

        let keep_first = [rule("first", Role::Keep), rule("second", Role::Separate)];
        let separate_first = [rule("second", Role::Separate), rule("first", Role::Keep)];

        for rules in [keep_first, separate_first] {
            let kept = drop_conflicts(conflicting(), &rules);

            assert_eq!(kept.len(), 1);
            assert_eq!(kept[0].rule, "first");
        }
    }

    #[test]
    fn a_removal_keeps_a_line_it_touches_wherever_its_rule_stands_in_the_table() {
        let rules = [rule("first", Role::Separate), rule("second", Role::Remove)];

        let kept = drop_conflicts(
            vec![
                finding("first", Edit::InsertBlankLine { before: 2 }),
                finding("second", Edit::DeleteLines { lines: 1..3 }),
            ],
            &rules,
        );

        assert_eq!(kept.len(), 1);
        assert_eq!(kept[0].rule, "second");
    }

    #[test]
    fn a_blank_line_directly_below_deleted_lines_waits_for_the_next_pass() {
        let rules = [rule("first", Role::Remove), rule("second", Role::Separate)];

        let kept = drop_conflicts(
            vec![
                finding("first", Edit::DeleteLines { lines: 1..3 }),
                finding("second", Edit::InsertBlankLine { before: 3 }),
            ],
            &rules,
        );

        assert_eq!(kept.len(), 1);
        assert_eq!(kept[0].rule, "first");
    }

    #[test]
    fn a_rewrite_of_a_deleted_line_waits_and_the_rest_read_top_to_bottom() {
        let rules = [rule("first", Role::Remove), rule("second", Role::Rewrite)];
        let rewrite = |line| Edit::ReplaceLine {
            line,
            text: String::new(),
        };

        let kept = drop_conflicts(
            vec![
                finding("second", rewrite(7)),
                finding("second", rewrite(2)),
                finding("first", Edit::DeleteLines { lines: 1..3 }),
            ],
            &rules,
        );

        assert_eq!(
            kept.iter().map(|finding| finding.line).collect::<Vec<_>>(),
            [1, 7]
        );
    }

    // The lines a `Remove` rule deletes in a block of an `a`, an empty pair of markers and a `b`.
    fn removed(text: &str, units: Vec<Unit>) -> Vec<Edit> {
        let source = Source::new(text);
        let mut model = Model {
            lines: source.classes().to_vec(),
            ..Model::default()
        };
        add_siblings(&mut model, &source, units, ContainerKind::Block);

        let pair = Rule {
            claim: |context| {
                context.previous().kind == UnitKind::RegionOpen
                    && context.following().kind == UnitKind::RegionClose
            },
            ..rule("pair", Role::Remove)
        };

        find_findings(&model, &[pair], &Suppressions::none())
            .into_iter()
            .map(|finding| finding.edit)
            .collect()
    }

    fn marker(line: usize, kind: UnitKind) -> Unit {
        Unit { kind, ..unit(line) }
    }

    #[test]
    fn a_removal_below_a_blank_line_takes_the_blank_lines_below_it_too() {
        let units = vec![
            unit(0),
            marker(2, UnitKind::RegionOpen),
            marker(3, UnitKind::RegionClose),
            unit(6),
        ];

        assert_eq!(
            removed("a\n\nr\ne\n\n\nb\n", units),
            [Edit::DeleteLines { lines: 2..6 }]
        );
    }

    #[test]
    fn a_removal_below_a_unit_keeps_the_blank_lines_below_it() {
        let units = vec![
            unit(0),
            marker(1, UnitKind::RegionOpen),
            marker(2, UnitKind::RegionClose),
            unit(4),
        ];

        assert_eq!(
            removed("a\nr\ne\n\nb\n", units),
            [Edit::DeleteLines { lines: 1..3 }]
        );
    }

    #[test]
    fn a_removal_that_ends_the_file_takes_the_blank_lines_above_it() {
        let units = vec![
            unit(0),
            marker(3, UnitKind::RegionOpen),
            marker(4, UnitKind::RegionClose),
        ];

        assert_eq!(
            removed("a\n\n\nr\ne\n", units),
            [Edit::DeleteLines { lines: 1..5 }]
        );
    }
}
