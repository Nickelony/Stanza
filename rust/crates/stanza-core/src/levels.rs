//! The levels of a run and the level each rule belongs to.
//!
//! A level is a preset: `none` enables no rule, and each level above it enables its own rules and those of the levels below.
//! A rule that no level enables is opt-in, so only the `enable` key or `--enable` turns it on.

/// The preset a run starts from.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Level {
    None,
    Minimal,
    Recommended,
    Stanza,
}

impl Level {
    /// Every level, from the one that enables nothing to the one that enables the most.
    pub const ALL: [Self; 4] = [Self::None, Self::Minimal, Self::Recommended, Self::Stanza];

    /// The level a run uses when a project sets none.
    pub const DEFAULT: Self = Self::Recommended;

    /// The word a configuration and a command line write.
    #[must_use]
    pub fn name(self) -> &'static str {
        match self {
            Self::None => "none",
            Self::Minimal => "minimal",
            Self::Recommended => "recommended",
            Self::Stanza => "stanza",
        }
    }

    /// Reads the word of a level.
    #[must_use]
    pub fn parse(word: &str) -> Option<Self> {
        Self::ALL.into_iter().find(|level| level.name() == word)
    }

    /// Tells whether the preset holds a rule of the given level.
    #[must_use]
    pub fn enables(self, rule: RuleLevel) -> bool {
        match rule {
            RuleLevel::Minimal => self != Self::None,
            RuleLevel::Recommended => matches!(self, Self::Recommended | Self::Stanza),
            RuleLevel::Stanza => self == Self::Stanza,
            RuleLevel::OptIn => false,
        }
    }
}

/// The first level that enables a rule, or `OptIn` for a rule that no level enables.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum RuleLevel {
    Minimal,
    Recommended,
    Stanza,
    OptIn,
}

impl RuleLevel {
    /// The word a rule page and `metadata.json` write.
    #[must_use]
    pub fn name(self) -> &'static str {
        match self {
            Self::Minimal => "minimal",
            Self::Recommended => "recommended",
            Self::Stanza => "stanza",
            Self::OptIn => "opt-in",
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn each_level_holds_its_own_rules_and_those_below() {
        let held = |level: Level| -> Vec<&'static str> {
            [
                RuleLevel::Minimal,
                RuleLevel::Recommended,
                RuleLevel::Stanza,
                RuleLevel::OptIn,
            ]
            .into_iter()
            .filter(|rule| level.enables(*rule))
            .map(RuleLevel::name)
            .collect()
        };

        assert!(held(Level::None).is_empty());
        assert_eq!(held(Level::Minimal), ["minimal"]);
        assert_eq!(held(Level::Recommended), ["minimal", "recommended"]);
        assert_eq!(held(Level::Stanza), ["minimal", "recommended", "stanza"]);
    }

    #[test]
    fn a_level_is_read_by_its_word() {
        assert_eq!(Level::parse("stanza"), Some(Level::Stanza));
        assert_eq!(Level::parse("Stanza"), None);
    }
}
