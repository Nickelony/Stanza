//! StyLua's skip comments, decided as StyLua decides them.
//!
//! Each block or table starts with formatting on. A trimmed line of `stylua: ignore start` turns it off,
//! and `stylua: ignore end` turns it on again. A line of exactly `stylua: ignore` protects the statement or field it leads.

/// How StyLua treats one statement or table field.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Verdict {
    /// StyLua formats the statement or field.
    Format,

    /// A `stylua: ignore` comment leads the statement or field, so StyLua leaves it alone.
    Ignored,

    /// The statement or field stands between `stylua: ignore start` and `stylua: ignore end`.
    InRegion,
}

impl Verdict {
    /// Tells whether StyLua leaves the statement or field as written.
    #[must_use]
    pub fn is_left_alone(self) -> bool {
        self != Self::Format
    }
}

/// The state of the skip comments in one block or table.
#[derive(Debug, Default)]
pub struct Skipper {
    disabled: bool,
}

// A start disables formatting and an end enables it, even on a line inside a long comment.
pub(crate) fn region_toggle(line: &str) -> Option<bool> {
    match line.trim() {
        "stylua: ignore start" => Some(true),
        "stylua: ignore end" => Some(false),
        _ => None,
    }
}

impl Skipper {
    /// Reads the comments in front of the next statement or field, given the text of each comment without its markers.
    pub fn judge<'a>(&mut self, comments: impl IntoIterator<Item = &'a str>) -> Verdict {
        let mut ignore = false;
        for line in comments.into_iter().flat_map(str::lines) {
            if let Some(disabled) = region_toggle(line) {
                self.disabled = disabled;
            } else if line.trim() == "stylua: ignore" {
                ignore = true;
            }
        }

        if self.disabled {
            Verdict::InRegion
        } else if ignore {
            Verdict::Ignored
        } else {
            Verdict::Format
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_comment_leaves_the_next_statement_alone_and_no_other() {
        let mut skipper = Skipper::default();

        assert_eq!(skipper.judge([" stylua: ignore"]), Verdict::Ignored);
        assert_eq!(skipper.judge([]), Verdict::Format);
    }

    #[test]
    fn a_region_runs_from_start_to_end() {
        let mut skipper = Skipper::default();

        assert_eq!(skipper.judge([" stylua: ignore start"]), Verdict::InRegion);
        assert_eq!(skipper.judge([" a plain comment"]), Verdict::InRegion);
        assert_eq!(skipper.judge([" stylua: ignore end"]), Verdict::Format);
        assert_eq!(skipper.judge([]), Verdict::Format);
    }

    #[test]
    fn a_region_with_no_end_runs_to_the_end_of_the_block() {
        let mut skipper = Skipper::default();

        skipper.judge([" stylua: ignore start"]);

        assert_eq!(skipper.judge([]), Verdict::InRegion);
        assert_eq!(skipper.judge([]), Verdict::InRegion);
    }

    #[test]
    fn a_line_of_a_longer_comment_counts_and_the_last_toggle_wins() {
        let mut skipper = Skipper::default();

        assert_eq!(
            skipper.judge([" notes\n  stylua: ignore  \nmore"]),
            Verdict::Ignored
        );
        assert_eq!(
            skipper.judge([" stylua: ignore start\nstylua: ignore end"]),
            Verdict::Format
        );
    }

    #[test]
    fn a_comment_that_only_starts_with_the_words_is_no_skip() {
        let mut skipper = Skipper::default();

        for text in [
            " stylua: ignored",
            " stylua:ignore",
            " StyLua: ignore",
            " not stylua: ignore",
            " stylua: ignore starting",
        ] {
            assert_eq!(skipper.judge([text]), Verdict::Format, "{text}");
        }
    }
}
