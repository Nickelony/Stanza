//! The fix loop applies and validates each pass until the rules settle or reach the pass limit.
//!
//! The language supplies the findings and decides which changes a pass may make.

use std::borrow::Cow;

use crate::edit::{Edit, apply_edits};
use crate::error::Error;
use crate::session::Finding;

/// How many passes a fix may make before it gives up on a file.
pub const MAX_PASSES: usize = 8;

/// A fixed text, and whether the fix reached a text that no rule reports.
#[derive(Debug, PartialEq, Eq)]
pub struct Fixed {
    pub text: String,

    /// The passes that changed the text; 0 means the text was clean.
    pub passes: usize,

    /// False when the passes ran out while a rule still reported something.
    pub settled: bool,
}

/// Returns the text a parser should read: without a leading byte order mark, and with LF endings.
///
/// A parser may refuse what a compiler accepts, such as a `\` that ends a line before a CRLF, or a leading mark.
/// Reading the LF form without the mark keeps every line number, and the edits apply to the original text by line.
#[must_use]
pub fn prepare_text(text: &str) -> Cow<'_, str> {
    let text = text.strip_prefix('\u{feff}').unwrap_or(text);

    if text.contains("\r\n") {
        Cow::Owned(text.replace("\r\n", "\n"))
    } else {
        Cow::Borrowed(text)
    }
}

/// Fixes a text in passes, until no rule reports anything or `max_passes` passes have run.
///
/// `check` finds the findings of a text, and `tokens` lists its tokens but whitespace, which is all a pass may leave untouched.
pub fn fix_in_passes<T: PartialEq>(
    text: &str,
    max_passes: usize,
    check: impl Fn(&str) -> Result<Vec<Finding>, Error>,
    tokens: impl Fn(&str) -> Vec<T>,
) -> Result<Fixed, Error> {
    fix_in_checked_passes(text, max_passes, check, |before, after, _| {
        tokens(before) == tokens(after)
    })
}

/// Fixes a text in passes as `fix_in_passes` does, with a check of its own on what a pass may change.
///
/// `keeps` gets the text before a pass, the text after it and the edits of the pass,
/// and answers whether the pass changed only what those edits may change. A pass it refuses is an error.
pub fn fix_in_checked_passes(
    text: &str,
    max_passes: usize,
    check: impl Fn(&str) -> Result<Vec<Finding>, Error>,
    keeps: impl Fn(&str, &str, &[Edit]) -> bool,
) -> Result<Fixed, Error> {
    let mut current = text.to_string();
    let mut passes = 0;

    loop {
        let findings = check(&current)?;

        if findings.is_empty() {
            return Ok(Fixed {
                text: current,
                passes,
                settled: true,
            });
        }

        if passes == max_passes {
            return Ok(Fixed {
                text: current,
                passes,
                settled: false,
            });
        }

        let edits: Vec<Edit> = findings.into_iter().map(|finding| finding.edit).collect();
        let next = apply_edits(&current, &edits)?;

        if !keeps(&current, &next, &edits) {
            return Err(Error::TokensChanged);
        }

        current = next;
        passes += 1;
    }
}

/// Counts pairs removed in full by a single edit. The applied deletions are disjoint,
/// and the pairs are in opening order, so an edit ending before an opening can be discarded.
#[must_use]
pub fn removed_pairs<'a>(
    pairs: &[(usize, usize)],
    edits: impl IntoIterator<Item = &'a Edit>,
) -> usize {
    if pairs.is_empty() {
        return 0;
    }
    let mut deletions: Vec<_> = edits
        .into_iter()
        .filter_map(|edit| match edit {
            Edit::DeleteLines { lines } => Some(lines),
            _ => None,
        })
        .collect();
    deletions.sort_unstable_by_key(|lines| lines.start);
    let mut remaining = deletions.as_slice();
    pairs
        .iter()
        .filter(|&&(open, close)| {
            while let Some((lines, rest)) = remaining.split_first() {
                #[cfg(test)]
                RANGE_CHECKS.set(RANGE_CHECKS.get() + 1);
                if lines.end > open {
                    return lines.contains(&open) && lines.contains(&close);
                }
                remaining = rest;
            }
            false
        })
        .count()
}

