//! Reads which rules a run enables, from the table of the tool in `stanza.toml` or `.stanza.toml`.
//!
//! One file serves every language: the Rust tool reads its `[rust]` table and the Lua tool its `[lua]` table,
//! and each ignores the other. The file is the nearest one from the working directory upward that holds the table of the tool.

use std::path::{Path, PathBuf};

use toml::{Table, Value};

use crate::error::ConfigError;
use crate::levels::Level;
use crate::options::Options;
use crate::rules::Rule;

/// The names of the files a configuration may live in, in the order a directory is searched.
pub const FILE_NAMES: [&str; 2] = ["stanza.toml", ".stanza.toml"];

/// The keys of a table. An unknown key is an error.
pub const KEYS: [&str; 5] = ["level", "enable", "disable", "exclude", "formatter"];

/// The value of `formatter` that detects the formatter on the path.
pub const AUTO: &str = "auto";

/// The value of `formatter` that runs no formatter.
pub const NO_FORMATTER: &str = "none";

/// What a tool knows about its own table: its name and the formatter words it accepts.
#[derive(Debug, Clone, Copy)]
pub struct TableSpec {
    /// The name of the table: `rust` or `lua`.
    pub table: &'static str,

    /// The words of `formatter`: `auto`, the name of the formatter and `none`.
    pub formatters: &'static [&'static str],

    /// The options of the rules the table accepts beside `KEYS`, from `options::ALL`. Any other is an unknown key.
    pub options: &'static [&'static str],
}

/// The choices of a run: the level, the rules added to it and removed from it, the paths it skips and the formatter.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Config {
    pub level: Level,
    pub enable: Vec<String>,
    pub disable: Vec<String>,
    pub exclude: Vec<String>,
    pub formatter: String,

    /// The options of the rules, such as the receivers `receiver-roots` selects.
    pub options: Options,
}

impl Default for Config {
    fn default() -> Self {
        Self {
            level: Level::DEFAULT,
            enable: Vec::new(),
            disable: Vec::new(),
            exclude: Vec::new(),
            formatter: AUTO.to_string(),
            options: Options::default(),
        }
    }
}

impl Config {
    /// Reads a table, and refuses an unknown key, a value of the wrong type, an unknown level, formatter or rule.
    pub fn from_table(
        table: &Table,
        spec: &TableSpec,
        rules: &[Rule],
    ) -> Result<Self, ConfigError> {
        let name = spec.table;

        let mut unknown: Vec<&str> = table
            .keys()
            .map(String::as_str)
            .filter(|key| !KEYS.contains(key) && !spec.options.contains(key))
            .collect();

        unknown.sort_unstable();

        if !unknown.is_empty() {
            return Err(ConfigError::new(format!(
                "Unknown key in [{name}]: {}.",
                unknown.join(", ")
            )));
        }

        let level = match table.get("level") {
            None => Level::DEFAULT,
            Some(Value::String(word)) => Level::parse(word).ok_or_else(|| {
                ConfigError::new(format!(
                    "'level' in [{name}] must be one of: {}.",
                    level_words()
                ))
            })?,
            Some(_) => {
                return Err(ConfigError::new(format!(
                    "'level' in [{name}] must be a string."
                )));
            }
        };

        let formatter = match table.get("formatter") {
            None => AUTO.to_string(),
            Some(Value::String(word)) if spec.formatters.contains(&word.as_str()) => word.clone(),
            Some(Value::String(_)) => {
                return Err(ConfigError::new(format!(
                    "'formatter' in [{name}] must be one of: {}.",
                    spec.formatters.join(", ")
                )));
            }
            Some(_) => {
                return Err(ConfigError::new(format!(
                    "'formatter' in [{name}] must be a string."
                )));
            }
        };

        let enable = read_strings(table, "enable", name)?;
        let disable = read_strings(table, "disable", name)?;
        let exclude = read_strings(table, "exclude", name)?;

        check_names(&enable, rules, &format!("'enable' in [{name}]"))?;
        check_names(&disable, rules, &format!("'disable' in [{name}]"))?;

        let options = Options::from_table(table, name)?;

        Ok(Self {
            level,
            enable,
            disable,
            exclude,
            formatter,
            options,
        })
    }

    /// Adds the choices of the command line on top: a level replaces the level, and rules add to the lists.
    pub fn override_with(
        mut self,
        level: Option<Level>,
        enable: &[String],
        disable: &[String],
        rules: &[Rule],
    ) -> Result<Self, ConfigError> {
        check_names(enable, rules, "--enable")?;
        check_names(disable, rules, "--disable")?;

        if let Some(level) = level {
            self.level = level;
        }

        self.enable.extend_from_slice(enable);
        self.disable.extend_from_slice(disable);

        Ok(self)
    }

