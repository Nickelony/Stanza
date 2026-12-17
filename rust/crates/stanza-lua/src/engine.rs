//! Checks the text against the enabled rules and applies fixes until the rules settle or the pass limit is reached.

use std::cell::{Cell, RefCell};
use std::collections::BTreeSet;
use std::ops::Range;
use std::panic::{self, AssertUnwindSafe};
use std::sync::Once;

use full_moon::LuaVersion;
use full_moon::ast::{Ast, AstResult};
use full_moon::tokenizer::{Token, TokenReference, TokenType};
use stanza_core::cli::Tool;
use stanza_core::config::TableSpec;
use stanza_core::edit::Edit;
use stanza_core::reset::{ResetFacts, reset_blank_lines};
use stanza_core::session::{drop_conflicts, find_findings};
use stanza_core::{
    Error, Finding, Fixed, Options, Rule, Suppressions, fix_in_checked_passes, prepare_text,
};

use crate::files::skipped_files;
use crate::formatter::FORMATTER;
use crate::read::{read_model, read_model_and_markers, read_model_and_markers_with};
use crate::rules::ALL_RULES;
use crate::rules::name_closing_region_marker::{self, find_renames};
use crate::source::{is_comment, read_source, token_references, validate_line_endings};

/// Stanza reads Lua 5.1 to 5.4, LuaJIT and Luau at once, independent of the dialects built into StyLua.
#[must_use]
pub fn all_dialects() -> LuaVersion {
    LuaVersion::new()
}

// Parses as every dialect at once. Two dialects can read one text in two ways, so a text that fails is read without Luau,
// whose type assertion looks like a label, and then as Lua 5.1 and as Luau, where `goto` is a name.
// A text that fails as each of them keeps the errors of the dialect that read furthest, as the others stop at valid code.
// The result is `None` when the parser panics in every dialect.
fn parse_fallible(text: &str) -> Option<AstResult> {
    let mut furthest: Option<AstResult> = None;
    let without_luau = LuaVersion::lua54().with_luajit();

    for dialects in [
        all_dialects(),
        without_luau,
        LuaVersion::lua51(),
        LuaVersion::luau(),
    ] {
        let Some(result) = parse_as(text, dialects) else {
            continue;
        };

        if result.errors().is_empty() {
            return Some(result);
        }

        // The end of an error is how far the parser read, as the error can start at an earlier token.
        // The reading without Luau wins a tie, as the first one can take a label for a type assertion and blame it.
        let wins_ties = dialects == without_luau;

        if furthest.as_ref().is_none_or(|best| {
            let (end, best) = (first_error_end(&result), first_error_end(best));

            end > best || (wins_ties && end == best)
        }) {
            furthest = Some(result);
        }
    }

    furthest
}

fn first_error_end(result: &AstResult) -> Option<usize> {
    result.errors().first().map(|error| error.range().1.bytes())
}

thread_local! {
    static IS_PARSING: Cell<bool> = const { Cell::new(false) };
}

static QUIET_PARSER: Once = Once::new();

// The parser panics on some tokens, such as a backtick in a dialect without interpolated strings.
// A dialect it panics in does not read the text, and the panic must not end a run over other files or print its message.
fn parse_as(text: &str, dialects: LuaVersion) -> Option<AstResult> {
    QUIET_PARSER.call_once(|| {
        let report = panic::take_hook();

        panic::set_hook(Box::new(move |info| {
            if !IS_PARSING.get() {
                report(info);
            }
        }));
    });

    IS_PARSING.set(true);

    let result = panic::catch_unwind(AssertUnwindSafe(|| {
        full_moon::parse_fallible(text, dialects)
    }));

    IS_PARSING.set(false);

    result.ok()
}

// The parser gives no position when it panics, so this looks for the shortest run of lines it panics on.
fn panicking_line(text: &str) -> usize {
    let ends: Vec<usize> = text
        .split_inclusive('\n')
        .scan(0, |end, line| {
            *end += line.len();

            Some(*end)
        })
        .collect();

    let read = ends.partition_point(|&end| parse_as(&text[..end], all_dialects()).is_some());

    (read + 1).min(ends.len())
}

