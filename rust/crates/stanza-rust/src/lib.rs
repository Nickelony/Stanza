//! Stanza for Rust: blank-line rules for Rust source, built on rust-analyzer's syntax tree.
//!
//! Each pass reads the file into containers, units and gaps (`read`) and gives each gap to the first rule that wants it (`rules`).
//! A fix stops when the rules settle or the pass limit is reached. It reports whether the rules settled (`engine`).
//! The model, the rule shape, the edits, the fix loop, the configuration, the suppression comments and the command line live in `stanza-core`.

pub mod engine;
mod facts;
pub mod files;
pub mod formatter;
pub mod read;
pub mod regions;
pub mod rules;
pub mod skip;
pub mod source;

pub use engine::{
    RoundTrip, TOOL, check_text, check_text_with, fix_text, fix_text_with, reset_text, round_trip,
};
pub use rules::ALL_RULES;
pub use stanza_core::{
    Error, Finding, MAX_PASSES, Options, ReceiverComparison, ReceiverRoots, RegionPadding,
    ReturnGaps, Rule,
};
