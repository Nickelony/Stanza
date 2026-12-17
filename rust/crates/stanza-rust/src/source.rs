//! The lines of a Rust file, with the lines that hold comments marked.

use ra_ap_syntax::{SyntaxKind, SyntaxNode};
use stanza_core::source::Source;

use crate::regions::read_markers;

/// Tells whether a token kind is a comment. rust-analyzer gives `///`, `//!` and the block doc comments
/// kinds of their own, and a doc comment is a comment for every rule.
#[must_use]
pub fn is_comment(kind: SyntaxKind) -> bool {
    matches!(
        kind,
        SyntaxKind::COMMENT | SyntaxKind::OUTER_DOC_COMMENT | SyntaxKind::INNER_DOC_COMMENT
    )
}

/// Tells whether a comment line opens an outer doc comment: `///` but no `////` banner, or `/**` but no `/***` banner and no empty `/**/`.
#[must_use]
pub fn is_doc_comment(text: &str) -> bool {
    (text.starts_with("///") && !text.starts_with("////"))
        || (text.starts_with("/**") && !text.starts_with("/***") && !text.starts_with("/**/"))
}

/// Splits the text into lines and marks the lines the comment tokens of the tree cover,
/// and each closing region marker that pairs as a comment that closes the lines above it.
/// An unpaired marker stays a plain comment.
#[must_use]
pub fn read_source<'a>(text: &'a str, root: &SyntaxNode) -> Source<'a> {
    let mut source = Source::new(text);
    let mut comments = Vec::new();

    for element in root.descendants_with_tokens() {
        let Some(token) = element.into_token() else {
            continue;
        };

        if is_comment(token.kind()) {
            let range = token.text_range();
            let range = usize::from(range.start())..usize::from(range.end());

            let in_macro = token
                .parent_ancestors()
                .any(|node| node.kind() == SyntaxKind::TOKEN_TREE);

            comments.push((range, !in_macro));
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
