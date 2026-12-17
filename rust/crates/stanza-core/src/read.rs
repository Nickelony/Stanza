//! Builds the containers, units and gaps of the model from the units a language's reader found.
//!
//! The reader of a language walks its own syntax tree and decides what a unit is and where a body starts and ends.
//! It hands over the units in order, and this module reads the gaps between them, the same way for every language.

use std::ops::Range;

use crate::model::{Container, ContainerKind, Gap, LeadComment, Model, Unit, UnitKind};
use crate::source::{LineClass, Source};

/// Tells every unit of a row of one kind and key the length of the whole row.
pub fn set_run_lengths(units: &mut [Unit]) {
    let mut start = 0;

    while start < units.len() {
        let (kind, key) = (units[start].kind, units[start].key);

        let length = units[start..]
            .iter()
            .take_while(|unit| unit.kind == kind && unit.key == key)
            .count();

        for unit in &mut units[start..start + length] {
            unit.run_length = length;
        }

        start += length;
    }
}

/// Adds the container of a list of sibling units, with the gaps between them.
/// A list of fewer than two units has no gap, so it adds nothing.
pub fn add_siblings(model: &mut Model, source: &Source, units: Vec<Unit>, kind: ContainerKind) {
    add_attached_siblings(model, source, units, kind, &[]);
}

/// Adds the container of a list of sibling units whose doc comments or attributes stand above them,
/// as `add_siblings` does. `attached` holds, for each unit that has them, the line where the first of them starts
/// and the line where the rest of the unit starts.
/// A gap ends above them, so the blank lines below them belong to the container that holds them and the unit.
pub fn add_attached_siblings(
    model: &mut Model,
    source: &Source,
    units: Vec<Unit>,
    kind: ContainerKind,
    attached: &[(usize, usize)],
) {
    let gaps = units
        .windows(2)
        .map(|pair| {
            let (previous, following) = (&pair[0], &pair[1]);

            let start = attached
                .iter()
                .find(|&&(first, rest)| {
                    previous.last_line < first
                        && first < following.first_line
                        && following.first_line <= rest
                })
                .map_or(following.first_line, |&(first, _)| first);

            read_unit_gap(source, previous, following, start)
        })
        .collect();

    add_container(model, kind, units, gaps);
}

/// Adds the header and footer containers of a body: the gap below its opening line and the gap above its closing line.
/// The lines are those of the brace or keyword that opens and closes the body, and `close_kind` is the kind of the closing line.
/// A body with no unit adds nothing.
pub fn add_edges(
    model: &mut Model,
    source: &Source,
    units: &[Unit],
    open_line: usize,
    close_line: usize,
    close_kind: UnitKind,
) {
    let (Some(first), Some(last)) = (units.first(), units.last()) else {
        return;
    };

    let open = delimiter(open_line, UnitKind::Delimiter);
    let close = delimiter(close_line, close_kind);

    let header_gap = read_edge_gap(source, &open, first, Edge::Header);

    add_container(
        model,
        ContainerKind::Header,
        vec![open, *first],
        vec![header_gap],
    );

    let footer_gap = read_edge_gap(source, last, &close, Edge::Footer);

    add_container(
        model,
        ContainerKind::Footer,
        vec![*last, close],
        vec![footer_gap],
    );
}

fn delimiter(line: usize, kind: UnitKind) -> Unit {
    Unit {
        kind,
        first_line: line,
        last_line: line,
        run_length: 1,
        key: 0,
    }
}

/// Adds the footer container of a body that holds comments and no unit: the gap from its last comment to its closing line.
/// The lines from the opening line to that comment get a gap that holds only the runs of extra blank lines,
/// so the rule that collapses blank lines reads them in the same pass as the padding rule reads the footer.
///
/// The blank lines below the opening line stay, as StyLua keeps them, so the body gets no header container.
/// A body whose lines hold no comment of their own, or any code, adds nothing.
pub fn add_comment_only_footer(
    model: &mut Model,
    source: &Source,
    open_line: usize,
    close_line: usize,
    close_kind: UnitKind,
) {
    let open = delimiter(open_line, UnitKind::Delimiter);
    let close = delimiter(close_line, close_kind);

    if is_joined_by_line(source, &open, &close) {
        return;
    }

    let between = read_between(source, &open, &close);

    if between.has_code || !between.has_comment {
        return;
    }

    let Some(end_line) = between
        .lines
        .clone()
        .rfind(|&line| source.class(line) == LineClass::Comment)
    else {
        return;
    };

    // The last comment starts where the lines it continues start.
    let mut start_line = end_line;

    while start_line > between.lines.start && source.continues_comment(start_line) {
        start_line -= 1;
    }

    let last = Unit {
        first_line: start_line,
        last_line: end_line,
        ..delimiter(start_line, UnitKind::Other)
    };

    let gap = read_edge_gap(source, &last, &close, Edge::Footer);

    add_container(model, ContainerKind::Footer, vec![last, close], vec![gap]);
    add_run_gap(model, source, open, start_line);
}

