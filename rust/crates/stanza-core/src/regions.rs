//! The editor's region markers, such as `// #region` and `--#endregion`, and the pairs they form.
//!
//! A language gives the syntax of its markers as a `MarkerSyntax`: the line comment prefix,
//! the characters that make a comment after that prefix a doc comment or a block comment, and whether the `#` is required.

use std::collections::HashMap;

use crate::edit::Edit;
use crate::model::UnitKind;
use crate::options::RegionPadding;
use crate::rules::{ClaimContext, Rule};
use crate::session::Finding;
use crate::source::Source;
use crate::suppress::Suppressions;

/// How a language writes a region marker.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct MarkerSyntax {
    /// The line comment prefix, as `//` or `--`.
    pub prefix: &'static str,

    /// The characters that, directly after the prefix, make the comment no marker, as `/` and `!` for a Rust doc comment.
    pub not_after_prefix: &'static [char],

    /// Whether the `#` before the keyword is required. Rust takes a marker without it, and Lua does not.
    pub hash_required: bool,
}

/// A marker comment: alone on its line, a line comment, and no doc comment.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Marker {
    pub line: usize,
    pub opens: bool,

    /// The text after the keyword, trimmed, up to a trailing `stanza:` comment.
    pub name: String,

    /// A `stanza:` comment that trails the name on the marker's line, which silences as a comment of its own does.
    pub directive: Option<String>,

    /// The line of the marker that closes or opens the region with this one, when the marker pairs.
    pub partner: Option<usize>,
}

impl MarkerSyntax {
    /// Tells whether a comment's text is a region marker, paired or not.
    #[must_use]
    pub fn is_marker_text(&self, text: &str) -> bool {
        self.read_marker(text).is_some()
    }

    /// Tells whether a line reads as a closing marker with this name, its indent left out.
    #[must_use]
    pub fn closes_with(&self, line: &str, name: &str) -> bool {
        self.read_marker(line.trim_start()) == Some((false, name))
    }

    /// Reads the keyword of a comment: `Some(true)` for `region`, `Some(false)` for `endregion`, with the name after it.
    fn read_marker<'a>(&self, text: &'a str) -> Option<(bool, &'a str)> {
        self.read_parts(text).map(|(opens, name, _)| (opens, name))
    }

    fn read_parts<'a>(&self, text: &'a str) -> Option<(bool, &'a str, Option<&'a str>)> {
        let body = text.strip_prefix(self.prefix)?;

        if body.starts_with(self.not_after_prefix) {
            return None;
        }

        let body = body.trim_start();
        let body = match body.strip_prefix('#') {
            Some(body) => body,
            None if self.hash_required => return None,
            None => body,
        };

        let (opens, rest) = if let Some(rest) = body.strip_prefix("endregion") {
            (false, rest)
        } else {
            (true, body.strip_prefix("region")?)
        };

        if !(rest.is_empty() || rest.starts_with(char::is_whitespace)) {
            return None;
        }

        let (name, directive) = self.split_directive(rest);
        Some((opens, name.trim(), directive))
    }

    // A run of slashes or dashes can start a directive only if the whole run precedes "stanza:".
    fn split_directive<'a>(&self, rest: &'a str) -> (&'a str, Option<&'a str>) {
        let Some(mark) = self.prefix.chars().next() else {
            return (rest, None);
        };
        let mut tail = rest;
        while let Some(start) = tail.find(self.prefix) {
            #[cfg(test)]
            PREFIXES.set(PREFIXES.get() + 1);
            let candidate = &tail[start..];
            tail = candidate.trim_start_matches(mark).trim_start();
            if tail.starts_with("stanza:") {
                return (
                    &rest[..rest.len() - candidate.len()],
                    Some(candidate.trim_end()),
                );
            }
        }
        (rest, None)
    }

    /// Every marker of a file in line order. Each closing marker pairs with the innermost open one.
    #[must_use]
    pub fn read_markers(&self, source: &Source) -> Vec<Marker> {
        let mut markers: Vec<Marker> = source
            .comments()
            .iter()
            .filter(|comment| {
                comment.standalone && comment.silences && comment.first_line == comment.last_line
            })
            .filter_map(|comment| {
                let (opens, name, directive) = self.read_parts(&comment.text)?;
                Some(Marker {
                    line: comment.first_line,
                    opens,
                    name: name.to_string(),
                    directive: directive.map(str::to_owned),
                    partner: None,
                })
            })
            .collect();

        markers.sort_by_key(|marker| marker.line);

        let mut open: Vec<usize> = Vec::new();

        for index in 0..markers.len() {
            if markers[index].opens {
                open.push(index);
            } else if let Some(start) = open.pop() {
                markers[index].partner = Some(markers[start].line);
                markers[start].partner = Some(markers[index].line);
            }
        }

        markers
    }
}

