//! The blank-line reset of `format --reset`: every blank line goes, but one beside a comment line or between two imports.
//!
//! The language reads the model of the text, the lines inside its multi-line strings, such as a raw string,
//! because a whitespace line there is text, and the gaps its formatter sorts by group, such as Rust's `mod` declarations.
//! Nothing else about the language reaches this module.

use std::collections::HashSet;
use std::ops::Range;

use crate::model::{Model, UnitKind};
use crate::source::LineClass;

/// What a language reads of a text for its reset, beside the model.
#[derive(Debug, Default)]
pub struct ResetFacts {
    /// The lines inside the multi-line strings.
    pub in_strings: Vec<Range<usize>>,

    /// The last line of a unit and the first line of the next one, where the formatter sorts each group
    /// that blank lines part, as it sorts imports.
    pub kept_gaps: Vec<(usize, usize)>,
}

/// Removes every blank line of a text that lies outside a string and outside the `left_alone` lines of the model,
/// but one beside a line that holds only comments, between two imports of one body, or in one of the kept gaps.
///
/// A run at the start or the end of the text keeps nothing, and every other line stays as written, its ending included.
#[must_use]
pub fn reset_blank_lines(text: &str, model: &Model, facts: &ResetFacts) -> String {
    let (mark, body) = match text.strip_prefix('\u{feff}') {
        Some(body) => ("\u{feff}", body),
        None => ("", text),
    };

    let lines: Vec<&str> = body.split_inclusive('\n').collect();
    let count = lines.len().min(model.lines.len());
    let in_string = mark_lines(&facts.in_strings, count);
    let left_alone = mark_lines(&model.left_alone, count);
    let is_comment = |line: usize| model.lines[line] == LineClass::Comment;
    let mut gaps = read_import_gaps(model);

    gaps.extend(facts.kept_gaps.iter().copied());

    let is_blank = |line: usize| model.lines[line] == LineClass::Blank && !in_string[line];
    let mut removed = vec![false; lines.len()];
    let mut line = 0;

    while line < count {
        if !is_blank(line) {
            line += 1;
            continue;
        }

        let start = line;

        while line < count && is_blank(line) {
            line += 1;
        }

        if left_alone[start..line].contains(&true) {
            continue;
        }

        let keeps = start > 0
            && line < count
            && (is_comment(start - 1) || is_comment(line) || gaps.contains(&(start - 1, line)));

        // A run keeps its last line, so the line that touches the code below stays where it was.
        let end = if keeps { line - 1 } else { line };

        removed[start..end].fill(true);
    }

    let kept: String = lines
        .iter()
        .zip(&removed)
        .filter(|(_, removed)| !**removed)
        .map(|(line, _)| *line)
        .collect();

    format!("{mark}{kept}")
}

// One flag for each line, set for the lines the ranges cover, so a run is judged in time linear in its length.
fn mark_lines(ranges: &[Range<usize>], count: usize) -> Vec<bool> {
    let mut marked = vec![false; count];

    for range in ranges {
        let end = range.end.min(count);

        marked[range.start.min(end)..end].fill(true);
    }

    marked
}

