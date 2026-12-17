//! The globs of the `exclude` key and of `--exclude`, read as Python Stanza reads them.
//!
//! `*` matches within one path segment, `**` crosses directories, `?` matches one character of a segment, and `dir/**` skips a tree.
//! A glob matches a path from the working directory, a directory above it, or, when it holds no `/`, any one segment of it.
//! A path that exists is compared in its canonical form, as Python's `resolve()` does, so a link is read as the file it points at.

use std::path::{Component, Path, PathBuf};

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
enum Piece {
    /// `**/`: any number of whole directories, or none.
    Directories,
    /// `**`: anything, `/` included.
    Anything,
    /// `*`: anything but `/`.
    Star,
    /// `?`: one character but `/`.
    Question,
    Literal(char),
}

fn compile(pattern: &str) -> Vec<Piece> {
    let characters: Vec<char> = pattern.chars().collect();
    let mut pieces = Vec::new();
    let mut index = 0;

    while index < characters.len() {
        if characters[index..].starts_with(&['*', '*', '/']) {
            pieces.push(Piece::Directories);
            index += 3;
        } else if characters[index..].starts_with(&['*', '*']) {
            pieces.push(Piece::Anything);
            index += 2;
        } else {
            pieces.push(match characters[index] {
                '*' => Piece::Star,
                '?' => Piece::Question,
                other => Piece::Literal(other),
            });

            index += 1;
        }
    }

    pieces
}

// Matches the whole text, trying every length for the pieces that take a variable amount.
fn matches(pieces: &[Piece], text: &[char]) -> bool {
    let Some((piece, rest)) = pieces.split_first() else {
        return text.is_empty();
    };

    match piece {
        Piece::Literal(wanted) => text.first() == Some(wanted) && matches(rest, &text[1..]),
        Piece::Question => text.first().is_some_and(|c| *c != '/') && matches(rest, &text[1..]),
        Piece::Star => {
            let width = text.iter().take_while(|c| **c != '/').count();
            (0..=width).any(|taken| matches(rest, &text[taken..]))
        }
        Piece::Anything => (0..=text.len()).any(|taken| matches(rest, &text[taken..])),
        Piece::Directories => {
            if matches(rest, text) {
                return true;
            }

            // Take whole directories: up to and including each `/`.
            text.iter()
                .enumerate()
                .filter(|(_, c)| **c == '/')
                .any(|(slash, _)| matches(rest, &text[slash + 1..]))
        }
    }
}

fn anchored_name(text: &str) -> String {
    #[cfg(windows)]
    let text = text.to_ascii_lowercase();
    text.replace(std::path::MAIN_SEPARATOR, "/")
}

struct Compiled {
    anchored: bool,
    pieces: Vec<Piece>,

    // A glob with no `/` also matches any one segment of a path, as `*.min.lua` matches a file in any directory.
    any_segment: bool,
}

/// The globs of a run, compiled once, and the directory their paths are read from.
pub struct Exclusion {
    globs: Vec<Compiled>,
    working: PathBuf,

    // The working directory in its canonical form, found once, or none when it does not exist.
    canonical_working: Option<PathBuf>,
}

impl Exclusion {
    /// Compiles the globs, which read their paths from `working`.
    #[must_use]
    pub fn new(patterns: &[String], working: &Path) -> Self {
        let aliases = patterns.iter().filter_map(|pattern| {
            let path = Path::new(pattern);
            let prefix = path
                .ancestors()
                .find(|p| p.is_absolute() && !p.to_string_lossy().contains(['*', '?']))?;
            let real = crate::formatter::resolved(prefix);
            let suffix = path.strip_prefix(prefix).ok()?;
            (real != prefix && !real.to_string_lossy().contains(['*', '?']))
                .then(|| real.join(suffix).display().to_string())
        });
        let globs = patterns
            .iter()
            .map(|pattern| pattern.replace(std::path::MAIN_SEPARATOR, "/"))
            .chain(aliases)
            .map(|mut pattern| {
                let path = Path::new(&pattern);
                let anchored =
                    pattern.starts_with("./") || pattern.starts_with("../") || path.is_absolute();

                if anchored {
                    let relative = relative_to(path, working, None, cfg!(windows));
                    pattern = anchored_name(&working.join(relative).to_string_lossy());
                }

                let trimmed = pattern.trim_end_matches('/');
                let normalized = trimmed.strip_suffix("/**").unwrap_or(trimmed);

                Compiled {
                    anchored,
                    pieces: compile(normalized),
                    any_segment: !normalized.contains('/'),
                }
            })
            .collect();

        Self {
            globs,
            working: working.to_path_buf(),
            canonical_working: if patterns.is_empty() {
                None
            } else {
                std::fs::canonicalize(working).ok()
            },
        }
    }

