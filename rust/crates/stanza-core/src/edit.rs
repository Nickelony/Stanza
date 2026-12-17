//! Edits to the lines of a file, and the one function that applies a pass of them.

use std::collections::BTreeSet;
use std::ops::Range;

use crate::error::Error;

/// An edit changes blank lines or removes or rewrites region comments.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum Edit {
    /// Writes an empty line above the line at this index.
    InsertBlankLine { before: usize },
    /// Deletes the lines at these indexes.
    DeleteLines { lines: Range<usize> },
    /// Writes new text in place of the line at this index, its line ending kept. Only a comment line is rewritten.
    ReplaceLine { line: usize, text: String },
}

/// The ending of the first line, or LF for an unterminated line.
#[must_use]
pub fn line_ending(text: &str) -> &'static str {
    match text.split_inclusive('\n').next() {
        Some(line) if line.ends_with("\r\n") => "\r\n",
        _ => "\n",
    }
}

/// Applies the edits of one pass to a text and returns the new text.
///
/// Every edit refers to the lines of the original text, so the order of the edits does not matter.
/// Two edits that touch one line are an error, because each gap has one owner.
/// A byte order mark belongs to the file, not to its first line, so it stays when that line is deleted or rewritten.
/// A text with no line ending after its last line keeps none when that line is deleted.
pub fn apply_edits(text: &str, edits: &[Edit]) -> Result<String, Error> {
    const BOM: char = '\u{feff}';

    match text.strip_prefix(BOM) {
        Some(rest) => Ok(format!("{BOM}{}", apply_line_edits(rest, edits)?)),
        None => apply_line_edits(text, edits),
    }
}

fn apply_line_edits(text: &str, edits: &[Edit]) -> Result<String, Error> {
    let lines: Vec<&str> = text.split_inclusive('\n').collect();
    let mut deleted = vec![false; lines.len()];
    let mut inserts = BTreeSet::new();
    let mut replaced: Vec<Option<&str>> = vec![None; lines.len()];

    for edit in edits {
        match edit {
            Edit::InsertBlankLine { before } => {
                if !inserts.insert(*before) {
                    return Err(Error::EditConflict { line: *before });
                }
            }
            Edit::DeleteLines { lines } => {
                for line in lines.clone() {
                    if std::mem::replace(&mut deleted[line], true) {
                        return Err(Error::EditConflict { line });
                    }
                }
            }
            Edit::ReplaceLine { line, text } => {
                if replaced[*line].replace(text).is_some() {
                    return Err(Error::EditConflict { line: *line });
                }
            }
        }
    }

    if let Some(line) = (0..lines.len()).find(|&line| deleted[line] && replaced[line].is_some()) {
        return Err(Error::EditConflict { line });
    }

    if let Some(&line) = inserts
        .iter()
        .find(|&&line| deleted.get(line).copied().unwrap_or(false))
    {
        return Err(Error::EditConflict { line });
    }

    let mut result = String::with_capacity(text.len() + inserts.len() * 2);

    for (index, line) in lines.iter().enumerate() {
        if inserts.contains(&index) {
            result.push_str(line_ending(lines[index.saturating_sub(1)]));
        }

        if let Some(text) = replaced[index] {
            result.push_str(text);
            result.push_str(&line[line.trim_end_matches(['\r', '\n']).len()..]);
        } else if !deleted[index] {
            result.push_str(line);
        }
    }

    // The line that now ends the text gives up its ending, as the deleted last line had none.
    if !text.ends_with('\n') && deleted.last() == Some(&true) {
        let ending = result
            .strip_suffix("\r\n")
            .or_else(|| result.strip_suffix('\n'))
            .map(str::len);

        if let Some(length) = ending {
            result.truncate(length);
        }
    }

    Ok(result)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn inserts_and_deletes_by_original_line() {
        let edits = [
            Edit::InsertBlankLine { before: 1 },
            Edit::DeleteLines { lines: 2..3 },
        ];

        assert_eq!(
            apply_edits("a\nb\nc\nd\n", &edits),
            Ok("a\n\nb\nd\n".to_string())
        );
    }

    #[test]
    fn inserted_lines_follow_the_ending_immediately_above_them() {
        let edits = [
            Edit::InsertBlankLine { before: 2 },
            Edit::InsertBlankLine { before: 3 },
        ];

        assert_eq!(
            apply_edits("a\r\nb\nc\r\nd", &edits).unwrap(),
            "a\r\nb\n\nc\r\n\r\nd"
        );
        assert_eq!(
            apply_edits("a\nb\r\nc\nd", &edits).unwrap(),
            "a\nb\r\n\r\nc\n\nd"
        );
    }

    #[test]
    fn a_new_line_takes_the_ending_of_the_file() {
        let edits = [Edit::InsertBlankLine { before: 1 }];

        assert_eq!(
            apply_edits("a\r\nb\r\n", &edits),
            Ok("a\r\n\r\nb\r\n".to_string())
        );
    }

    #[test]
    fn two_edits_on_one_line_conflict() {
        let edits = [
            Edit::InsertBlankLine { before: 1 },
            Edit::DeleteLines { lines: 1..2 },
        ];

        assert_eq!(
            apply_edits("a\nb\n", &edits),
            Err(Error::EditConflict { line: 1 })
        );
    }

    #[test]
    fn a_rewritten_line_keeps_its_crlf_ending() {
        let edits = [Edit::ReplaceLine {
            line: 1,
            text: "// #endregion A".to_string(),
        }];

        assert_eq!(
            apply_edits("a\r\n// #endregion\r\nb\r\n", &edits),
            Ok("a\r\n// #endregion A\r\nb\r\n".to_string())
        );
    }

    #[test]
    fn a_rewrite_and_a_deletion_of_one_line_conflict() {
        let edits = [
            Edit::DeleteLines { lines: 0..2 },
            Edit::ReplaceLine {
                line: 1,
                text: "// #endregion A".to_string(),
            },
        ];

        assert_eq!(
            apply_edits("// #region A\n// #endregion\n", &edits),
            Err(Error::EditConflict { line: 1 })
        );
    }

    #[test]
    fn deleting_the_first_line_keeps_the_byte_order_mark() {
        let edits = [Edit::DeleteLines { lines: 0..2 }];

        assert_eq!(
            apply_edits("\u{feff}// #region A\n// #endregion\nfn f() {}\n", &edits),
            Ok("\u{feff}fn f() {}\n".to_string())
        );
    }

    #[test]
    fn rewriting_the_first_line_keeps_the_byte_order_mark() {
        let edits = [Edit::ReplaceLine {
            line: 0,
            text: "// b".to_string(),
        }];

        assert_eq!(
            apply_edits("\u{feff}// a\n", &edits),
            Ok("\u{feff}// b\n".to_string())
        );
    }

    #[test]
    fn deleting_a_last_line_with_no_ending_leaves_the_text_with_none() {
        let edits = [Edit::DeleteLines { lines: 1..3 }];

        assert_eq!(
            apply_edits("a\r\n\r\n// #endregion", &edits),
            Ok("a".to_string())
        );
    }
}
