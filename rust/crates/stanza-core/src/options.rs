//! The options of the rules, which a table may set beside the keys every table takes.
//!
//! A tool names the options its table accepts in its `TableSpec`, so a key that one language reads stays an error in another
//! until that language turns it on. The core parses each option, so every language reads it alike.

use toml::{Table, Value};

use crate::error::ConfigError;

/// The key that selects the receivers whose operations form receiver groups.
pub const RECEIVER_ROOTS: &str = "receiver-roots";

/// The key that chooses when two selected receivers are the same: by the first name of their path or by the whole path.
pub const RECEIVER_COMPARISON: &str = "receiver-comparison";

/// The key that chooses whether `separate-region-markers` writes the blank lines inside a region too.
pub const REGION_PADDING: &str = "region-padding";

/// The key that chooses when to separate an explicit value return.
pub const RETURN_GAPS: &str = "return-gaps";

/// Every option a table may accept, in the order the metadata lists them.
pub const ALL: [&str; 4] = [
    RECEIVER_ROOTS,
    RECEIVER_COMPARISON,
    REGION_PADDING,
    RETURN_GAPS,
];

/// The receivers that `receiver-roots` selects.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub enum ReceiverRoots {
    /// No receiver: the default, and the value of an empty list.
    #[default]
    None,
    /// Every receiver that is a path of names: the value `["*"]`.
    All,
    /// The receivers whose path holds one of these names.
    Names(Vec<String>),
}

impl ReceiverRoots {
    /// Tells whether a receiver, given as the names of its path, is selected.
    #[must_use]
    pub fn selects(&self, path: &[&str]) -> bool {
        match self {
            Self::None => false,
            Self::All => !path.is_empty(),
            Self::Names(names) => path
                .iter()
                .any(|segment| names.iter().any(|name| name == segment)),
        }
    }
}

/// When two selected receivers are the same, as `receiver-comparison` chooses.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq)]
pub enum ReceiverComparison {
    /// The first name of the path: the default, as in C#.
    #[default]
    Root,
    /// The whole path, without the method called or the field assigned.
    Path,
}

impl ReceiverComparison {
    /// The words of the key, in the order an error lists them.
    pub const WORDS: [&str; 2] = ["root", "path"];

    /// Reads a word of the key, or `None` for a word it does not list.
    #[must_use]
    pub fn parse(word: &str) -> Option<Self> {
        match word {
            "root" => Some(Self::Root),
            "path" => Some(Self::Path),
            _ => None,
        }
    }

    /// The part of a selected path that tells two receivers apart: its first name, or all of it.
    #[must_use]
    pub fn compared<'a, 'b>(self, path: &'a [&'b str]) -> &'a [&'b str] {
        match self {
            Self::Root => &path[..path.len().min(1)],
            Self::Path => path,
        }
    }
}

/// Which blank lines beside a region marker `separate-region-markers` writes, as `region-padding` chooses.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq)]
pub enum RegionPadding {
    /// A blank line on each side of a marker: the default, as in C#.
    #[default]
    Padded,
    /// Only the blank lines outside a region, above its opening marker and below its closing one.
    Tight,
}

impl RegionPadding {
    /// The words of the key, in the order an error lists them.
    pub const WORDS: [&str; 2] = ["padded", "tight"];

    /// Reads a word of the key, or `None` for a word it does not list.
    #[must_use]
    pub fn parse(word: &str) -> Option<Self> {
        match word {
            "padded" => Some(Self::Padded),
            "tight" => Some(Self::Tight),
            _ => None,
        }
    }
}

/// The stanzas that need a blank line before an explicit value return.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq)]
pub enum ReturnGaps {
    #[default]
    Multiline,
    MultilineOrUnrelated,
    Unrelated,
}

impl ReturnGaps {
    pub const WORDS: [&str; 3] = ["multiline", "multiline-or-unrelated", "unrelated"];

    #[must_use]
    pub fn parse(word: &str) -> Option<Self> {
        match word {
            "multiline" => Some(Self::Multiline),
            "multiline-or-unrelated" => Some(Self::MultilineOrUnrelated),
            "unrelated" => Some(Self::Unrelated),
            _ => None,
        }
    }
}

/// The options of a run, which a language reads while it reads a file.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct Options {
    pub receiver_roots: ReceiverRoots,
    pub receiver_comparison: ReceiverComparison,
    pub region_padding: RegionPadding,
    pub return_gaps: ReturnGaps,
}

