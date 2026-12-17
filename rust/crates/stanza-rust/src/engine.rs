//! Checks and fixes Rust text in the current edition for text alone or the package edition for a file.

use std::cell::RefCell;
use std::collections::BTreeSet;
use std::ops::Range;

use ra_ap_syntax::{Edition, SourceFile, SyntaxKind, SyntaxNode, TextSize};
use stanza_core::cli::Tool;
use stanza_core::config::TableSpec;
use stanza_core::edit::Edit;
use stanza_core::reset::{ResetFacts, reset_blank_lines};
use stanza_core::session::{drop_conflicts, find_findings};
use stanza_core::{
    Error, Finding, Fixed, Options, Rule, Suppressions, fix_in_checked_passes, prepare_text,
};

use crate::formatter::{FORMATTER, syntax_edition};
use crate::read::{read_model, read_model_and_markers, read_model_and_markers_with};
use crate::rules::ALL_RULES;
use crate::rules::name_closing_region_marker::{self, find_renames};
use crate::skip::skipped_files_with;
use crate::source::read_source;

fn parse(text: &str, edition: Edition) -> Result<SyntaxNode, Error> {
    let parse = SourceFile::parse(text, edition);

    if let Some(error) = parse.errors().first() {
        let line = text[..usize::from(error.range().start())]
            .matches('\n')
            .count()
            + 1;

        return Err(Error::Syntax {
            line,
            message: error.to_string(),
        });
    }

    Ok(parse.syntax_node())
}

/// Finds what the rules report in a text, with the default options.
pub fn check_text(text: &str, rules: &[Rule]) -> Result<Vec<Finding>, Error> {
    check_text_with(text, rules, &Options::default())
}

/// Finds what the rules report in a text, with the options of a run.
pub fn check_text_with(
    text: &str,
    rules: &[Rule],
    options: &Options,
) -> Result<Vec<Finding>, Error> {
    check_in(text, rules, options, Edition::CURRENT)
}

fn check_in(
    text: &str,
    rules: &[Rule],
    options: &Options,
    edition: Edition,
) -> Result<Vec<Finding>, Error> {
    let text = prepare_text(text);
    let root = parse(&text, edition)?;
    let source = read_source(&text, &root);
    let (model, markers) = read_model_and_markers_with(&source, &root, options);
    let suppressions = Suppressions::read_with_markers(&source, &markers);

    let mut findings = find_findings(&model, rules, &suppressions);

    if rules
        .iter()
        .any(|rule| rule.name == name_closing_region_marker::RULE.name)
    {
        findings.extend(find_renames(&source, &markers, &suppressions));
        findings = drop_conflicts(findings, rules);
    }

    Ok(findings)
}

/// Fixes a text in passes, until no rule reports anything or `max_passes` passes have run, with the default options.
pub fn fix_text(text: &str, rules: &[Rule], max_passes: usize) -> Result<Fixed, Error> {
    fix_text_with(text, rules, &Options::default(), max_passes)
}

/// Fixes a text in passes as `fix_text` does, with the options of a run.
pub fn fix_text_with(
    text: &str,
    rules: &[Rule],
    options: &Options,
    max_passes: usize,
) -> Result<Fixed, Error> {
    fix_in(text, rules, options, max_passes, Edition::CURRENT)
}

fn fix_in(
    text: &str,
    rules: &[Rule],
    options: &Options,
    max_passes: usize,
    edition: Edition,
) -> Result<Fixed, Error> {
    // The text after a pass is the text before the next one, so the check reads each text once.
    let last: RefCell<Option<(String, Significant)>> = RefCell::new(None);

    fix_in_checked_passes(
        text,
        max_passes,
        |text| check_in(text, rules, options, edition),
        |before, after, edits| {
            let mut last = last.borrow_mut();
            let before = match last.take() {
                Some((text, significant)) if text == before => significant,
                _ => read_significant(before, edition),
            };
            let after_significant = read_significant(after, edition);
            let keeps = keeps_significant(&before, &after_significant, edits);

            *last = Some((after.to_string(), after_significant));

            keeps
        },
    )
}

/// Removes the blank lines of a text as `format --reset` does: every one outside a string, a comment, a macro body
/// and an item, statement or file `rustfmt` skips, but one beside a comment line, between two `use` or `extern crate`
/// items of one body, or between two `mod` declarations without a body.
pub fn reset_text(text: &str) -> Result<String, Error> {
    reset_in(text, Edition::CURRENT)
}

