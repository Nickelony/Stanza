//! The shape of a rule: a plain `fn` that answers one question about one gap.
//!
//! A rule is a value in a table, not a trait object, so adding one means writing a file and a table entry.
//! Each language owns its table and its claims, because a claim reads the units that language's reader built.

use crate::levels::RuleLevel;
use crate::model::{Container, Gap, Model, Unit};
use crate::regions::tight_inside;
use crate::runs::RunCache;
use crate::suppress::Suppressions;

/// The question a rule asks: does the rule want to act on this gap?
pub type Claim = fn(&ClaimContext) -> bool;

/// What a rule does at a gap it owns.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Role {
    /// Writes a blank line. Owns a gap that has none.
    Separate,
    /// Removes the blank lines of a gap. Owns a gap that has some, and wins it over a `Separate` rule.
    Keep,
    /// Removes all but one of the blank lines of a run. Owns a gap that has a run of two or more, after the `Keep` rules.
    Collapse,
    /// Removes the blank lines of a gap that no `Keep` rule takes and that no `Separate` rule would write back,
    /// so it never fights a rule that adds a line, in any table order.
    Gather,
    /// Removes the two units beside a gap that holds no comment and no code, and owns that gap before every other role.
    /// The blank lines below the second unit go too when a blank line stands above the first.
    /// The other gaps of its container wait for the next pass, which judges them without the removed units.
    Remove,
    /// Rewrites a line. The session asks no such rule about a gap; the language finds its findings.
    Rewrite,
}

/// A rule: the name a user silences, the message of a finding, what it does, the level it belongs to and the question it asks.
#[derive(Clone, Copy)]
pub struct Rule {
    pub name: &'static str,
    pub message: &'static str,
    pub role: Role,
    pub level: RuleLevel,
    pub claim: Claim,
}

/// The gap a claim judges, with the model around it, the enabled rules and the comments that silence them.
#[derive(Clone, Copy)]
pub struct ClaimContext<'a> {
    pub model: &'a Model,
    pub container: &'a Container,

    /// The offset of the gap inside its container.
    pub offset: usize,

    /// The rules of the run, so a claim can ask whether another rule writes a blank line into a gap.
    pub rules: &'a [Rule],
    pub suppressions: &'a Suppressions,

    /// Set while a `Gather` rule asks whether a rule writes a blank line into this gap, as C#'s gathering walk reads its borders.
    /// A run rule then reads the gap below a lone declaration as open, so a blank line it writes there keeps the border above asked.
    /// `at` clears it, so only the gap asked reads it and no cache of another gap holds a gathering read.
    pub gathering: bool,

    pub(crate) cache: &'a RunCache,

    // A read inside a kept group never moves a claim again. Only gaps of this range count as joined.
    pub(crate) reading_group: Option<(usize, usize)>,
}

impl<'a> ClaimContext<'a> {
    /// The unit above the gap.
    #[must_use]
    pub fn previous(&self) -> &Unit {
        &self.model.units[self.container.units.start + self.offset]
    }

    /// The unit below the gap.
    #[must_use]
    pub fn following(&self) -> &Unit {
        &self.model.units[self.container.units.start + self.offset + 1]
    }

    /// The gap itself.
    #[must_use]
    pub fn gap(&self) -> &Gap {
        &self.model.gaps[self.container.gaps.start + self.offset]
    }

    /// The same context at another gap of the container.
    #[must_use]
    pub fn at(&self, offset: usize) -> Self {
        ClaimContext {
            offset,
            gathering: false,
            ..*self
        }
    }

    /// The same context read by a `Gather` rule, as `gathering` says.
    #[must_use]
    pub fn gathered(&self) -> Self {
        ClaimContext {
            gathering: true,
            ..*self
        }
    }

    /// The first enabled `Separate` rule in table order that claims this gap, when the gap has no blank line and can take one.
    /// The session gives the gap to this rule, or, when a comment silences the rule there, to no rule.
    ///
    /// `known` answers for one rule without calling its claim. A claim that asks about another gap of its container,
    /// as `separate-jump-statements` does through `gap_takes_line`, passes its own answer there, so it never calls itself.
    /// A second claim that asked about other gaps without doing so could call the first back, and the two would recurse.
    #[must_use]
    pub fn separating_rule(&self, known: Option<(&str, bool)>) -> Option<&'a Rule> {
        if self.gap().is_blank {
            return None;
        }

