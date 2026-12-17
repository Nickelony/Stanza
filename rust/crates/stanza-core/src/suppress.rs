//! The `stanza:` comments that silence a finding, read from the comment tokens of a file.
//!
//! The scheme is that of the `# noqa` comments of Python Stanza, in the comment syntax of each language:
//!
//! - `// stanza: ignore` silences every finding at the gap above the statement or item it sits on or leads,
//!   and `// stanza: ignore remove-block-padding, separate-declaration-runs` silences the rules it names.
//! - `// stanza: ignore-file` on a line of its own silences every rule for the whole file,
//!   and `// stanza: ignore-file separate-declaration-runs` silences the rules it names.
//!
//! A language writes the same words in its own comments, such as `-- stanza: ignore` in Lua.
//! Only a comment token counts, so the words inside a string or a macro body do nothing.

use std::ops::RangeInclusive;

use crate::regions::Marker;
use crate::source::{LineClass, Source};

const LINE: &str = "ignore";
const FILE: &str = "ignore-file";

/// The rules a comment names, or every rule when it names none.
#[derive(Debug, Clone, PartialEq, Eq)]
enum Names {
    All,
    Some(Vec<String>),
}

impl Names {
    fn covers(&self, rule: &str) -> bool {
        match self {
            Self::All => true,
            Self::Some(names) => names.iter().any(|name| name == rule),
        }
    }
}

/// The silencing comments of a file, by line and for the whole file.
#[derive(Debug, Default, Clone, PartialEq, Eq)]
pub struct Suppressions {
    lines: Vec<(usize, Names)>,
    file: Vec<Names>,

    // True for comment lines that can lead the next unit.
    comment_lines: Vec<bool>,
}

impl Suppressions {
    /// No comment silences anything.
    #[must_use]
    pub fn none() -> Self {
        Self::default()
    }

    /// Reads the `stanza:` comments among the comment tokens of a file.
    ///
    /// A directive stands alone or shares a line with code. A file-wide directive must stand alone.
    #[must_use]
    pub fn read(source: &Source) -> Self {
        let mut found = Self::none();

        found.comment_lines = (0..source.line_count())
            .map(|line| source.class(line) == LineClass::Comment)
            .collect();

        for comment in source.comments().iter().filter(|comment| comment.silences) {
            let Some((word, names)) = directive(&comment.text) else {
                continue;
            };

            if word == FILE {
                if comment.standalone {
                    found.file.push(names);
                }
            } else if word == LINE
                && (comment.standalone || source.class(comment.first_line) == LineClass::Code)
            {
                found.lines.push((comment.first_line, names));
            }
        }

        found
    }

    /// A paired marker leads no other unit. A directive on the marker still speaks for that marker.
    #[must_use]
    pub fn read_with_markers(source: &Source, markers: &[Marker]) -> Self {
        let mut found = Self::read(source);

        for marker in markers {
            if marker.partner.is_some() {
                found.comment_lines[marker.line] = false;
            }

            if let Some((LINE, names)) = marker.directive.as_deref().and_then(directive) {
                found.lines.push((marker.line, names));
            }
        }

        // Marker directives follow the ordinary comments in this list, regardless of line.
        found.lines.sort_by_key(|&(line, _)| line);
        found
    }

    /// Tells whether a comment silences the rule for the whole file.
    #[must_use]
    pub fn silences_file(&self, rule: &str) -> bool {
        self.file.iter().any(|names| names.covers(rule))
    }

    /// The first of the comment lines directly above a line, or the line itself when no comment line stands above it.
    /// A comment there leads the line, so it speaks for the line as a comment that leads a unit does.
    #[must_use]
    pub fn lead_start(&self, line: usize) -> usize {
        let mut start = line;

        while start > 0 && self.comment_lines.get(start - 1).copied().unwrap_or(false) {
            start -= 1;
        }

        start
    }

    /// Tells whether a comment silences the rule at a gap, given the lines the comment may stand on to speak for it:
    /// the lines of the comments that lead the unit below the gap, and the first line of that unit.
    #[must_use]
    pub fn silences(&self, rule: &str, lines: &RangeInclusive<usize>) -> bool {
        let first = self.lines.partition_point(|(line, _)| line < lines.start());
        self.silences_file(rule)
            || self.lines[first..]
                .iter()
                .take_while(|(line, _)| line <= lines.end())
                .any(|(_, names)| names.covers(rule))
    }
}