fn reset_in(text: &str, edition: Edition) -> Result<String, Error> {
    let prepared = prepare_text(text);
    let root = parse(&prepared, edition)?;
    let source = read_source(&prepared, &root);
    let model = read_model(&source, &root);
    let line_of = |offset: TextSize| source.line_of(usize::from(offset));

    // A blank line inside a string that spans lines is text. The source already marks the lines of a block comment.
    let in_strings: Vec<Range<usize>> = root
        .descendants_with_tokens()
        .filter_map(|element| element.into_token())
        .filter(|token| {
            matches!(
                token.kind(),
                SyntaxKind::STRING | SyntaxKind::BYTE_STRING | SyntaxKind::C_STRING
            ) && token.text().contains('\n')
        })
        .map(|token| {
            let range = token.text_range();

            line_of(range.start()) + 1..line_of(range.end() - TextSize::from(1))
        })
        .collect();

    // `rustfmt` sorts each run of `mod` declarations that blank lines part, as it sorts imports.
    let is_declaration = |node: &SyntaxNode| {
        node.kind() == SyntaxKind::MODULE
            && !node
                .children()
                .any(|child| child.kind() == SyntaxKind::ITEM_LIST)
    };

    let mod_gaps: Vec<(usize, usize)> = root
        .descendants()
        .filter(|node| matches!(node.kind(), SyntaxKind::SOURCE_FILE | SyntaxKind::ITEM_LIST))
        .flat_map(|body| {
            let items: Vec<SyntaxNode> = body.children().collect();

            items
                .windows(2)
                .filter(|pair| is_declaration(&pair[0]) && is_declaration(&pair[1]))
                .map(|pair| {
                    (
                        line_of(pair[0].text_range().end() - TextSize::from(1)),
                        line_of(pair[1].text_range().start()),
                    )
                })
                .collect::<Vec<_>>()
        })
        .collect();

    let facts = ResetFacts {
        in_strings,
        kept_gaps: mod_gaps,
    };

    Ok(reset_blank_lines(text, &model, &facts))
}

// What a pass must keep of a text: every token but whitespace and the marker lines of the regions the rules act on,
// which a pass removes in pairs and renames, and the pairs of those marker lines, by line.
struct Significant {
    tokens: Vec<(SyntaxKind, String)>,
    pairs: Vec<(usize, usize)>,
}

fn read_significant(text: &str, edition: Edition) -> Significant {
    let text = prepare_text(text);
    let root = SourceFile::parse(&text, edition).syntax_node();
    let source = read_source(&text, &root);
    let (_, markers) = read_model_and_markers(&source, &root);

    let pairs: Vec<(usize, usize)> = markers
        .iter()
        .filter(|marker| marker.opens)
        .filter_map(|marker| Some((marker.line, marker.partner?)))
        .collect();

    let lines: BTreeSet<usize> = pairs
        .iter()
        .flat_map(|&(open, close)| [open, close])
        .collect();

    // A marker that pairs with nothing, trails code, stands in a macro body, between fields or beside an item's attributes,
    // is no marker to the rules, so it stays a token that a pass must keep as written.
    let tokens = root
        .descendants_with_tokens()
        .filter_map(|element| element.into_token())
        .filter(|token| token.kind() != SyntaxKind::WHITESPACE)
        .filter(|token| {
            !(token.kind() == SyntaxKind::COMMENT
                && lines.contains(&source.line_of(usize::from(token.text_range().start()))))
        })
        .map(|token| (token.kind(), token.text().to_string()))
        .collect();

    Significant { tokens, pairs }
}

// Reads two texts and answers as `keeps_significant` does.
#[cfg(test)]
fn keeps_tokens(before: &str, after: &str, edits: &[Edit]) -> bool {
    keeps_significant(
        &read_significant(before, Edition::CURRENT),
        &read_significant(after, Edition::CURRENT),
        edits,
    )
}

// A pass keeps every token, and loses exactly the region pairs whose two marker lines one of its deletions covers.
fn keeps_significant(before: &Significant, after: &Significant, edits: &[Edit]) -> bool {
    let removed = stanza_core::fix::removed_pairs(&before.pairs, edits);
    before.tokens == after.tokens && after.pairs.len() + removed == before.pairs.len()
}