    /// Tells whether any glob matches the path, a directory above it, or one segment of it.
    #[must_use]
    pub fn is_excluded(&self, path: &Path) -> bool {
        if self.is_empty() {
            return false;
        }

        let target = std::fs::canonicalize(self.working.join(path)).ok();

        self.matches_target(path, target.as_deref())
    }

    pub(crate) fn is_empty(&self) -> bool {
        self.globs.is_empty()
    }

    pub(crate) fn matches_target(&self, path: &Path, target: Option<&Path>) -> bool {
        let canonical = target.zip(self.canonical_working.as_deref());
        let relative = relative_to(path, &self.working, canonical, cfg!(windows));
        let segments = Self::segments(&relative);

        // The path itself and every directory above it.
        let candidates: Vec<Vec<char>> = (1..=segments.len())
            .map(|count| segments[..count].join("/").chars().collect())
            .collect();

        self.globs.iter().any(|glob| {
            if glob.anchored {
                return self.working.join(&relative).ancestors().any(|ancestor| {
                    let name = anchored_name(&ancestor.to_string_lossy());
                    matches(&glob.pieces, &name.chars().collect::<Vec<_>>())
                });
            }

            candidates
                .iter()
                .any(|candidate| matches(&glob.pieces, candidate))
                || (glob.any_segment
                    && segments
                        .iter()
                        .any(|segment| matches(&glob.pieces, &segment.chars().collect::<Vec<_>>())))
        })
    }

    fn segments(path: &Path) -> Vec<String> {
        path.components()
            .filter_map(|component| match component {
                Component::Normal(name) => Some(name.to_string_lossy().into_owned()),
                _ => None,
            })
            .collect()
    }
}

// The path below the working directory, as written when it lies elsewhere.
// Two paths that both exist are compared by their canonical forms first, so `\\?\C:\work` and `C:\work`,
// or a short and a long name of one directory, still meet, as Python's `resolve()` makes them.
fn relative_to(
    path: &Path,
    base: &Path,
    canonical: Option<(&Path, &Path)>,
    ignore_case: bool,
) -> PathBuf {
    if let Some(relative) = canonical.and_then(|(path, base)| strip_prefix(path, base, ignore_case))
    {
        return relative;
    }

    let absolute = base.join(path);
    let mut folded: Vec<Component> = Vec::new();

    for component in absolute.components() {
        match component {
            Component::CurDir => {}
            Component::ParentDir => {
                if matches!(folded.last(), Some(Component::Normal(_))) {
                    folded.pop();
                }
            }
            other => folded.push(other),
        }
    }

    let folded: PathBuf = folded.into_iter().collect();

    strip_prefix(&folded, base, ignore_case).unwrap_or(folded)
}