// Reads `stanza: ignore` or `stanza: ignore-file` and the names after it, from the text of a comment token.
// The markers of the comment are dropped first: `//`, `///`, `//!`, `/*`, `--`, `--[[` and the closers.
fn directive(token: &str) -> Option<(&str, Names)> {
    let first_line = token.lines().next()?;

    let body = first_line
        .trim_start_matches(['/', '*', '!', '-', '[', '=', ' ', '\t'])
        .trim_end_matches(['*', '/', ']', '=', ' ', '\t']);

    let rest = body.strip_prefix("stanza:")?.trim_start();
    let (word, names) = rest.split_once([' ', '\t']).unwrap_or((rest, ""));

    if word != LINE && word != FILE {
        return None;
    }

    let names: Vec<String> = names
        .split([',', ' ', '\t'])
        .filter(|name| !name.is_empty())
        .map(str::to_string)
        .collect();

    Some((
        word,
        if names.is_empty() {
            Names::All
        } else {
            Names::Some(names)
        },
    ))
}

#[cfg(test)]
mod tests {
    use super::*;

    fn read(text: &str, comments: &[(usize, usize)]) -> Suppressions {
        let mut source = Source::new(text);

        for (start, end) in comments {
            source.mark_comment(*start..*end);
        }

        Suppressions::read(&source)
    }

    // The byte range of the first comment that starts with the marker, to the end of its line.
    fn span(text: &str, marker: &str) -> (usize, usize) {
        let start = text.find(marker).expect("the marker is in the text");
        let end = text[start..].find('\n').map_or(text.len(), |n| start + n);

        (start, end)
    }

    #[test]
    fn a_directive_is_read_in_the_comment_syntax_of_each_language() {
        for token in [
            "// stanza: ignore",
            "//stanza: ignore",
            "/// stanza: ignore",
            "/* stanza: ignore */",
            "-- stanza: ignore",
            "--- stanza: ignore",
            "--[[ stanza: ignore ]]",
            "--[==[ stanza: ignore ]==]",
        ] {
            assert_eq!(directive(token), Some((LINE, Names::All)), "{token}");
        }
    }

    #[test]
    fn a_directive_names_rules_by_commas_or_spaces() {
        let (word, names) =
            directive("// stanza: ignore-file a-rule, b-rule  c-rule").expect("reads");

        assert_eq!(word, FILE);
        assert_eq!(
            names,
            Names::Some(vec!["a-rule".into(), "b-rule".into(), "c-rule".into()])
        );
    }

    #[test]
    fn other_comments_are_no_directive() {
        for token in [
            "// stanza ignore",
            "// stanza: ignored",
            "// Stanza: ignore",
            "// see stanza: ignore",
            "// stanza: disable",
            "// stylua: ignore",
            "// rustfmt::skip",
        ] {
            assert_eq!(directive(token), None, "{token}");
        }
    }

    #[test]
    fn a_line_comment_speaks_for_the_lines_it_is_asked_about() {
        let text = "a\nb // stanza: ignore a-rule\nc\n";
        let (start, end) = span(text, "// stanza");
        let found = read(text, &[(start, end)]);

        assert!(found.silences("a-rule", &(1..=1)));
        assert!(!found.silences("b-rule", &(1..=1)));
        assert!(!found.silences("a-rule", &(2..=2)));
    }

    #[test]
    fn a_comment_that_names_no_rule_silences_every_rule() {
        let text = "// stanza: ignore\nb\n";
        let (start, end) = span(text, "// stanza");
        let found = read(text, &[(start, end)]);

        assert!(found.silences("any-rule", &(0..=1)));
    }

    #[test]
    fn a_file_comment_counts_only_on_a_line_of_its_own() {
        let text = "// stanza: ignore-file a-rule\nb // stanza: ignore-file b-rule\n";
        let first = span(text, "// stanza: ignore-file a-rule");
        let second = (
            text.rfind("// stanza").expect("the second comment"),
            text.len() - 1,
        );
        let found = read(text, &[first, second]);

        assert!(found.silences_file("a-rule"));
        assert!(!found.silences_file("b-rule"));
        assert!(found.silences("a-rule", &(5..=5)));
    }

    #[test]
    fn adjacent_comments_make_a_comment_line_but_neither_stands_alone() {
        for directive in ["/* stanza: ignore */", "/* stanza: ignore-file */"] {
            let text = format!("/* a */ {directive}\nb\n");
            let mut source = Source::new(&text);
            source.mark_comments(vec![(8..8 + directive.len(), true), (0..7, true)]);

            assert_eq!(source.class(0), LineClass::Comment);
            assert!(!source.has_trailing_comment(0));
            assert!(!Suppressions::read(&source).silences("a-rule", &(0..=1)));
        }
    }

    #[test]
    fn the_lead_of_a_line_is_the_comment_lines_directly_above_it() {
        let text = "a\n\n// one\n// two\nb\n";
        let first = span(text, "// one");
        let second = span(text, "// two");
        let found = read(text, &[first, second]);

        assert_eq!(found.lead_start(4), 2);
        assert_eq!(found.lead_start(2), 2);
        assert_eq!(found.lead_start(0), 0);
        assert_eq!(Suppressions::none().lead_start(4), 4);
    }
}