impl Options {
    /// Reads the options of a table, and refuses a value of the wrong shape. The caller has refused the keys the tool does not accept.
    pub fn from_table(table: &Table, name: &str) -> Result<Self, ConfigError> {
        let receiver_roots = match table.get(RECEIVER_ROOTS) {
            None => ReceiverRoots::None,
            Some(value) => read_receiver_roots(value, name)?,
        };

        let receiver_comparison = match table.get(RECEIVER_COMPARISON) {
            None => ReceiverComparison::default(),
            Some(value) => value
                .as_str()
                .and_then(ReceiverComparison::parse)
                .ok_or_else(|| {
                    ConfigError::new(format!(
                        "'{RECEIVER_COMPARISON}' in [{name}] must be one of: {}.",
                        ReceiverComparison::WORDS.join(", ")
                    ))
                })?,
        };

        let region_padding = match table.get(REGION_PADDING) {
            None => RegionPadding::default(),
            Some(value) => value
                .as_str()
                .and_then(RegionPadding::parse)
                .ok_or_else(|| {
                    ConfigError::new(format!(
                        "'{REGION_PADDING}' in [{name}] must be one of: {}.",
                        RegionPadding::WORDS.join(", ")
                    ))
                })?,
        };

        let return_gaps = match table.get(RETURN_GAPS) {
            None => ReturnGaps::default(),
            Some(value) => value.as_str().and_then(ReturnGaps::parse).ok_or_else(|| {
                ConfigError::new(format!(
                    "'{RETURN_GAPS}' in [{name}] must be one of: {}.",
                    ReturnGaps::WORDS.join(", ")
                ))
            })?,
        };

        Ok(Self {
            receiver_roots,
            receiver_comparison,
            region_padding,
            return_gaps,
        })
    }
}

/// Reads the value of `--receiver-roots`: names parted by commas, as the list of the key holds them, or `*`.
/// An empty value selects no receiver, and a value of the wrong shape is an error that names the flag.
pub fn parse_receiver_roots(value: &str) -> Result<ReceiverRoots, String> {
    // An empty value is the empty list; otherwise each entry between commas is one, so a blank entry is an error, as in the key.
    let names: Vec<String> = if value.is_empty() {
        Vec::new()
    } else {
        value
            .split(',')
            .map(|name| name.trim().to_string())
            .collect()
    };

    check_receiver_roots(names).ok_or_else(|| {
        format!("--{RECEIVER_ROOTS} '{value}' must be names parted by commas, or *.")
    })
}

/// Reads the value of `--receiver-comparison`, and names the flag in the error.
pub fn parse_receiver_comparison(value: &str) -> Result<ReceiverComparison, String> {
    ReceiverComparison::parse(value).ok_or_else(|| {
        format!(
            "--{RECEIVER_COMPARISON} '{value}' must be one of: {}.",
            ReceiverComparison::WORDS.join(", ")
        )
    })
}

/// Reads the value of `--region-padding`, and names the flag in the error.
pub fn parse_region_padding(value: &str) -> Result<RegionPadding, String> {
    RegionPadding::parse(value).ok_or_else(|| {
        format!(
            "--{REGION_PADDING} '{value}' must be one of: {}.",
            RegionPadding::WORDS.join(", ")
        )
    })
}

/// Reads the value of `--return-gaps`, and names the flag in the error.
pub fn parse_return_gaps(value: &str) -> Result<ReturnGaps, String> {
    ReturnGaps::parse(value).ok_or_else(|| {
        format!(
            "--{RETURN_GAPS} '{value}' must be one of: {}.",
            ReturnGaps::WORDS.join(", ")
        )
    })
}

// A list of names, each a name a path can hold, or the one entry `*`.
fn read_receiver_roots(value: &Value, name: &str) -> Result<ReceiverRoots, ConfigError> {
    let message = || {
        ConfigError::new(format!(
            "'{RECEIVER_ROOTS}' in [{name}] must be a list of names, or [\"*\"]."
        ))
    };

    let Value::Array(items) = value else {
        return Err(message());
    };

    let names: Vec<String> = items
        .iter()
        .map(|item| item.as_str().map(str::to_string).ok_or_else(message))
        .collect::<Result<_, _>>()?;

    check_receiver_roots(names).ok_or_else(message)
}