/// What the `stanza-rs` command runs.
pub const TOOL: Tool = Tool {
    name: "stanza-rs",
    version: env!("CARGO_PKG_VERSION"),
    table: TableSpec {
        table: "rust",
        formatters: &["auto", "rustfmt", "none"],
        options: &stanza_core::options::ALL,
    },
    extensions: &["rs"],
    rules: &ALL_RULES,
    formatter: &FORMATTER,
    check: |input, rules, options| {
        let edition = syntax_edition(input.path, input.dialects);
        check_in(input.text, rules, options, edition)
    },
    fix: |input, rules, options, passes| {
        let edition = syntax_edition(input.path, input.dialects);
        fix_in(input.text, rules, options, passes, edition)
    },
    reset: |input| reset_in(input.text, syntax_edition(input.path, input.dialects)),
    skip: skipped_files_with,
};

/// The result of reading a text and printing the tree back.
#[derive(Debug, PartialEq, Eq)]
pub struct RoundTrip {
    /// True when the printed tree equals the text byte for byte.
    pub identical: bool,

    /// How many syntax errors the parser reported for the text with LF endings; a tree with errors still prints.
    pub syntax_errors: usize,
}

/// Parses a text and prints the tree back, with no rule involved.
#[must_use]
pub fn round_trip(text: &str) -> RoundTrip {
    let identical = SourceFile::parse(text, Edition::CURRENT)
        .syntax_node()
        .to_string()
        == text;

    let syntax_errors = SourceFile::parse(&prepare_text(text), Edition::CURRENT)
        .errors()
        .len();

    RoundTrip {
        identical,
        syntax_errors,
    }
}

#[cfg(test)]
mod tests {
    use stanza_core::edit::Edit;

    use super::keeps_tokens;

    const FILE: &str = "fn f() {}\n";

    #[test]
    fn a_pass_may_remove_an_empty_region_that_one_deletion_covers() {
        let before = "// #region A\n// #endregion\nfn f() {}\n";

        assert!(keeps_tokens(
            before,
            FILE,
            &[Edit::DeleteLines { lines: 0..2 }]
        ));
        assert!(!keeps_tokens(before, FILE, &[]));
        assert!(!keeps_tokens(
            before,
            FILE,
            &[
                Edit::DeleteLines { lines: 0..1 },
                Edit::DeleteLines { lines: 1..2 }
            ]
        ));
    }

    #[test]
    fn a_pass_may_rename_a_closing_marker() {
        let before = "// #region A\nfn f() {}\n// #endregion\n";
        let after = "// #region A\nfn f() {}\n// #endregion A\n";
        let edit = Edit::ReplaceLine {
            line: 2,
            text: "// #endregion A".to_string(),
        };

        assert!(keeps_tokens(before, after, &[edit]));
    }

    #[test]
    fn a_pass_keeps_every_marker_no_rule_acts_on() {
        let delete = [Edit::DeleteLines { lines: 0..2 }];

        // An unpaired marker, and a pair between fields.
        assert!(!keeps_tokens("// #region A\nfn f() {}\n", FILE, &delete));
        assert!(!keeps_tokens(
            "struct S {\n    // #region X\n    // #endregion\n    a: u8,\n}\n",
            "struct S {\n    a: u8,\n}\n",
            &[Edit::DeleteLines { lines: 1..3 }]
        ));
        // A pair between a doc comment and its item.
        assert!(!keeps_tokens(
            "/// Doc.\n// #region A\n// #endregion\nfn f() {}\n",
            "/// Doc.\nfn f() {}\n",
            &[Edit::DeleteLines { lines: 1..3 }]
        ));
    }

    #[test]
    fn a_pass_keeps_every_other_comment() {
        assert!(!keeps_tokens("// note\nfn f() {}\n", FILE, &[]));
        assert!(!keeps_tokens("fn f() {} // #region A\n", FILE, &[]));
        assert!(!keeps_tokens(
            "fn f() {}\nm! {\n    // #region A\n    // #endregion\n}\n",
            "fn f() {}\nm! {\n}\n",
            &[Edit::DeleteLines { lines: 2..4 }]
        ));
    }
}