/// Adds the header and footer containers of a body that holds comments and no unit, as `add_edges` does for a body with units:
/// the gap from the opening line to the first comment, and the gap from the last comment to the closing line.
///
/// The comments stand in for the first and last unit. The lines between them get a gap that holds only the runs of extra blank lines,
/// so the rule that collapses blank lines cuts each run to one and no padding rule deletes any, as between the units of a body.
/// A body whose lines hold no comment of their own, or any code, or whose opening line ends with a comment, adds nothing.
pub fn add_comment_only_edges(
    model: &mut Model,
    source: &Source,
    open_line: usize,
    close_line: usize,
) {
    if source.has_trailing_comment(open_line) {
        return;
    }

    let open = delimiter(open_line, UnitKind::Delimiter);
    let close = delimiter(close_line, UnitKind::Delimiter);
    let between = read_between(source, &open, &close);

    if between.has_code || !between.has_comment {
        return;
    }

    let comments: Vec<usize> = between
        .lines
        .filter(|&line| source.class(line) == LineClass::Comment)
        .collect();

    let (Some(&first_line), Some(&end_line)) = (comments.first(), comments.last()) else {
        return;
    };

    // The last comment starts where the lines it continues start.
    let mut start_line = end_line;

    while start_line > first_line && source.continues_comment(start_line) {
        start_line -= 1;
    }

    let first = Unit {
        kind: UnitKind::Other,
        first_line,
        last_line: first_line,
        run_length: 1,
        key: 0,
    };
    let last = Unit {
        first_line: start_line,
        last_line: end_line,
        ..first
    };

    let header_gap = read_edge_gap(source, &open, &first, Edge::Header);
    let footer_gap = read_edge_gap(source, &last, &close, Edge::Footer);

    add_container(
        model,
        ContainerKind::Header,
        vec![open, first],
        vec![header_gap],
    );
    add_container(
        model,
        ContainerKind::Footer,
        vec![last, close],
        vec![footer_gap],
    );

    add_run_gap(model, source, first, start_line);
}

/// Adds the footer container of a file whose last unit stands above comments: the gap from that unit to the last comment.
/// A file with no unit gets the gap from the text above its last comment, as `add_file_top` reads it, to that comment instead.
///
/// The gap holds only the runs of extra blank lines, so the rule that collapses blank lines reads it and no padding rule deletes any.
/// The blank lines below the last comment stay out of it, and a file that ends with its last unit adds nothing.
pub fn add_file_footer(model: &mut Model, source: &Source, units: &[Unit]) {
    let Some(mut close_line) =
        (0..source.line_count()).rfind(|&line| source.class(line) != LineClass::Blank)
    else {
        return;
    };

    let floor = units.last().map_or(0, |last| last.last_line);

    // The close stands on the first line of the last comment, so a block comment over several lines keeps its own lines.
    while close_line > floor && source.continues_comment(close_line) {
        close_line -= 1;
    }

    let last = match units.last() {
        Some(last) => *last,
        None => {
            let Some(top) = text_above(source, close_line) else {
                return;
            };

            top
        }
    };

    add_run_gap(model, source, last, close_line);
}

/// The first run of plain comments above an import, keeping lines joined by a block comment together.
/// A comment that leads the item ends the header above the whole block.
pub fn plain_header(
    source: &Source,
    lines: Range<usize>,
    plain: impl Fn(&str) -> bool,
) -> Range<usize> {
    let start = lines
        .clone()
        .find(|&line| source.class(line) != LineClass::Blank)
        .unwrap_or(lines.end);
    let mut end = start;

    while end < lines.end && source.class(end) == LineClass::Comment {
        let span = source.comment_span(end);

        if span.end > lines.end
            || !source
                .comments_in(span.clone())
                .iter()
                .all(|comment| plain(&comment.text))
        {
            break;
        }

        end = span.end;
    }

    start..end
}

