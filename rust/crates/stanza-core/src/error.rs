//! The errors the library reports, one variant per way a file or a pass can be refused.

use thiserror::Error;

/// Why the library refused a file or a pass.
#[derive(Debug, Error, PartialEq, Eq)]
pub enum Error {
    /// The parser found a syntax error. A fix to such a file could guess wrong, so the file is left alone.
    #[error("syntax error on line {line}: {message}")]
    Syntax { line: usize, message: String },

    /// The parser and the edits can disagree on where a line ends.
    #[error("bare CR on line {line} is unsupported. Use LF or CRLF line endings.")]
    BareCarriageReturn { line: usize },

    /// Two edits of one pass touch the same line. Each gap has one owner, so this means a bug in a rule.
    #[error("two edits of one pass touch line {line}")]
    EditConflict { line: usize },

    /// The pass changed a token that its edits must preserve.
    #[error("a pass changed a token outside the allowed edits")]
    TokensChanged,
}

/// A configuration the tool cannot read: a file that does not parse, an unknown key, a wrong type or an unknown word.
/// The message names the key, and the command exits with 2.
#[derive(Debug, Error, PartialEq, Eq)]
#[error("{0}")]
pub struct ConfigError(String);

impl ConfigError {
    #[must_use]
    pub fn new(message: impl Into<String>) -> Self {
        Self(message.into())
    }
}

/// A formatter that is not installed or that refuses a text. The message names the formatter.
#[derive(Debug, Error, PartialEq, Eq)]
#[error("{0}")]
pub struct FormatterError(String);

impl FormatterError {
    #[must_use]
    pub fn new(message: impl Into<String>) -> Self {
        Self(message.into())
    }
}