// The selection a list of entries makes, or `None` for a list of the wrong shape.
fn check_receiver_roots(names: Vec<String>) -> Option<ReceiverRoots> {
    if names.is_empty() {
        return Some(ReceiverRoots::None);
    }

    if names.iter().any(|entry| entry == "*") {
        return (names.len() == 1).then_some(ReceiverRoots::All);
    }

    names
        .iter()
        .all(|entry| is_name(entry))
        .then_some(ReceiverRoots::Names(names))
}

// A name as a path writes it: a letter or an underscore, then letters, digits and underscores, and not `_` alone.
fn is_name(text: &str) -> bool {
    let mut characters = text.chars();

    characters
        .next()
        .is_some_and(|first| first.is_alphabetic() || first == '_')
        && characters.all(|character| character.is_alphanumeric() || character == '_')
        && text != "_"
}

#[cfg(test)]
mod tests {
    use super::*;

    fn read(text: &str) -> Result<Options, ConfigError> {
        Options::from_table(&text.parse::<Table>().expect("TOML"), "rust")
    }

    #[test]
    fn no_key_and_an_empty_list_select_no_receiver() {
        assert_eq!(read("").expect("reads").receiver_roots, ReceiverRoots::None);
        assert_eq!(
            read("receiver-roots = []").expect("reads").receiver_roots,
            ReceiverRoots::None
        );
    }

    #[test]
    fn a_star_selects_every_receiver_and_a_name_selects_a_path_that_holds_it() {
        let all = read("receiver-roots = [\"*\"]")
            .expect("reads")
            .receiver_roots;
        let named = read("receiver-roots = [\"db\", \"cache\"]")
            .expect("reads")
            .receiver_roots;

        assert!(all.selects(&["anything"]));
        assert!(named.selects(&["service", "db", "items"]));
        assert!(!named.selects(&["dbs"]));
        assert!(!ReceiverRoots::None.selects(&["db"]));
    }

    #[test]
    fn the_comparison_is_root_unless_the_key_says_path() {
        assert_eq!(
            read("").expect("reads").receiver_comparison,
            ReceiverComparison::Root
        );
        assert_eq!(
            read("receiver-comparison = \"path\"")
                .expect("reads")
                .receiver_comparison,
            ReceiverComparison::Path
        );
        assert_eq!(ReceiverComparison::Root.compared(&["db", "items"]), ["db"]);
        assert_eq!(
            ReceiverComparison::Path.compared(&["db", "items"]),
            ["db", "items"]
        );

        for text in ["receiver-comparison = \"full\"", "receiver-comparison = 1"] {
            assert_eq!(
                read(text).expect_err("refused").to_string(),
                "'receiver-comparison' in [rust] must be one of: root, path.",
                "{text}"
            );
        }
    }

    #[test]
    fn the_flags_read_the_values_the_keys_take() {
        assert_eq!(parse_receiver_roots("*"), Ok(ReceiverRoots::All));
        assert_eq!(parse_receiver_roots(""), Ok(ReceiverRoots::None));
        assert_eq!(
            parse_receiver_roots("db, cache"),
            Ok(ReceiverRoots::Names(vec!["db".into(), "cache".into()]))
        );
        assert_eq!(
            parse_receiver_roots("a.b"),
            Err("--receiver-roots 'a.b' must be names parted by commas, or *.".to_string())
        );

        for blank in ["db,,cache", ",", " ", "db,"] {
            assert!(parse_receiver_roots(blank).is_err(), "{blank}");
        }
        assert_eq!(
            parse_receiver_comparison("path"),
            Ok(ReceiverComparison::Path)
        );
        assert_eq!(
            parse_receiver_comparison("full"),
            Err("--receiver-comparison 'full' must be one of: root, path.".to_string())
        );
    }

    #[test]
    fn a_value_of_the_wrong_shape_is_an_error_that_names_the_key() {
        for text in [
            "receiver-roots = \"db\"",
            "receiver-roots = [1]",
            "receiver-roots = [\"\"]",
            "receiver-roots = [\"a.b\"]",
            "receiver-roots = [\"_\"]",
            "receiver-roots = [\"*\", \"db\"]",
        ] {
            assert_eq!(
                read(text).expect_err("refused").to_string(),
                "'receiver-roots' in [rust] must be a list of names, or [\"*\"].",
                "{text}"
            );
        }
    }
}