/// Adds the container of the text above the first unit of a file that has no header, the unit starting at `end_line`:
/// the gap from that text to the unit, or to the doc comments and attributes of the unit when it has any.
///
/// The text is the first line that is not blank, and every line down to the last one with code, such as a shebang or an inner attribute.
/// The gap holds only the runs of extra blank lines, as the footer of a file does, so the comments keep their blank lines and lose the extra ones.
pub fn add_file_top(model: &mut Model, source: &Source, end_line: usize) {
    if let Some(top) = text_above(source, end_line) {
        add_run_gap(model, source, top, end_line);
    }
}

// The text above a line: from the first line that is not blank down to the last line with code above it, or that first line alone.
fn text_above(source: &Source, end_line: usize) -> Option<Unit> {
    let first_line = (0..end_line).find(|&line| source.class(line) != LineClass::Blank)?;
    let last_line = (first_line..end_line)
        .rfind(|&line| source.class(line) == LineClass::Code)
        .unwrap_or(first_line);

    Some(Unit {
        last_line,
        ..delimiter(first_line, UnitKind::Other)
    })
}

/// Adds the footer container from a unit to a later line, such as the line a comment starts on,
/// whose gap holds only the runs of extra blank lines, so only the rule that collapses blank lines reads it.
/// A line at or above the last line of the unit adds nothing.
pub fn add_run_gap(model: &mut Model, source: &Source, previous: Unit, close_line: usize) {
    if close_line <= previous.last_line {
        return;
    }

    let close = delimiter(close_line, UnitKind::Delimiter);
    let between = read_between(source, &previous, &close);

    add_container(
        model,
        ContainerKind::Footer,
        vec![previous, close],
        vec![run_gap(source, &between, close_line)],
    );
}

// A gap that holds no blank line a padding rule deletes, and that no rule separates, since its padding rule keeps it.
fn run_gap(source: &Source, between: &Between, insert_line: usize) -> Gap {
    Gap {
        insert_line,
        lead_comments: Vec::new(),
        has_comment: true,
        is_blank: false,
        is_joined: between.has_code,
        blank_lines: 0..0,
        extra_blank_lines: extra_blank_lines(source, between),
    }
}

fn add_container(model: &mut Model, kind: ContainerKind, units: Vec<Unit>, gaps: Vec<Gap>) {
    if units.len() < 2 {
        return;
    }

    let unit_start = model.units.len();
    let gap_start = model.gaps.len();

    model.units.extend(units);
    model.gaps.extend(gaps);

    model.containers.push(Container {
        kind,
        units: unit_start..model.units.len(),
        gaps: gap_start..model.gaps.len(),
    });
}

// The lines strictly between two units, and what they hold.
struct Between {
    lines: Range<usize>,
    has_comment: bool,
    has_code: bool,
}

fn read_between(source: &Source, previous: &Unit, following: &Unit) -> Between {
    let start = previous.last_line + 1;
    let lines = start..following.first_line.max(start);

    let has_comment = lines
        .clone()
        .any(|line| source.class(line) == LineClass::Comment);

    let has_code = lines
        .clone()
        .any(|line| source.class(line) == LineClass::Code);

    Between {
        lines,
        has_comment,
        has_code,
    }
}

fn joined_gap(following: &Unit) -> Gap {
    Gap {
        insert_line: following.first_line,
        lead_comments: Vec::new(),
        has_comment: false,
        is_blank: false,
        is_joined: true,
        blank_lines: 0..0,
        extra_blank_lines: Vec::new(),
    }
}

// Two units are joined when the second starts on the line the first ends on,
// or inside a comment that began on an earlier line: a blank line there would land inside the comment.
fn is_joined_by_line(source: &Source, previous: &Unit, following: &Unit) -> bool {
    following.first_line <= previous.last_line || source.continues_comment(following.first_line)
}