// The path below `base`, or none when it lies elsewhere. Windows paths differ in case without differing in meaning,
// so `C:\work` and `c:\Work` name one directory there, as Python's `resolve()` makes them.
fn strip_prefix(path: &Path, base: &Path, ignore_case: bool) -> Option<PathBuf> {
    let same = |a: &std::ffi::OsStr, b: &std::ffi::OsStr| {
        if ignore_case {
            a.to_string_lossy().to_lowercase() == b.to_string_lossy().to_lowercase()
        } else {
            a == b
        }
    };

    let mut rest = path.components();

    for expected in base.components() {
        if !same(rest.next()?.as_os_str(), expected.as_os_str()) {
            return None;
        }
    }

    Some(rest.collect())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn canonical_forms_meet_where_the_written_forms_do_not() {
        let written = Path::new("/short/src/a.lua");
        let base = Path::new("/short");

        let canonical = Some((Path::new("/long/src/a.lua"), Path::new("/long")));

        assert_eq!(
            relative_to(written, base, canonical, false),
            PathBuf::from("src/a.lua")
        );
        assert_eq!(
            relative_to(written, base, Some((Path::new("/else/a.lua"), base)), false),
            PathBuf::from("src/a.lua")
        );
        assert_eq!(
            relative_to(written, base, None, false),
            PathBuf::from("src/a.lua")
        );
        assert_eq!(
            relative_to(Path::new("/else/a.lua"), base, None, false),
            PathBuf::from("/else/a.lua")
        );
    }

    #[test]
    fn the_case_of_a_path_matters_only_where_the_file_system_ignores_it() {
        assert_eq!(
            strip_prefix(Path::new("/Work/src/a.lua"), Path::new("/work"), true),
            Some(PathBuf::from("src/a.lua"))
        );
        assert_eq!(
            strip_prefix(Path::new("/Work/src/a.lua"), Path::new("/work"), false),
            None
        );
        assert_eq!(
            strip_prefix(Path::new("/work/src/a.lua"), Path::new("/work"), false),
            Some(PathBuf::from("src/a.lua"))
        );
        assert_eq!(
            strip_prefix(Path::new("/other/a.lua"), Path::new("/work"), true),
            None
        );
    }

    fn excluded(patterns: &[&str], path: &str) -> bool {
        let patterns: Vec<String> = patterns.iter().map(|p| (*p).to_string()).collect();

        Exclusion::new(&patterns, Path::new("/work")).is_excluded(Path::new(path))
    }

    #[test]
    fn a_glob_with_no_slash_matches_any_segment() {
        assert!(excluded(&["*.min.lua"], "lib/a.min.lua"));
        assert!(excluded(&["vendor"], "src/vendor/a.rs"));
        assert!(!excluded(&["vendor"], "src/vendors/a.rs"));
    }

    #[test]
    fn a_glob_with_a_slash_reads_the_path_from_the_working_directory() {
        assert!(excluded(&["generated/**"], "generated/a.rs"));
        assert!(excluded(&["generated/"], "generated/deep/a.rs"));
        assert!(excluded(&["src/*.rs"], "src/a.rs"));
        assert!(!excluded(&["src/*.rs"], "src/deep/a.rs"));

        // Once `/**` is dropped, `generated` holds no `/`, so it names a directory at any depth, as in Python Stanza.
        assert!(excluded(&["generated/**"], "src/generated/a.rs"));
        assert!(!excluded(&["gen/code/**"], "src/gen/code/a.rs"));
    }

    #[test]
    fn an_exclusion_with_an_explicit_start_matches_only_there() {
        let working = std::env::current_dir().unwrap();
        let file = working.join("generated/a.rs");

        for pattern in [
            "./generated/".to_string(),
            "./generated/**".to_string(),
            file.to_string_lossy().into_owned(),
            file.parent().unwrap().to_string_lossy().into_owned(),
        ] {
            let exclusion = Exclusion::new(&[pattern], &working);

            assert!(exclusion.is_excluded(Path::new("generated/a.rs")));
            assert!(!exclusion.is_excluded(Path::new("src/generated/a.rs")));
        }
    }

    #[cfg(windows)]
    #[test]
    fn windows_exclusions_accept_native_separators() {
        assert!(excluded(&[r".\GENERATED\*.RS"], "generated/a.rs"));
        assert!(excluded(&["./generated/?.rs"], "generated/\u{130}.rs"));
        assert!(!excluded(&["GENERATED"], "generated/a.rs"));
        assert!(excluded(&[r".\generated\"], "generated/a.rs"));
        assert!(!excluded(&[r".\generated\"], "src/generated/a.rs"));
        assert!(excluded(&[r"generated\"], "src/generated/a.rs"));
    }

    #[test]
    fn a_double_star_crosses_directories() {
        assert!(excluded(&["**/gen/*.rs"], "gen/a.rs"));
        assert!(excluded(&["**/gen/*.rs"], "a/b/gen/a.rs"));
        assert!(excluded(&["src/**/*.rs"], "src/a/b/c.rs"));
        assert!(!excluded(&["src/**/*.rs"], "other/a/b/c.rs"));
    }

    #[test]
    fn a_question_mark_is_one_character() {
        assert!(excluded(&["a?.rs"], "ab.rs"));
        assert!(!excluded(&["a?.rs"], "abc.rs"));
    }

    #[cfg(unix)]
    #[test]
    fn an_absolute_path_below_the_working_directory_reads_as_relative() {
        assert!(excluded(&["generated/**"], "/work/generated/a.rs"));
    }

    #[test]
    fn no_glob_excludes_nothing() {
        assert!(!excluded(&[], "a.rs"));
    }
}
