//! The editor's region markers, `--#region` and `--#endregion`, read by the shared reader of `stanza-core`.
//! A marker is alone on its line, a `--` line comment and no doc comment, and the `#` is required,
//! because `-- region` is a word in a sentence as often as it is a marker.

use stanza_core::regions::MarkerSyntax;
use stanza_core::source::Source;

pub use stanza_core::regions::Marker;

// A `---` doc comment documents what follows it, and `--[[` opens a long comment.
const SYNTAX: MarkerSyntax = MarkerSyntax {
    prefix: "--",
    not_after_prefix: &['-', '['],
    hash_required: true,
};

/// Tells whether a comment's text is a region marker, paired or not.
#[must_use]
pub fn is_marker_text(text: &str) -> bool {
    SYNTAX.is_marker_text(text)
}

/// Tells whether a line reads as a closing marker with this name.
#[must_use]
pub fn closes_with(line: &str, name: &str) -> bool {
    SYNTAX.closes_with(line, name)
}

/// Every marker of a file in line order. Each `--#endregion` pairs with the innermost open `--#region`.
#[must_use]
pub fn read_markers(source: &Source) -> Vec<Marker> {
    SYNTAX.read_markers(source)
}