// The gap between two units, read down to `attached`: the first line of the doc comments and attributes of the unit below,
// or its first line when it has none.
fn read_unit_gap(source: &Source, previous: &Unit, following: &Unit, attached: usize) -> Gap {
    if is_joined_by_line(source, previous, following) {
        return joined_gap(following);
    }

    // The comment lines among the doc comments and attributes travel with the unit, and so do the comments directly above them.
    // The blank lines among them are not the gap's to read.
    let whole = read_between(source, previous, following);
    let between = read_between(
        source,
        previous,
        &Unit {
            first_line: attached,
            ..*following
        },
    );
    let (start, end) = (between.lines.start, between.lines.end);

    // A comment that directly precedes the next unit travels with it, so a blank line goes above the comment.
    // A comment that closes the lines above it, such as a closing region marker, stays with them.
    let mut lead_start = attached;

    while !between.has_code
        && lead_start > start
        && source.class(lead_start - 1) == LineClass::Comment
        && !source.closes_group(lead_start - 1)
    {
        lead_start -= 1;
    }

    let lead_comments = source
        .comments_in(lead_start..following.first_line)
        .iter()
        .filter(|comment| {
            !between.has_code && source.class(comment.first_line) == LineClass::Comment
        })
        .map(|comment| LeadComment {
            line: comment.first_line,
            text: comment.text.clone(),
        })
        .collect();

    // A gap whose walk stops at a closing marker is separated by a blank line anywhere above the marker,
    // so a blank line that stands between the unit above and its closing marker is not written again below the marker.
    let stops_at_close = lead_start > start && source.closes_group(lead_start - 1);
    let is_blank = !between.has_code
        && if stops_at_close {
            (start..lead_start).any(|line| source.class(line) == LineClass::Blank)
        } else {
            lead_start > start && source.class(lead_start - 1) == LineClass::Blank
        };

    let deletable = !whole.has_code && !whole.has_comment && end > start;

    Gap {
        insert_line: lead_start,
        lead_comments,
        has_comment: whole.has_comment || source.has_trailing_comment(previous.last_line),
        is_blank,
        is_joined: whole.has_code,
        blank_lines: if deletable { start..end } else { 0..0 },
        extra_blank_lines: extra_blank_lines(source, &between),
    }
}

// All but the last line of each run of two or more blank lines between two units, so the last stays beside the text below.
fn extra_blank_lines(source: &Source, between: &Between) -> Vec<Range<usize>> {
    let mut runs = Vec::new();

    if between.has_code {
        return runs;
    }

    let mut line = between.lines.start;

    while line < between.lines.end {
        let length = (line..between.lines.end)
            .take_while(|&line| source.class(line) == LineClass::Blank)
            .count();

        if length >= 2 {
            runs.push(line..line + length - 1);
        }

        line += length.max(1);
    }

    runs
}

enum Edge {
    Header,
    Footer,
}

// A header deletes the blank run right below the `{`, and a footer the blank run right above the `}`.
// A comment ends the run, so a blank line beside a comment stays.
fn read_edge_gap(source: &Source, previous: &Unit, following: &Unit, edge: Edge) -> Gap {
    if is_joined_by_line(source, previous, following) {
        return joined_gap(following);
    }

    let between = read_between(source, previous, following);
    let lines = between.lines.clone();

    let blank_lines = if between.has_code {
        0..0
    } else {
        match edge {
            Edge::Header => {
                let count = lines
                    .clone()
                    .take_while(|&line| source.class(line) == LineClass::Blank)
                    .count();

                lines.start..lines.start + count
            }
            Edge::Footer => {
                let count = lines
                    .clone()
                    .rev()
                    .take_while(|&line| source.class(line) == LineClass::Blank)
                    .count();

                lines.end - count..lines.end
            }
        }
    };

    Gap {
        insert_line: following.first_line,
        lead_comments: Vec::new(),
        has_comment: between.has_comment || source.has_trailing_comment(previous.last_line),
        is_blank: !blank_lines.is_empty(),
        is_joined: between.has_code,
        blank_lines,
        extra_blank_lines: extra_blank_lines(source, &between),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn unit(line: usize) -> Unit {
        Unit {
            kind: UnitKind::Other,
            first_line: line,
            last_line: line,
            run_length: 1,
            key: 0,
        }
    }

    // The gap between the first and the last line of a text, with the comments marked.
    fn gap(text: &str) -> Gap {
        let mut source = Source::new(text);
        let mut offset = 0;

        for line in text.split_inclusive('\n') {
            if line.trim_start().starts_with("//") {
                source.mark_comment(offset..offset + line.trim_end().len());
            }

            offset += line.len();
        }

        let last = source.line_count() - 1;

        read_unit_gap(&source, &unit(0), &unit(last), last)
    }

    #[test]
    fn extra_blank_lines_are_all_but_the_last_of_each_run() {
        let gap = gap("a\n\n\n\n// c\n\n\nb\n");

        assert_eq!(gap.extra_blank_lines, [1..3, 5..6]);
        assert!(gap.blank_lines.is_empty());
    }

    #[test]
    fn a_single_blank_line_is_no_extra_blank_line() {
        let gap = gap("a\n\n// c\n\nb\n");

        assert!(gap.extra_blank_lines.is_empty());
    }

    #[test]
    fn a_gap_with_code_has_no_extra_blank_lines() {
        let gap = gap("a\n\n\nx\n\n\nb\n");

        assert!(gap.is_joined);
        assert!(gap.extra_blank_lines.is_empty());
    }
}