// A file that fails to parse is reported, not guessed at.
fn parse(text: &str) -> Result<Ast, Error> {
    let Some(result) = parse_fallible(text) else {
        return Err(Error::Syntax {
            line: panicking_line(text),
            message: "the parser cannot read this text".to_string(),
        });
    };

    if let Some(error) = result.errors().first() {
        return Err(Error::Syntax {
            line: error.range().0.line(),
            message: error.error_message().into_owned(),
        });
    }

    Ok(result.into_ast())
}

/// Finds what the rules report in a text, with the default options.
pub fn check_text(text: &str, rules: &[Rule]) -> Result<Vec<Finding>, Error> {
    check_text_with(text, rules, &Options::default())
}

/// Finds what the rules report in a text, with the options of a run.
pub fn check_text_with(
    text: &str,
    rules: &[Rule],
    options: &Options,
) -> Result<Vec<Finding>, Error> {
    validate_line_endings(text)?;
    let text = prepare_text(text);
    let ast = parse(&text)?;
    let source = read_source(&text, &ast);
    let (model, markers) = read_model_and_markers_with(&source, &ast, options);
    let suppressions = Suppressions::read_with_markers(&source, &markers);

    let mut findings = find_findings(&model, rules, &suppressions);

    if rules
        .iter()
        .any(|rule| rule.name == name_closing_region_marker::RULE.name)
    {
        findings.extend(find_renames(&source, &markers, &suppressions));
        findings = drop_conflicts(findings, rules);
    }

    Ok(findings)
}

/// Fixes a text in passes, until no rule reports anything or `max_passes` passes have run, with the default options.
pub fn fix_text(text: &str, rules: &[Rule], max_passes: usize) -> Result<Fixed, Error> {
    fix_text_with(text, rules, &Options::default(), max_passes)
}

/// Fixes a text in passes as `fix_text` does, with the options of a run.
pub fn fix_text_with(
    text: &str,
    rules: &[Rule],
    options: &Options,
    max_passes: usize,
) -> Result<Fixed, Error> {
    // The text after a pass is the text before the next one, so the check reads each text once.
    let last: RefCell<Option<(String, Option<Significant>)>> = RefCell::new(None);

    fix_in_checked_passes(
        text,
        max_passes,
        |text| check_text_with(text, rules, options),
        |before, after, edits| {
            let mut last = last.borrow_mut();
            let before = match last.take() {
                Some((text, significant)) if text == before => significant,
                _ => read_significant(before),
            };
            let after_significant = read_significant(after);
            let keeps = match (&before, &after_significant) {
                (Some(before), Some(after)) => keeps_significant(before, after, edits),
                _ => false,
            };

            *last = Some((after.to_string(), after_significant));

            keeps
        },
    )
}

/// Removes the blank lines of a text as `format --reset` does: every one outside a string, a comment
/// and a statement or region StyLua ignores, but one beside a comment line or between two imports.
pub fn reset_text(text: &str) -> Result<String, Error> {
    validate_line_endings(text)?;
    let prepared = prepare_text(text);
    let ast = parse(&prepared)?;
    let source = read_source(&prepared, &ast);
    let model = read_model(&source, &ast);

    // In an interpolated string only the literal segments protect blank lines, so the expressions still reset.
    let in_strings: Vec<Range<usize>> = token_references(&ast)
        .map(TokenReference::token)
        .filter(|token| {
            matches!(
                token.token_type(),
                TokenType::StringLiteral { .. } | TokenType::InterpolatedString { .. }
            ) && token.to_string().contains('\n')
        })
        .map(|token| {
            let end = token.end_position().bytes().saturating_sub(1);

            source.line_of(token.start_position().bytes()) + 1..source.line_of(end)
        })
        .collect();

    let facts = ResetFacts {
        in_strings,
        kept_gaps: Vec::new(),
    };

    Ok(reset_blank_lines(text, &model, &facts))
}

