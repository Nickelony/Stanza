//! The lines of a Lua file, with the lines that hold comments marked.

use full_moon::ast::Ast;
use full_moon::node::Node;
use full_moon::tokenizer::{Token, TokenReference, TokenType};
use stanza_core::Error;
use stanza_core::source::Source;

use crate::regions::read_markers;

// Lua ends a line comment at a bare CR, but the parser and the edits can treat the following code as comment text.
pub(crate) fn validate_line_endings(text: &str) -> Result<(), Error> {
    for (index, _) in text.match_indices('\r') {
        if text.as_bytes().get(index + 1) != Some(&b'\n') {
            let line = text[..index].bytes().filter(|&byte| byte == b'\n').count() + 1;

            return Err(Error::BareCarriageReturn { line });
        }
    }

    Ok(())
}

/// Tells whether a token is a comment, long comments included.
#[must_use]
pub fn is_comment(token: &Token) -> bool {
    matches!(
        token.token_type(),
        TokenType::SingleLineComment { .. } | TokenType::MultiLineComment { .. }
    )
}

/// Every token reference of a tree in order, the end of the file last.
/// Comments and whitespace are the trivia of these tokens.
pub fn token_references(ast: &Ast) -> impl Iterator<Item = &TokenReference> {
    tokens_of(ast.nodes())
        .into_iter()
        .chain(std::iter::once(ast.eof()))
}

/// Every token reference of a node in order, read in time linear in their count.
/// The forward iterator of full-moon removes each token from the front of a list, which is quadratic in a long block;
/// its backward iterator pops from the end.
pub fn tokens_of(node: &impl Node) -> Vec<&TokenReference> {
    let mut tokens: Vec<&TokenReference> = node.tokens().rev().collect();
    tokens.reverse();
    tokens
}

/// Splits the text into lines and marks the lines the comments of the tree cover,
/// and each closing region marker that pairs as a comment that closes the lines above it.
/// An unpaired marker stays a plain comment.
#[must_use]
pub fn read_source<'a>(text: &'a str, ast: &Ast) -> Source<'a> {
    let mut source = Source::new(text);
    let mut comments = Vec::new();

    for reference in token_references(ast) {
        for trivia in reference
            .leading_trivia()
            .chain(reference.trailing_trivia())
        {
            if is_comment(trivia) {
                comments.push((
                    trivia.start_position().bytes()..trivia.end_position().bytes(),
                    true,
                ));
            }
        }
    }

    source.mark_comments(comments);

    for marker in read_markers(&source) {
        if !marker.opens && marker.partner.is_some() {
            source.mark_group_close(marker.line);
        }
    }

    source
}
