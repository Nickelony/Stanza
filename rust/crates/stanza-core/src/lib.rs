//! The language-neutral part of the Stanza blank-line tools, shared by `stanza-rust` and `stanza-lua`.
//!
//! A language reads its files into the model (`model`, `read`, `source`), asks its rules about each gap
//! (`rules`, `session`), and fixes a text by applying edits in passes (`edit`, `fix`).
//! `reset` removes the blank lines of a text before `format --reset` runs the rules.
//! `suppress` reads the comments that silence a rule, `config` and `levels` choose the rules of a run, and `formatter` runs the formatter before them.
//! `files` and `glob` find and write files, `metadata` writes what the site reads, and `cli` is the command both tools run.
//! No module knows a syntax tree.

pub mod cli;
pub mod config;
pub mod edit;
pub mod error;
pub mod files;
pub mod fix;
pub mod formatter;
pub mod glob;
pub mod groups;
pub mod levels;
pub mod metadata;
pub mod model;
pub mod options;
pub mod read;
pub mod regions;
pub mod reset;
pub mod rules;
pub mod runs;
pub mod session;
pub mod source;
pub mod suppress;

pub use error::{ConfigError, Error, FormatterError};
pub use fix::{Fixed, MAX_PASSES, fix_in_checked_passes, fix_in_passes, prepare_text};
pub use levels::{Level, RuleLevel};
pub use options::{Options, ReceiverComparison, ReceiverRoots, RegionPadding, ReturnGaps};
pub use rules::{Claim, ClaimContext, Role, Rule};
pub use session::{Finding, find_findings};
pub use suppress::Suppressions;