// What a pass must keep of a text: the text of every token and comment but whitespace, and the pairs of the region markers
// the rules act on, by line. A blank line inside a long string or a long comment changes the text of its token, so a pass that writes one is refused.
// The marker lines of those regions are left out of the tokens, because a pass removes an empty region in one deletion.
struct Significant {
    tokens: Vec<String>,
    pairs: Vec<(usize, usize)>,
}

// The result is `None` for a text the parser panics on, which no pass may write.
fn read_significant(text: &str) -> Option<Significant> {
    let text = prepare_text(text);
    let ast = parse_fallible(&text)?.into_ast();
    let source = read_source(&text, &ast);
    let (_, markers) = read_model_and_markers(&source, &ast);

    let pairs: Vec<(usize, usize)> = markers
        .iter()
        .filter(|marker| marker.opens)
        .filter_map(|marker| Some((marker.line, marker.partner?)))
        .collect();

    let lines: BTreeSet<usize> = pairs
        .iter()
        .flat_map(|&(open, close)| [open, close])
        .collect();

    // A marker that pairs with nothing, trails code or stands inside a table is no marker to the rules,
    // so it stays a comment that a pass must keep as written.
    let is_marker =
        |trivia: &Token| lines.contains(&source.line_of(trivia.start_position().bytes()));
    let mut tokens = Vec::new();

    for reference in token_references(&ast) {
        for trivia in reference.leading_trivia() {
            if is_comment(trivia) && !is_marker(trivia) {
                tokens.push(trivia.to_string());
            }
        }

        tokens.push(reference.token().to_string());

        for trivia in reference.trailing_trivia() {
            if is_comment(trivia) && !is_marker(trivia) {
                tokens.push(trivia.to_string());
            }
        }
    }

    Some(Significant { tokens, pairs })
}

// A pass keeps every token, and loses exactly the region pairs whose two marker lines one of its deletions covers.
fn keeps_significant(before: &Significant, after: &Significant, edits: &[Edit]) -> bool {
    let removed = stanza_core::fix::removed_pairs(&before.pairs, edits);
    before.tokens == after.tokens && after.pairs.len() + removed == before.pairs.len()
}

/// What the `stanza-lua` command runs.
pub const TOOL: Tool = Tool {
    name: "stanza-lua",
    version: env!("CARGO_PKG_VERSION"),
    table: TableSpec {
        table: "lua",
        formatters: &["auto", "stylua", "none"],
        options: &stanza_core::options::ALL,
    },
    extensions: crate::files::EXTENSIONS,
    rules: &ALL_RULES,
    formatter: &FORMATTER,
    check: |input, rules, options| check_text_with(input.text, rules, options),
    fix: |input, rules, options, passes| fix_text_with(input.text, rules, options, passes),
    reset: |input| reset_text(input.text),
    skip: |paths, _| skipped_files(paths),
};

/// The result of reading a text and printing the tree back.
#[derive(Debug, PartialEq, Eq)]
pub struct RoundTrip {
    /// True when the printed tree equals the text byte for byte.
    pub identical: bool,

    /// How many syntax errors the parser reported for the text with LF endings.
    pub syntax_errors: usize,
}

/// Parses a text as the given dialects and prints the tree back, with no rule involved.
#[must_use]
pub fn round_trip_as(text: &str, dialects: LuaVersion) -> RoundTrip {
    let identical = full_moon::parse_fallible(text, dialects)
        .into_ast()
        .to_string()
        == text;

    let syntax_errors = full_moon::parse_fallible(&prepare_text(text), dialects)
        .errors()
        .len();

    RoundTrip {
        identical,
        syntax_errors,
    }
}

/// Parses a text as every dialect and prints the tree back, with no rule involved.
#[must_use]
pub fn round_trip(text: &str) -> RoundTrip {
    round_trip_as(text, all_dialects())
}
