//! The editor's region markers, `// #region` and `// #endregion`, read by the shared reader of `stanza-core`.
//! A marker is alone on its line, a `//` comment, no doc comment, and outside a macro body, and the `#` is optional.

use stanza_core::regions::MarkerSyntax;
use stanza_core::source::Source;

pub use stanza_core::regions::Marker;

const SYNTAX: MarkerSyntax = MarkerSyntax {
    prefix: "//",
    not_after_prefix: &['/', '!'],
    hash_required: false,
};

/// Tells whether a comment's text is a region marker, paired or not.
#[must_use]
pub fn is_marker_text(text: &str) -> bool {
    SYNTAX.is_marker_text(text)
}

/// Tells whether a line reads as a closing marker with this name, its indent left out.
#[must_use]
pub fn closes_with(line: &str, name: &str) -> bool {
    SYNTAX.closes_with(line, name)
}

/// Every marker of a file in line order. Each `#endregion` pairs with the innermost open `#region`.
#[must_use]
pub fn read_markers(source: &Source) -> Vec<Marker> {
    SYNTAX.read_markers(source)
}