#[cfg(test)]
thread_local! {
    static RANGE_CHECKS: std::cell::Cell<usize> = const { std::cell::Cell::new(0) };
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::edit::Edit;

    // A toy language: a line that holds `x` wants a blank line above it, unless one is there already.
    fn check(text: &str) -> Result<Vec<Finding>, Error> {
        let lines: Vec<&str> = text.lines().collect();

        Ok((1..lines.len())
            .filter(|&index| lines[index] == "x" && !lines[index - 1].is_empty())
            .map(|index| Finding {
                rule: "toy",
                message: "toy",
                line: index,
                edit: Edit::InsertBlankLine { before: index },
            })
            .collect())
    }

    fn tokens(text: &str) -> Vec<String> {
        text.split_whitespace().map(str::to_string).collect()
    }

    #[test]
    fn a_text_is_fixed_in_one_pass_and_settles() {
        let fixed = fix_in_passes("a\nx\nx\n", MAX_PASSES, check, tokens);

        assert_eq!(
            fixed,
            Ok(Fixed {
                text: "a\n\nx\n\nx\n".to_string(),
                passes: 1,
                settled: true
            })
        );
    }

    #[test]
    fn a_clean_text_takes_no_pass() {
        let fixed =
            fix_in_passes("a\n\nx\n", MAX_PASSES, check, tokens).expect("the text is fixed");

        assert_eq!(fixed.passes, 0);
        assert!(fixed.settled);
    }

    #[test]
    fn no_passes_left_leaves_the_text_as_written() {
        let fixed = fix_in_passes("a\nx\n", 0, check, tokens).expect("the text is fixed");

        assert_eq!(fixed.text, "a\nx\n");
        assert!(!fixed.settled);
    }

    #[test]
    fn a_pass_that_changes_a_token_is_refused() {
        let fixed = fix_in_passes("a\nx\n", MAX_PASSES, check, |text| vec![text.len()]);

        assert_eq!(fixed, Err(Error::TokensChanged));
    }

    #[test]
    fn a_byte_order_mark_and_crlf_are_dropped_for_the_parser() {
        assert_eq!(prepare_text("\u{feff}a\r\nb\r\n"), "a\nb\n");
        assert_eq!(prepare_text("a\nb\n"), "a\nb\n");
    }

    #[test]
    fn a_deletion_must_cover_both_markers_of_each_removed_pair() {
        let pairs = [(1, 8), (2, 7), (3, 4), (11, 12)];
        let edits = [
            Edit::DeleteLines { lines: 7..9 },
            Edit::DeleteLines { lines: 1..5 },
        ];
        assert_eq!(removed_pairs(&pairs, &edits), 1);
        assert_eq!(
            removed_pairs(&pairs, &[Edit::DeleteLines { lines: 1..9 }]),
            3
        );
        assert_eq!(removed_pairs(&[(1, 4), (7, 8), (11, 12)], &edits), 2);
    }

    #[test]
    fn each_edit_is_read_once_for_all_pairs() {
        let pairs: Vec<_> = (0..256).map(|index| (index * 3, index * 3 + 1)).collect();
        let edits: Vec<_> = pairs
            .iter()
            .rev()
            .map(|&(open, close)| Edit::DeleteLines {
                lines: open..close + 1,
            })
            .collect();
        RANGE_CHECKS.set(0);
        let mut visits = 0;
        assert_eq!(
            removed_pairs(&pairs, edits.iter().inspect(|_| visits += 1)),
            pairs.len()
        );
        assert_eq!(visits, edits.len());
        assert_eq!(RANGE_CHECKS.get(), pairs.len() + edits.len() - 1);
    }
}