// The last line of each import that another import of its body follows, and the first line of that one.
fn read_import_gaps(model: &Model) -> HashSet<(usize, usize)> {
    model
        .containers
        .iter()
        .filter(|container| container.kind.holds_siblings())
        .flat_map(|container| model.units[container.units.clone()].windows(2))
        .filter(|pair| pair[0].kind == UnitKind::Import && pair[1].kind == UnitKind::Import)
        .map(|pair| (pair[0].last_line, pair[1].first_line))
        .collect()
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::model::{ContainerKind, Unit};
    use crate::read::add_siblings;
    use crate::source::Source;

    // A toy language: a line that starts with `#` is a comment, and a line that starts with `use` is an import.
    fn reset(text: &str) -> String {
        reset_with(text, ResetFacts::default(), &[])
    }

    fn reset_with(text: &str, facts: ResetFacts, left_alone: &[Range<usize>]) -> String {
        let body = text
            .strip_prefix('\u{feff}')
            .unwrap_or(text)
            .replace("\r\n", "\n");
        let mut source = Source::new(&body);
        let mut offset = 0;
        let mut units = Vec::new();
        let mut comments = angle_comments(&body);

        for (index, line) in body.split_inclusive('\n').enumerate() {
            let content = line.trim_end_matches('\n');

            if content.starts_with('#') {
                comments.push(offset..offset + content.len());
            } else if !content.trim().is_empty() {
                units.push(Unit {
                    kind: if content.starts_with("use") {
                        UnitKind::Import
                    } else {
                        UnitKind::Other
                    },
                    first_line: index,
                    last_line: index,
                    run_length: 1,
                    key: 0,
                });
            }

            offset += line.len();
        }

        source.mark_comments(comments.into_iter().map(|range| (range, true)).collect());
        let mut model = Model {
            lines: source.classes().to_vec(),
            left_alone: left_alone.to_vec(),
            ..Model::default()
        };

        add_siblings(&mut model, &source, units, ContainerKind::Block);
        reset_blank_lines(text, &model, &facts)
    }

    // The byte ranges of the parts of a text between `<` and `>`, which the toy language reads as block comments.
    fn angle_comments(text: &str) -> Vec<Range<usize>> {
        text.match_indices('<')
            .map(|(start, _)| start..start + text[start..].find('>').unwrap() + 1)
            .collect()
    }

    #[test]
    fn a_line_of_comments_alone_is_a_comment_line() {
        let text = "a\n\n<one> <two>\n\nb\n";
        assert_eq!(reset(text), text);
        let spanning = "a\n\n<one\ntwo> <three\nfour>\n\nb\n";
        assert_eq!(reset(spanning), spanning);
    }

    #[test]
    fn the_later_lines_of_a_comment_after_code_are_no_comment_lines() {
        let text = "a <one\ntwo>\n\nb\n<three\nfour> c\n\nd\n";
        assert_eq!(reset(text), "a <one\ntwo>\nb\n<three\nfour> c\nd\n");

        let joined = "a <one> <two\nthree>\n\nb\n\n<c\nd> <e> f\n";
        assert_eq!(reset(joined), "a <one> <two\nthree>\nb\n<c\nd> <e> f\n");
    }

    #[test]
    fn every_blank_line_between_code_lines_goes() {
        assert_eq!(reset("a\n\n\nb\n\nc\n"), "a\nb\nc\n");
    }

    #[test]
    fn one_blank_line_stays_above_and_below_a_comment_line() {
        assert_eq!(reset("a\n\n\n# note\n\n\nb\n"), "a\n\n# note\n\nb\n");
    }

    #[test]
    fn a_blank_line_between_two_comment_lines_stays() {
        assert_eq!(reset("# one\n\n# two\na\n"), "# one\n\n# two\na\n");
    }

    #[test]
    fn a_comment_that_touches_the_code_below_gets_no_blank_line() {
        assert_eq!(reset("a\n# note\nb\n"), "a\n# note\nb\n");
    }

    #[test]
    fn one_blank_line_stays_between_two_imports() {
        assert_eq!(
            reset("use a\n\n\nuse b\nuse c\n\nx\n"),
            "use a\n\nuse b\nuse c\nx\n"
        );
    }

    #[test]
    fn blank_lines_at_the_start_and_the_end_go_beside_a_comment_too() {
        assert_eq!(reset("\n\n# head\na\n# foot\n\n\n"), "# head\na\n# foot\n");
        assert_eq!(reset("a\n   "), "a\n");
    }

    #[test]
    fn one_blank_line_stays_in_a_gap_the_language_keeps() {
        assert_eq!(
            reset_with(
                "a\n\n\nb\n\nc\n",
                ResetFacts {
                    kept_gaps: vec![(0, 3)],
                    ..ResetFacts::default()
                },
                &[]
            ),
            "a\n\nb\nc\n"
        );
    }

    #[test]
    fn a_blank_line_inside_a_string_stays() {
        assert_eq!(
            reset_with(
                "a\n\nb\n\nc\n",
                ResetFacts {
                    in_strings: std::iter::once(2..4).collect(),
                    ..ResetFacts::default()
                },
                &[]
            ),
            "a\nb\n\nc\n"
        );
    }

    #[test]
    fn a_run_inside_what_the_formatter_leaves_alone_stays_whole() {
        assert_eq!(
            reset_with(
                "a\n\nb\n\n\nc\n\nd\n",
                ResetFacts::default(),
                std::slice::from_ref(&(2..6))
            ),
            "a\nb\n\n\nc\nd\n"
        );
    }

    #[test]
    fn the_line_endings_and_the_byte_order_mark_stay() {
        assert_eq!(
            reset("\u{feff}\r\na\r\n\r\n# note\r\n\r\n\r\nb\r\n"),
            "\u{feff}a\r\n\r\n# note\r\n\r\nb\r\n"
        );
    }

    #[test]
    fn a_reset_of_its_own_output_changes_nothing() {
        let once = reset("use a\n\n\nuse b\n\nx\n\n\n# note\n\n\ny\n");

        assert_eq!(reset(&once), once);
    }
}