        self.claiming_separator(known)
    }

    // The first enabled `Separate` rule that claims this gap whether or not it holds a blank line,
    // unless the gap is joined, `region-padding = "tight"` leaves it to the text,
    // or a `Keep` rule takes it, since a `Keep` rule wins every gap it wants.
    fn claiming_separator(&self, known: Option<(&str, bool)>) -> Option<&'a Rule> {
        if self.gap().is_joined || tight_inside(self) || self.keeping_rule().is_some() {
            return None;
        }

        self.rules.iter().find(|rule| {
            rule.role == Role::Separate
                && match known {
                    Some((name, answer)) if name == rule.name => answer,
                    _ => (rule.claim)(self),
                }
        })
    }

    /// Tells whether a comment silences a `Separate` rule at this gap: on the unit below it or among the comments that lead that unit.
    #[must_use]
    pub fn silences_separate(&self, rule: &Rule) -> bool {
        let spoken_for = self.gap().insert_line..=self.following().first_line;

        self.suppressions.silences(rule.name, &spoken_for)
    }

    /// Tells whether this gap takes a blank line in this pass: `separating_rule` finds a rule and no comment silences it.
    ///
    /// A claim that reads the blank lines around its gap asks this of the gaps around it, so a gap that a rule fills
    /// in the same pass counts as the blank line it will be, and a text settles as it does from a text that has the line.
    #[must_use]
    pub fn gap_takes_line(&self, known: Option<(&str, bool)>) -> bool {
        self.separating_rule(known)
            .is_some_and(|rule| !self.silences_separate(rule))
    }

    /// Tells whether a rule would write a blank line into this gap if it held none: the answer `gap_takes_line` gives
    /// for the gap without its blank lines. A `Gather` rule leaves such a gap blank, so no rule writes back what it removes.
    #[must_use]
    pub fn asks_for_line(&self, known: Option<(&str, bool)>) -> bool {
        self.claiming_separator(known)
            .is_some_and(|rule| !self.silences_separate(rule))
    }

    /// The first enabled `Keep` rule in table order that claims this gap and no comment silences.
    /// The session gives it a gap that holds blank lines, and no `Separate` rule takes a gap it claims.
    ///
    /// A comment speaks for the rule from the end of the blank lines of the gap, or from the comments that lead the unit below it.
    /// A gap between siblings that holds a comment goes to its other owners, as in C#, so no keeper silences a rule that sets a comment apart.
    /// A header or footer gap has no other owner, so a keeper there still removes the blank lines beside the brace.
    #[must_use]
    pub fn keeping_rule(&self) -> Option<&'a Rule> {
        self.keeping_rule_among(|_| true)
    }

    /// The first enabled `Keep` rule in table order that `picks` takes, claims this gap and no comment silences,
    /// read as `keeping_rule` reads every `Keep` rule. A language that asks about some keepers alone, whatever keeper comes first, asks this.
    #[must_use]
    pub fn keeping_rule_among(&self, picks: impl Fn(&Rule) -> bool) -> Option<&'a Rule> {
        let gap = self.gap();

        if gap.is_joined || (gap.has_comment && self.container.kind.holds_siblings()) {
            return None;
        }

        let start = if gap.blank_lines.is_empty() {
            gap.insert_line
        } else {
            gap.blank_lines.end
        };
        let spoken_for = start..=self.following().first_line;

        self.rules.iter().find(|rule| {
            rule.role == Role::Keep
                && picks(rule)
                && (rule.claim)(self)
                && !self.suppressions.silences(rule.name, &spoken_for)
        })
    }

    /// The first enabled `Remove` rule in table order that claims this gap and no comment silences,
    /// when the gap holds no comment and no code. The session gives the gap to this rule, before any other role.
    ///
    /// A comment speaks for a removal from the unit above the gap and the comments directly above that unit,
    /// so the comment never outlives the region to speak for the unit below.
    #[must_use]
    pub fn removing_rule(&self) -> Option<&'a Rule> {
        let gap = self.gap();

        if gap.is_joined || gap.has_comment {
            return None;
        }

        let line = self.previous().first_line;
        let spoken_for = self.suppressions.lead_start(line)..=line;

        self.rules.iter().find(|rule| {
            rule.role == Role::Remove
                && (rule.claim)(self)
                && !self.suppressions.silences(rule.name, &spoken_for)
        })
    }
}