/// Tells whether `region-padding = "tight"` leaves a gap to the text: the gap inside a region, below its opening marker
/// or above its closing one. No `Separate` or `Gather` rule takes such a gap, so it gets no blank line and keeps one already there,
/// as in Python; a `Keep` rule still removes one.
#[must_use]
pub fn tight_inside(context: &ClaimContext) -> bool {
    context.model.region_padding == RegionPadding::Tight
        && (context.previous().kind == UnitKind::RegionOpen
            || context.following().kind == UnitKind::RegionClose)
}

/// Only the markers in the body's line range can belong to it.
#[must_use]
pub fn markers_in(markers: &[Marker], lines: std::ops::Range<usize>) -> &[Marker] {
    let rest = &markers[markers.partition_point(|m| m.line < lines.start)..];
    &rest[..rest.partition_point(|m| m.line < lines.end)]
}

/// A closing marker takes the name of its opening marker unless a comment silences the rename.
/// The language writes the new line and checks that it reads back as the same name.
#[must_use]
pub fn find_renames(
    markers: &[Marker],
    suppressions: &Suppressions,
    rule: &Rule,
    rename: impl Fn(&Marker, &str) -> Option<String>,
) -> Vec<Finding> {
    let openings: HashMap<_, _> = markers
        .iter()
        .filter(|marker| marker.opens && marker.partner.is_some())
        .map(|marker| (marker.line, marker))
        .collect();

    markers
        .iter()
        .filter(|marker| !marker.opens)
        .filter_map(|close| {
            let line = close.partner?;
            #[cfg(test)]
            PARTNERS.set(PARTNERS.get() + 1);
            let open = openings.get(&line)?;

            // An unnamed region is left alone, and a closing marker that keeps the name is clean.
            if open.name.is_empty() || close.name == open.name {
                return None;
            }

            // A comment on the closing marker, or directly above it inside the region, speaks for it,
            // as a comment that leads a unit does. A comment above the opening marker speaks for the region, not the name.
            let start = suppressions.lead_start(close.line).max(open.line + 1);

            if suppressions.silences(rule.name, &(start..=close.line)) {
                return None;
            }

            let text = rename(close, &open.name)?;

            Some(Finding {
                rule: rule.name,
                message: rule.message,
                line: close.line,
                edit: Edit::ReplaceLine {
                    line: close.line,
                    text,
                },
            })
        })
        .collect()
}

#[cfg(test)]
thread_local! {
    static PREFIXES: std::cell::Cell<usize> = const { std::cell::Cell::new(0) };
    static PARTNERS: std::cell::Cell<usize> = const { std::cell::Cell::new(0) };
}

#[cfg(test)]
mod tests {
    use super::MarkerSyntax;

    const RUST: MarkerSyntax = MarkerSyntax {
        prefix: "//",
        not_after_prefix: &['/', '!'],
        hash_required: false,
    };

    const LUA: MarkerSyntax = MarkerSyntax {
        prefix: "--",
        not_after_prefix: &['-', '['],
        hash_required: true,
    };

    #[test]
    fn reads_a_rust_marker_with_or_without_the_hash() {
        assert_eq!(RUST.read_marker("// #region Names"), Some((true, "Names")));
        assert_eq!(RUST.read_marker("//region"), Some((true, "")));
        assert_eq!(
            RUST.read_marker("// #endregion Names"),
            Some((false, "Names"))
        );
        assert_eq!(RUST.read_marker("// #regions"), None);
        assert_eq!(RUST.read_marker("/// #region"), None);
        assert_eq!(RUST.read_marker("//! #region"), None);
        assert_eq!(RUST.read_marker("// a #region"), None);
    }