    /// The rules the run enables: those of the level, plus the rules `enable` names, minus the rules `disable` names.
    ///
    /// `disable` applies last, so a rule that both name stays off. The order of `rules` is kept, because it is the owner order.
    #[must_use]
    pub fn enabled_rules(&self, rules: &[Rule]) -> Vec<Rule> {
        rules
            .iter()
            .filter(|rule| {
                let on =
                    self.level.enables(rule.level) || self.enable.iter().any(|n| n == rule.name);

                on && !self.disable.iter().any(|n| n == rule.name)
            })
            .copied()
            .collect()
    }
}

fn level_words() -> String {
    Level::ALL.map(Level::name).join(", ")
}

fn read_strings(table: &Table, key: &str, name: &str) -> Result<Vec<String>, ConfigError> {
    let Some(value) = table.get(key) else {
        return Ok(Vec::new());
    };

    let message = || ConfigError::new(format!("'{key}' in [{name}] must be a list of strings."));

    let Value::Array(items) = value else {
        return Err(message());
    };

    items
        .iter()
        .map(|item| item.as_str().map(str::to_string).ok_or_else(message))
        .collect()
}

fn check_names(names: &[String], rules: &[Rule], origin: &str) -> Result<(), ConfigError> {
    for name in names {
        if !rules.iter().any(|rule| rule.name == name) {
            return Err(ConfigError::new(format!(
                "{origin} names the unknown rule '{name}'."
            )));
        }
    }

    Ok(())
}

/// Reads a configuration file into a table, which a syntax error or an unreadable file refuses.
pub fn read_table(path: &Path) -> Result<Table, ConfigError> {
    let text = std::fs::read_to_string(path)
        .map_err(|error| ConfigError::new(format!("Cannot read {}: {error}", path.display())))?;

    text.parse::<Table>()
        .map_err(|error| ConfigError::new(format!("Cannot read {}: {error}", path.display())))
}

/// Finds the nearest configuration file that holds the table, from a directory upward.
///
/// A directory holds `stanza.toml` or `.stanza.toml`, and `stanza.toml` wins. A file without the table is passed over.
pub fn find_file(start: &Path, table: &str) -> Result<Option<PathBuf>, ConfigError> {
    for directory in start.ancestors() {
        for name in FILE_NAMES {
            let candidate = directory.join(name);

            // Let read_table report a broken link before a fix can use the defaults.
            let should_read = match candidate.metadata() {
                Ok(metadata) => metadata.is_file(),
                Err(_) => candidate.is_symlink(),
            };

            if should_read && read_table(&candidate)?.contains_key(table) {
                return Ok(Some(candidate));
            }
        }
    }

    Ok(None)
}

