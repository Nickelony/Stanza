//! The text of a file, read line by line, with the lines that hold comments marked.
//!
//! The text knows nothing of a language: the reader of each language tells it where the comments are.

use std::ops::Range;

/// What a line of a file holds, as far as the gaps between units care.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum LineClass {
    /// Nothing but whitespace, outside any comment.
    Blank,
    /// One or more comments and nothing else.
    Comment,
    /// Anything else, a line with code and a trailing comment included.
    Code,
}

/// A comment token of a file: the lines it covers, its text with its markers, and whether it stands alone on its lines.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Comment {
    pub first_line: usize,
    pub last_line: usize,
    pub text: String,
    pub standalone: bool,

    /// False for a comment that no suppression may read, such as one inside a macro body.
    pub silences: bool,
}

/// A file's text split into lines, each classified once.
pub struct Source<'a> {
    text: &'a str,
    classes: Vec<LineClass>,
    line_starts: Vec<usize>,

    // True for a line that ends with a comment that follows code.
    trailing_comment: Vec<bool>,

    // True for a line that starts inside a comment that began on an earlier line.
    continues_comment: Vec<bool>,

    // True for a comment line that closes the lines above it, such as a closing region marker.
    closes_group: Vec<bool>,

    comments: Vec<Comment>,
}

impl<'a> Source<'a> {
    /// Splits the text into lines. A line is Blank or Code until `mark_comments` says otherwise.
    #[must_use]
    pub fn new(text: &'a str) -> Self {
        let mut line_starts = Vec::new();
        let mut classes = Vec::new();
        let mut offset = 0;

        for line in text.split_inclusive('\n') {
            line_starts.push(offset);
            offset += line.len();

            classes.push(if line.trim().is_empty() {
                LineClass::Blank
            } else {
                LineClass::Code
            });
        }

        let trailing_comment = vec![false; classes.len()];
        let continues_comment = vec![false; classes.len()];
        let closes_group = vec![false; classes.len()];

        Self {
            text,
            classes,
            line_starts,
            trailing_comment,
            continues_comment,
            closes_group,
            comments: Vec::new(),
        }
    }

    /// The number of lines.
    #[must_use]
    pub fn line_count(&self) -> usize {
        self.classes.len()
    }

    /// The comment tokens in source order.
    #[must_use]
    pub fn comments(&self) -> &[Comment] {
        &self.comments
    }

    /// The comment tokens that start on the given lines, including every token that shares a line.
    #[must_use]
    pub fn comments_in(&self, lines: Range<usize>) -> &[Comment] {
        if lines.is_empty() {
            return &[];
        }

        let start = self
            .comments
            .partition_point(|comment| comment.first_line < lines.start);
        let rest = &self.comments[start..];
        let count = rest.partition_point(|comment| comment.first_line < lines.end);

        &rest[..count]
    }

    /// The lines joined to this line by one or more block comments, including the line itself.
    #[must_use]
    pub fn comment_span(&self, line: usize) -> Range<usize> {
        let mut start = line;
        let mut end = line + 1;

        while start > 0 && self.continues_comment(start) {
            start -= 1;
        }
        while end < self.line_count() && self.continues_comment(end) {
            end += 1;
        }

        start..end
    }

    /// The class of every line, in order.
    #[must_use]
    pub fn classes(&self) -> &[LineClass] {
        &self.classes
    }

    /// Reads the class of a line.
    #[must_use]
    pub fn class(&self, line: usize) -> LineClass {
        self.classes[line]
    }

    /// Tells whether a line ends with a comment that follows code.
    #[must_use]
    pub fn has_trailing_comment(&self, line: usize) -> bool {
        self.trailing_comment[line]
    }

    /// Tells whether a line starts inside a comment that began on an earlier line.
    #[must_use]
    pub fn continues_comment(&self, line: usize) -> bool {
        self.continues_comment[line]
    }

    /// Tells whether a comment line closes the lines above it, so it never leads the unit below.
    #[must_use]
    pub fn closes_group(&self, line: usize) -> bool {
        self.closes_group[line]
    }

    /// Marks a comment line as one that closes the lines above it, such as a closing region marker.
    pub fn mark_group_close(&mut self, line: usize) {
        self.closes_group[line] = true;
    }

    /// Reads a line without its line ending.
    #[must_use]
    pub fn line_text(&self, line: usize) -> &'a str {
        let start = self.line_starts[line];

        let end = self
            .line_starts
            .get(line + 1)
            .copied()
            .unwrap_or(self.text.len());

        self.text[start..end].trim_end_matches(['\r', '\n'])
    }

    /// Reads the text of a byte range.
    #[must_use]
    pub fn slice(&self, range: Range<usize>) -> &'a str {
        &self.text[range]
    }

    /// Finds the line that holds a byte offset.
    #[must_use]
    pub fn line_of(&self, offset: usize) -> usize {
        self.line_starts
            .partition_point(|&start| start <= offset)
            .saturating_sub(1)
    }

    /// Marks every comment of the file by its byte range and whether it may silence a rule.
    /// The lines a block comment joins count together, so code beside either end keeps the whole group as code.
    pub fn mark_comments(&mut self, mut comments: Vec<(Range<usize>, bool)>) {
        // Some parsers visit the comments of a type annotation out of order.
        comments.sort_unstable_by_key(|(range, _)| range.start);
        comments.dedup_by_key(|(range, _)| range.start);

        for group in comments
            .chunk_by(|(left, _), (right, _)| !self.text[left.end..right.start].contains('\n'))
        {
            let first = self.line_of(group[0].0.start);
            let end = group[group.len() - 1].0.end;
            let last = self.line_of(end - 1);
            let line_end = self
                .line_starts
                .get(last + 1)
                .copied()
                .unwrap_or(self.text.len());
            let ends_line = self.text[end..line_end].trim().is_empty();
            let mut offset = self.line_starts[first];
            let only_comments = ends_line
                && group.iter().all(|(range, _)| {
                    let before = &self.text[offset..range.start];
                    offset = range.end;
                    before.trim().is_empty()
                });

            let class = if only_comments {
                LineClass::Comment
            } else {
                self.trailing_comment[last] = ends_line;
                LineClass::Code
            };
            self.classes[first..=last].fill(class);

            for (range, silences) in group {
                let first_line = self.line_of(range.start);
                let last_line = self.line_of(range.end - 1);
                self.continues_comment[first_line + 1..=last_line].fill(true);
                self.comments.push(Comment {
                    first_line,
                    last_line,
                    text: self.text[range.clone()].to_string(),
                    standalone: only_comments && group.len() == 1,
                    silences: *silences,
                });
            }
        }
    }

    #[cfg(test)]
    pub(crate) fn mark_comment(&mut self, range: Range<usize>) {
        self.mark_comments(vec![(range, true)]);
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_comment_after_code_continues_on_its_later_lines() {
        let text = "a /* c\nd\n*/ b\ne\n";
        let mut source = Source::new(text);
        source.mark_comment(2..text.find("*/").unwrap() + 2);

        assert!(!source.continues_comment(0));
        assert!(source.continues_comment(1));
        assert!(source.continues_comment(2));
        assert!(!source.continues_comment(3));
    }
}