    #[test]
    fn reads_a_lua_marker_with_or_without_a_space_before_the_hash() {
        assert_eq!(LUA.read_marker("--#region Names"), Some((true, "Names")));
        assert_eq!(LUA.read_marker("-- #region"), Some((true, "")));
        assert_eq!(
            LUA.read_marker("--#endregion Names"),
            Some((false, "Names"))
        );
        assert_eq!(LUA.read_marker("-- #endregion"), Some((false, "")));
    }

    #[test]
    fn reads_no_lua_marker_in_other_comments() {
        assert_eq!(LUA.read_marker("-- region"), None);
        assert_eq!(LUA.read_marker("--#regions"), None);
        assert_eq!(LUA.read_marker("---#region"), None);
        assert_eq!(LUA.read_marker("--[[ #region ]]"), None);
        assert_eq!(LUA.read_marker("-- a #region"), None);
    }

    #[test]
    fn reads_a_trailing_stanza_comment_as_no_part_of_the_name() {
        assert_eq!(
            RUST.read_marker("// #endregion // stanza: ignore"),
            Some((false, ""))
        );
        assert_eq!(
            RUST.read_marker("// #endregion A //stanza: ignore x"),
            Some((false, "A"))
        );
        assert_eq!(
            RUST.read_marker("// #endregion A // note"),
            Some((false, "A // note"))
        );
        assert_eq!(
            LUA.read_marker("--#endregion -- stanza: ignore"),
            Some((false, ""))
        );
        assert_eq!(
            LUA.read_marker("--#endregion A --stanza: ignore x"),
            Some((false, "A"))
        );
        assert_eq!(
            LUA.read_marker("--#endregion A -- note"),
            Some((false, "A -- note"))
        );
    }

    #[test]
    fn a_renamed_marker_reads_back_as_its_name() {
        assert!(RUST.closes_with("    // #endregion Fields (mutable)", "Fields (mutable)"));
        assert!(!RUST.closes_with("// #endregion Fields", "Other"));
        assert!(!RUST.closes_with("/// #endregion Fields", "Fields"));
    }

    #[test]
    fn a_banner_checks_each_run_of_prefix_characters_once() {
        for syntax in [RUST, LUA] {
            let run = syntax.prefix.repeat(512);
            let name = format!("Ä {run} banner");
            let text = format!("{} #region {name} {run} stanza: ignore", syntax.prefix);
            let mut source = super::Source::new(&text);
            source.mark_comment(0..text.len());
            super::PREFIXES.set(0);
            let markers = syntax.read_markers(&source);
            assert_eq!(markers[0].name, name);
            assert_eq!(
                markers[0].directive.as_deref(),
                Some(format!("{run} stanza: ignore").as_str())
            );
            assert_eq!(super::PREFIXES.get(), 2);
        }
    }

    #[test]
    fn renaming_consults_one_partner_per_paired_close() {
        let rule = super::Rule {
            name: "rename",
            message: "rename",
            role: crate::rules::Role::Rewrite,
            level: crate::levels::RuleLevel::Stanza,
            claim: |_| false,
        };
        let text = format!(
            "// #endregion\n{}// #region X\n// #endregion // stanza: ignore rename\n// #region\n",
            "// #region A\n// #region B\n// #endregion B\n// #endregion\n".repeat(128)
        );
        let mut source = super::Source::new(&text);
        let mut start = 0;
        for line in text.lines() {
            source.mark_comment(start..start + line.len());
            start += line.len() + 1;
        }
        let markers = RUST.read_markers(&source);
        super::PARTNERS.set(0);
        let findings = super::find_renames(
            &markers,
            &super::Suppressions::read_with_markers(&source, &markers),
            &rule,
            |_, name| Some(name.into()),
        );
        assert_eq!(findings.len(), 128);
        assert_eq!(super::PARTNERS.get(), 257);
    }
}