/// Loads the configuration of a run: the file named, else the nearest one with the table, else the defaults.
///
/// The file that was read comes back with it. A named file without the table gives the defaults.
pub fn load(
    named: Option<&Path>,
    start: &Path,
    spec: &TableSpec,
    rules: &[Rule],
) -> Result<(Config, Option<PathBuf>), ConfigError> {
    let file = match named {
        Some(path) => Some(path.to_path_buf()),
        None => find_file(start, spec.table)?,
    };

    let Some(file) = file else {
        return Ok((Config::default(), None));
    };

    let document = read_table(&file)?;

    let config = match document.get(spec.table) {
        None => Config::default(),
        Some(Value::Table(table)) => Config::from_table(table, spec, rules)?,
        Some(_) => {
            return Err(ConfigError::new(format!(
                "[{}] must be a table.",
                spec.table
            )));
        }
    };

    Ok((config, Some(file)))
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::levels::RuleLevel;
    use crate::rules::Role;

    fn rule(name: &'static str, level: RuleLevel) -> Rule {
        Rule {
            name,
            message: "",
            role: Role::Separate,
            level,
            claim: |_| false,
        }
    }

    const SPEC: TableSpec = TableSpec {
        table: "rust",
        formatters: &["auto", "rustfmt", "none"],
        options: &crate::options::ALL,
    };

    // A table that takes no option, as a language whose rules read none would give.
    const PLAIN: TableSpec = TableSpec {
        table: "plain",
        formatters: &["auto", "none"],
        options: &[],
    };

    fn rules() -> [Rule; 4] {
        [
            rule("tidy", RuleLevel::Minimal),
            rule("usual", RuleLevel::Recommended),
            rule("fussy", RuleLevel::Stanza),
            rule("extra", RuleLevel::OptIn),
        ]
    }

    fn read(text: &str) -> Result<Config, ConfigError> {
        Config::from_table(&text.parse::<Table>().expect("TOML"), &SPEC, &rules())
    }

    fn names(config: &Config) -> Vec<&'static str> {
        config
            .enabled_rules(&rules())
            .iter()
            .map(|rule| rule.name)
            .collect()
    }

    #[test]
    fn an_empty_table_is_the_default() {
        let config = read("").expect("reads");

        assert_eq!(config, Config::default());
        assert_eq!(names(&config), ["tidy", "usual"]);
    }

    #[test]
    fn the_level_picks_the_rules() {
        assert!(names(&read("level = \"none\"").expect("reads")).is_empty());
        assert_eq!(
            names(&read("level = \"minimal\"").expect("reads")),
            ["tidy"]
        );

        assert_eq!(
            names(&read("level = \"stanza\"").expect("reads")),
            ["tidy", "usual", "fussy"]
        );
    }

    #[test]
    fn enable_adds_a_rule_and_an_opt_in_rule_only_comes_that_way() {
        let config = read("level = \"none\"\nenable = [\"extra\", \"usual\"]").expect("reads");

        assert_eq!(names(&config), ["usual", "extra"]);
    }

    #[test]
    fn disable_applies_last() {
        let config = read("enable = [\"usual\"]\ndisable = [\"usual\", \"tidy\"]").expect("reads");

        assert!(names(&config).is_empty());
    }

    #[test]
    fn the_keys_exclude_and_formatter_are_read() {
        let config =
            read("exclude = [\"a/**\", \"*.gen.rs\"]\nformatter = \"rustfmt\"").expect("reads");

        assert_eq!(config.exclude, ["a/**", "*.gen.rs"]);
        assert_eq!(config.formatter, "rustfmt");
    }

    #[test]
    fn an_option_is_read_only_where_the_table_accepts_it() {
        use crate::options::ReceiverRoots;

        let config = read("receiver-roots = [\"db\"]").expect("reads");

        assert_eq!(
            config.options.receiver_roots,
            ReceiverRoots::Names(vec!["db".to_string()])
        );

        let table = "receiver-roots = [\"db\"]".parse::<Table>().expect("TOML");
        let error = Config::from_table(&table, &PLAIN, &rules()).expect_err("refused");

        assert_eq!(error.to_string(), "Unknown key in [plain]: receiver-roots.");
    }

    #[test]
    fn an_unknown_key_is_an_error_that_names_it() {
        let error = read("levl = \"stanza\"\nother = 1").expect_err("refused");

        assert_eq!(error.to_string(), "Unknown key in [rust]: levl, other.");
    }

    #[test]
    fn a_value_of_the_wrong_type_is_an_error_that_names_the_key() {
        for (text, key, kind) in [
            ("level = 3", "level", "a string"),
            ("formatter = true", "formatter", "a string"),
            ("enable = \"tidy\"", "enable", "a list of strings"),
            ("disable = [1]", "disable", "a list of strings"),
            ("exclude = { a = 1 }", "exclude", "a list of strings"),
        ] {
            assert_eq!(
                read(text).expect_err("refused").to_string(),
                format!("'{key}' in [rust] must be {kind}."),
                "{text}"
            );
        }
    }

    #[test]
    fn an_unknown_level_or_formatter_lists_the_words() {
        assert_eq!(
            read("level = \"loud\"").expect_err("refused").to_string(),
            "'level' in [rust] must be one of: none, minimal, recommended, stanza."
        );

        assert_eq!(
            read("formatter = \"stylua\"")
                .expect_err("refused")
                .to_string(),
            "'formatter' in [rust] must be one of: auto, rustfmt, none."
        );
    }

    #[test]
    fn an_unknown_rule_is_an_error_that_names_the_key_and_the_rule() {
        assert_eq!(
            read("enable = [\"nope\"]")
                .expect_err("refused")
                .to_string(),
            "'enable' in [rust] names the unknown rule 'nope'."
        );

        assert_eq!(
            read("disable = [\"tidy\", \"nope\"]")
                .expect_err("refused")
                .to_string(),
            "'disable' in [rust] names the unknown rule 'nope'."
        );
    }

    #[test]
    fn the_command_line_replaces_the_level_and_adds_to_the_lists() {
        let config = read("level = \"minimal\"\ndisable = [\"tidy\"]").expect("reads");

        let config = config
            .override_with(
                Some(Level::Stanza),
                &["extra".to_string()],
                &["fussy".to_string()],
                &rules(),
            )
            .expect("overrides");

        assert_eq!(names(&config), ["usual", "extra"]);
    }

    #[test]
    fn the_command_line_refuses_an_unknown_rule() {
        let error = Config::default()
            .override_with(None, &["nope".to_string()], &[], &rules())
            .expect_err("refused");

        assert_eq!(error.to_string(), "--enable names the unknown rule 'nope'.");
    }
}
