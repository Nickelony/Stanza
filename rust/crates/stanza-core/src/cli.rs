//! The command line both tools share: `check` prints findings, `fix` writes them and `format` runs the formatter first.
//!
//! A tool hands over a `Tool` value: its command name, its table of `stanza.toml`, the extensions it reads, its rules,
//! its formatter and its entry points. The arguments are those of `stanza-py`.

use std::collections::{HashMap, HashSet};
use std::path::{Path, PathBuf};
use std::process::ExitCode;
use std::time::Instant;

use crate::config::{self, Config, TableSpec};
use crate::error::Error;
use crate::files::{Source, collect_files};
use crate::fix::{Fixed, MAX_PASSES};
use crate::formatter::{self, Formatter, FormatterSpec, Found};
use crate::glob::Exclusion;
use crate::levels::Level;
use crate::metadata;
use crate::options::{
    self, Options, RECEIVER_COMPARISON, RECEIVER_ROOTS, REGION_PADDING, RETURN_GAPS,
    ReceiverComparison, ReceiverRoots, RegionPadding, ReturnGaps,
};
use crate::rules::Rule;
use crate::session::Finding;

/// A file the command leaves out, and why.
pub struct Skipped {
    pub path: PathBuf,

    /// The end of the sentence `skipped, because ...`.
    pub reason: String,
}

/// A run shares the dialect of each directory between module discovery and the rules to avoid rereading manifests.
pub type Dialects = HashMap<PathBuf, String>;

/// The text can change between formatter passes while its path stays the same.
pub struct Input<'a> {
    pub path: &'a Path,
    pub text: &'a str,
    pub dialects: &'a mut Dialects,
}

impl<'a> Input<'a> {
    fn new(path: &'a Path, text: &'a str, dialects: &'a mut Dialects) -> Self {
        Self {
            path,
            text,
            dialects,
        }
    }
}

/// Checks a text with the rules and options of a run and returns its findings.
pub type Check = fn(Input<'_>, &[Rule], &Options) -> Result<Vec<Finding>, Error>;

/// Fixes a text with the rules and options of a run, in at most the given number of passes.
pub type Fix = fn(Input<'_>, &[Rule], &Options, usize) -> Result<Fixed, Error>;

/// Removes the blank lines of a text as `format --reset` does before the formatter runs.
pub type Reset = fn(Input<'_>) -> Result<String, Error>;

/// What a command needs to know about one language.
pub struct Tool {
    /// The command name, as the usage line prints it.
    pub name: &'static str,

    /// The version that `--version` prints.
    pub version: &'static str,

    /// The table of `stanza.toml` the tool reads, and the formatter words it accepts.
    pub table: TableSpec,

    /// The extensions of the files a directory walk lists, without the dot.
    pub extensions: &'static [&'static str],
    pub rules: &'static [Rule],
    pub formatter: &'static FormatterSpec,
    pub check: Check,
    pub fix: Fix,
    pub reset: Reset,

    /// Names the files of a run that the language leaves out, such as a definitions file, with the reason of each.
    pub skip: fn(&[PathBuf], &mut Dialects) -> Vec<Skipped>,
}

/// Runs the command a tool was started with, and returns the exit code.
///
/// The code is 2 for a configuration, a formatter or a file that could not be read, parsed or written,
/// 1 for findings left, a file that did not settle or a file `format --check` would change, and 0 for a clean run.
pub fn run(tool: &Tool) -> ExitCode {
    match run_command(tool, std::env::args().skip(1).collect()) {
        Ok(code) => code,
        Err(message) => {
            eprintln!("{}: error: {message}", tool.name);
            ExitCode::from(2)
        }
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
enum Command {
    Check,
    Fix,
    Format,
    Rules,
    Metadata,
}

#[derive(Debug, Default)]
struct Arguments {
    paths: Vec<PathBuf>,
    config: Option<PathBuf>,
    level: Option<String>,
    enable: Vec<String>,
    disable: Vec<String>,
    exclude: Vec<String>,
    formatter: Option<String>,
    check: bool,
    reset: bool,
    write: Option<PathBuf>,
    receiver_roots: Option<ReceiverRoots>,
    receiver_comparison: Option<ReceiverComparison>,
    region_padding: Option<RegionPadding>,
    return_gaps: Option<ReturnGaps>,
}

fn usage(tool: &Tool) -> String {
    let name = tool.name;
    let pad = " ".repeat(name.len() + 8);

    // The flags of the rule options the table takes, which every command that runs the rules reads.
    let flags: Vec<String> = [
        (RECEIVER_ROOTS, "NAMES"),
        (RECEIVER_COMPARISON, "C"),
        (REGION_PADDING, "P"),
        (RETURN_GAPS, "G"),
    ]
    .iter()
    .filter(|(key, _)| tool.table.options.contains(key))
    .map(|(key, value)| format!("[--{key} {value}]"))
    .collect();
    let option_flags = if flags.is_empty() {
        String::new()
    } else {
        format!("{pad}{}\n", flags.join(" "))
    };

    format!(
        "usage: {name} check  [paths] [--config FILE] [--level L] [--enable RULES] [--disable RULES] [--exclude GLOB]\n\
         {option_flags}\
         {name} fix    [paths] [--config FILE] [--level L] [--enable RULES] [--disable RULES] [--exclude GLOB]\n\
         {option_flags}\
         {name} format [paths] [--config FILE] [--level L] [--enable RULES] [--disable RULES] [--exclude GLOB]\n\
         {option_flags}\
         {pad}[--formatter F] [--check] [--reset]\n\
         {name} rules\n\
         {name} metadata [--write FILE]\n\
         {name} --version"
    )
}

fn parse_command(word: &str) -> Option<Command> {
    Some(match word {
        "check" => Command::Check,
        "fix" => Command::Fix,
        "format" => Command::Format,
        "rules" => Command::Rules,
        "metadata" => Command::Metadata,
        _ => return None,
    })
}

// Reads the arguments after the command. A flag takes its value as the next argument or after an `=`.
// The flag of a rule option is known only to a tool whose table takes that option.
fn parse_arguments(
    command: Command,
    raw: Vec<String>,
    table_options: &[&str],
) -> Result<Arguments, String> {
    let mut parsed = Arguments::default();
    let mut raw = raw.into_iter();
    let mut only_paths = false;

    while let Some(argument) = raw.next() {
        if only_paths || !argument.starts_with("--") {
            parsed.paths.push(PathBuf::from(argument));
            continue;
        }

        if argument == "--" {
            only_paths = true;
            continue;
        }

        let (flag, inline) = match argument.split_once('=') {
            Some((flag, value)) => (flag.to_string(), Some(value.to_string())),
            None => (argument.clone(), None),
        };

        let allowed = match flag.as_str() {
            "--config" | "--level" | "--enable" | "--disable" | "--exclude" => {
                matches!(command, Command::Check | Command::Fix | Command::Format)
            }
            "--formatter" | "--check" | "--reset" => command == Command::Format,
            "--write" => command == Command::Metadata,
            _ => {
                matches!(command, Command::Check | Command::Fix | Command::Format)
                    && flag
                        .strip_prefix("--")
                        .is_some_and(|key| table_options.contains(&key))
            }
        };

        if !allowed {
            return Err(format!("unknown option {flag} for this command"));
        }

        if flag == "--check" || flag == "--reset" {
            if inline.is_some() {
                return Err(format!("{flag} takes no value"));
            }

            if flag == "--check" {
                parsed.check = true;
            } else {
                parsed.reset = true;
            }

            continue;
        }

        let value = match inline {
            Some(value) => value,
            None => raw
                .next()
                .filter(|value| !value.starts_with("--"))
                .ok_or_else(|| format!("{flag} needs a value"))?,
        };

        match flag.as_str() {
            "--config" => parsed.config = Some(PathBuf::from(value)),
            "--level" => parsed.level = Some(value),
            "--enable" => parsed.enable.extend(split_names(&value)),
            "--disable" => parsed.disable.extend(split_names(&value)),
            "--exclude" => {
                let patterns = split_names(&value);
                if patterns.is_empty() {
                    return Err("--exclude needs a glob".to_string());
                }
                parsed.exclude.extend(patterns);
            }
            "--formatter" => parsed.formatter = Some(value),
            "--write" => parsed.write = Some(PathBuf::from(value)),
            "--receiver-roots" => {
                parsed.receiver_roots = Some(options::parse_receiver_roots(&value)?);
            }
            "--receiver-comparison" => {
                parsed.receiver_comparison = Some(options::parse_receiver_comparison(&value)?);
            }
            "--return-gaps" => parsed.return_gaps = Some(options::parse_return_gaps(&value)?),
            _ => parsed.region_padding = Some(options::parse_region_padding(&value)?),
        }
    }

    Ok(parsed)
}

// `--enable a,b` and `--enable a --enable b` mean the same.
fn split_names(value: &str) -> Vec<String> {
    value
        .split(',')
        .map(str::trim)
        .filter(|name| !name.is_empty())
        .map(str::to_string)
        .collect()
}

fn run_command(tool: &Tool, raw: Vec<String>) -> Result<ExitCode, String> {
    let mut raw = raw.into_iter();
    let first = raw.next().ok_or_else(|| usage(tool))?;

    if first == "--help" || first == "-h" {
        println!("{}", usage(tool));
        return Ok(ExitCode::SUCCESS);
    }

    if first == "--version" || first == "-V" {
        println!("{} {}", tool.name, tool.version);
        return Ok(ExitCode::SUCCESS);
    }

    let command = parse_command(&first).ok_or_else(|| usage(tool))?;
    let raw: Vec<String> = raw.collect();

    // After `--`, every argument is a path.
    if raw
        .iter()
        .take_while(|argument| *argument != "--")
        .any(|argument| argument == "--help" || argument == "-h")
    {
        println!("{}", usage(tool));
        return Ok(ExitCode::SUCCESS);
    }

    let arguments = parse_arguments(command, raw, tool.table.options)?;

    if arguments.reset && arguments.check {
        return Err(format!(
            "--reset cannot be combined with --check, as a check would have to reset a copy of each file. \
             To enforce the reset, run '{} format --reset', then 'git diff --exit-code'.",
            tool.name
        ));
    }

    match command {
        Command::Rules => {
            print_rules(tool);
            Ok(ExitCode::SUCCESS)
        }
        Command::Metadata => write_metadata(tool, arguments.write.as_deref()),
        Command::Check | Command::Fix | Command::Format => run_files(tool, command, arguments),
    }
}

fn print_rules(tool: &Tool) {
    for rule in tool.rules {
        println!(
            "{:<11} {:<32} {}",
            rule.level.name(),
            rule.name,
            rule.message
        );
    }
}

fn write_metadata(tool: &Tool, file: Option<&Path>) -> Result<ExitCode, String> {
    let text = metadata::render(tool);

    match file {
        None => print!("{text}"),
        Some(file) => std::fs::write(file, text)
            .map_err(|error| format!("could not write {}: {error}", file.display()))?,
    }

    Ok(ExitCode::SUCCESS)
}

// Settles the configuration of a run: the file, then the command line on top of it.
fn settle_config(tool: &Tool, arguments: &Arguments, working: &Path) -> Result<Config, String> {
    let (config, _) = config::load(
        arguments.config.as_deref(),
        working,
        &tool.table,
        tool.rules,
    )
    .map_err(|error| error.to_string())?;

    let level = match &arguments.level {
        None => None,
        Some(word) => Some(Level::parse(word).ok_or_else(|| {
            format!(
                "--level '{word}' must be one of: {}.",
                Level::ALL.map(Level::name).join(", ")
            )
        })?),
    };

    let mut config = config
        .override_with(level, &arguments.enable, &arguments.disable, tool.rules)
        .map_err(|error| error.to_string())?;

    config.exclude.extend(arguments.exclude.iter().cloned());

    if let Some(roots) = &arguments.receiver_roots {
        config.options.receiver_roots.clone_from(roots);
    }

    if let Some(comparison) = arguments.receiver_comparison {
        config.options.receiver_comparison = comparison;
    }

    if let Some(gaps) = arguments.return_gaps {
        config.options.return_gaps = gaps;
    }

    if let Some(padding) = arguments.region_padding {
        config.options.region_padding = padding;
    }

    if let Some(word) = &arguments.formatter {
        if !tool.table.formatters.contains(&word.as_str()) {
            return Err(format!(
                "--formatter '{word}' must be one of: {}.",
                tool.table.formatters.join(", ")
            ));
        }

        config.formatter.clone_from(word);
    }

    Ok(config)
}

// What the run does with each file.
struct Run<'a> {
    tool: &'a Tool,
    dialects: Dialects,
    command: Command,
    rules: Vec<Rule>,
    options: Options,
    formatter: Option<Formatter>,
    check_only: bool,
    reset: bool,
}

fn run_files(tool: &Tool, command: Command, arguments: Arguments) -> Result<ExitCode, String> {
    let working = std::env::current_dir()
        .map_err(|error| format!("could not read the working directory: {error}"))?;

    let config = settle_config(tool, &arguments, &working)?;

    let formatter = if command == Command::Format {
        match formatter::find(tool.formatter, &config.formatter).map_err(|e| e.to_string())? {
            Found::Formatter(formatter) => Some(formatter),
            Found::NotWanted => None,
            Found::Missing => {
                eprintln!(
                    "{}: note: {} was not found on the path, so the rules ran alone.",
                    tool.name, tool.formatter.name
                );

                None
            }
        }
    } else {
        None
    };

    let paths = if arguments.paths.is_empty() {
        vec![PathBuf::from(".")]
    } else {
        arguments.paths
    };

    let exclusion = Exclusion::new(&config.exclude, &working);

    let collected = collect_files(&paths, tool.extensions, &|path| exclusion.is_excluded(path))
        .map_err(|error| format!("could not list the files: {error}"))?;

    let mut files = collected.files;

    for (path, error) in &collected.failures {
        eprintln!("{}: error: {error}", path.display());
    }

    let mut skipped_paths = HashSet::new();

    let mut dialects = Dialects::new();
    for skipped in (tool.skip)(&files, &mut dialects) {
        eprintln!(
            "{}: skipped, because {}",
            skipped.path.display(),
            skipped.reason
        );

        skipped_paths.insert(skipped.path);
    }

    files.retain(|file| !skipped_paths.contains(file));

    let mut run = Run {
        tool,
        dialects,
        command,
        rules: config.enabled_rules(tool.rules),
        options: config.options.clone(),
        formatter,
        check_only: arguments.check,
        reset: arguments.reset,
    };

    let started = Instant::now();
    let mut totals = run.handle(&files, &exclusion);

    totals.errors += collected.failures.len();

    eprintln!(
        "{} files, {} lines, {} findings, {} not settled, {} errors in {:.2?}",
        files.len() - totals.excluded,
        totals.lines,
        totals.findings,
        totals.unsettled,
        totals.errors,
        started.elapsed()
    );

    let would_change = run.check_only && totals.changed > 0;

    Ok(if totals.errors > 0 {
        ExitCode::from(2)
    } else if totals.findings > 0 || totals.unsettled > 0 || would_change {
        ExitCode::from(1)
    } else {
        ExitCode::SUCCESS
    })
}

#[derive(Default)]
struct Totals {
    excluded: usize,
    lines: usize,
    findings: usize,
    changed: usize,
    unsettled: usize,
    errors: usize,
}

impl Run<'_> {
    fn handle(&mut self, files: &[PathBuf], exclusion: &Exclusion) -> Totals {
        let mut totals = Totals::default();
        let writing = self.command != Command::Check && !self.check_only;

        for path in files {
            let source = match Source::read(path, exclusion, writing) {
                Ok(Some(source)) => source,
                Ok(None) => {
                    totals.excluded += 1;
                    continue;
                }
                Err(error) => {
                    eprintln!("{}: error: {error}", path.display());
                    totals.errors += 1;
                    continue;
                }
            };

            totals.lines += source.text.lines().count();

            match self.command {
                Command::Check => self.check(path, &source.text, &mut totals),
                Command::Fix => self.fix(&source, &mut totals),
                _ => self.format(&source, &mut totals),
            }
        }

        totals
    }

    fn check(&mut self, path: &Path, text: &str, totals: &mut Totals) {
        let input = Input::new(path, text, &mut self.dialects);
        match (self.tool.check)(input, &self.rules, &self.options) {
            Ok(findings) => {
                for finding in &findings {
                    println!(
                        "{}:{}:1: {} {}",
                        path.display(),
                        finding.line + 1,
                        finding.rule,
                        finding.message
                    );
                }

                totals.findings += findings.len();
            }
            Err(error) => report_error(path, &error, totals),
        }
    }

    fn fix(&mut self, source: &Source, totals: &mut Totals) {
        let path = source.path;
        let input = Input::new(path, &source.text, &mut self.dialects);
        match (self.tool.fix)(input, &self.rules, &self.options, MAX_PASSES) {
            Ok(fixed) if !fixed.settled => report_pass_limit(path, fixed.passes, totals),
            Ok(fixed) if fixed.passes == 0 => {}
            Ok(fixed) => {
                // Say "fixed" only once the file holds the fix.
                match source.replace(&fixed.text) {
                    Ok(()) => println!("{}: fixed in {} pass(es)", path.display(), fixed.passes),
                    Err(error) => {
                        eprintln!("{}: error: {error}", path.display());
                        totals.errors += 1;
                    }
                }
            }
            Err(error) => report_error(path, &error, totals),
        }
    }

    // Formats and fixes, and does both again to see whether the text is settled, with one more round if not.
    // The rules have the last word: a formatter may remove a line they write, as long as they write it back,
    // so a text is settled when formatting and fixing it gives the same text.
    // A run with `--reset` resets the text before all of that, and compares the result with the text as read.
    fn format(&mut self, source: &Source, totals: &mut Totals) {
        let path = source.path;
        let text = source.text.as_str();
        let formatted = if self.reset {
            (self.tool.reset)(Input::new(path, text, &mut self.dialects))
                .map_err(|error| error.to_string())
                .and_then(|reset| self.format_text(path, &reset))
        } else {
            self.format_text(path, text)
        };

        match formatted {
            Ok((fixed, _)) if !fixed.settled => report_pass_limit(path, fixed.passes, totals),
            Ok((fixed, agrees)) => {
                if fixed.text != text {
                    totals.changed += 1;

                    if self.check_only {
                        println!("would format {}", path.display());
                    } else {
                        match source.replace(&fixed.text) {
                            Ok(()) => println!("formatted {}", path.display()),
                            Err(error) => {
                                eprintln!("{}: error: {error}", path.display());
                                totals.errors += 1;
                            }
                        }
                    }
                }

                if !agrees {
                    eprintln!(
                        "{}: unsettled: the formatter changes what the rules wrote. Run the command again. \
                         If this repeats, disable the rule or change the formatter setting it disagrees with.",
                        path.display()
                    );

                    totals.unsettled += 1;
                }
            }
            Err(message) => {
                eprintln!("{}: error: {message}", path.display());
                totals.errors += 1;
            }
        }
    }

    fn format_text(&mut self, path: &Path, text: &str) -> Result<(Fixed, bool), String> {
        let mut fix = |text: &str| {
            let input = Input::new(path, text, &mut self.dialects);
            (self.tool.fix)(input, &self.rules, &self.options, MAX_PASSES)
                .map_err(|error| error.to_string())
        };

        let Some(formatter) = &self.formatter else {
            return Ok((fix(text)?, true));
        };

        // The formatter reads a byte order mark as part of the first line, so the mark stays out of its way.
        let mark = if text.starts_with('\u{feff}') {
            "\u{feff}"
        } else {
            ""
        };

        let run_formatter = |text: &str| -> Result<String, String> {
            let body = text.strip_prefix('\u{feff}').unwrap_or(text);
            let formatted = formatter.format(path, body).map_err(|e| e.to_string())?;

            Ok(format!("{mark}{formatted}"))
        };

        let mut fixed = fix(&run_formatter(text)?)?;

        for _ in 0..2 {
            // The caller reports a fix that reached the pass limit, so another round cannot help it.
            if !fixed.settled {
                break;
            }

            let again = fix(&run_formatter(&fixed.text)?)?;

            if again.settled && again.text == fixed.text {
                return Ok((again, true));
            }

            fixed = again;
        }

        Ok((fixed, false))
    }
}

fn report_pass_limit(path: &Path, passes: usize, totals: &mut Totals) {
    println!(
        "{}: did not settle after {passes} passes, left as written",
        path.display()
    );
    totals.unsettled += 1;
}

fn report_error(path: &Path, error: &Error, totals: &mut Totals) {
    eprintln!("{}: error: {error}", path.display());
    totals.errors += 1;
}

#[cfg(test)]
mod tests {
    use super::*;

    fn test_tool(options: &'static [&'static str]) -> Tool {
        const FORMATTER: FormatterSpec = FormatterSpec {
            name: "fmt",
            arguments: |_| Vec::new(),
            validate_input: |_| Ok(()),
            in_file_directory: false,
            keeps_crlf: None,
        };

        Tool {
            name: "stanza-x",
            version: "0.0.0",
            table: TableSpec {
                table: "x",
                formatters: &["auto", "fmt", "none"],
                options,
            },
            extensions: &["x"],
            rules: &[],
            formatter: &FORMATTER,
            check: |_, _, _| Ok(Vec::new()),
            fix: |_, _, _, _| unreachable!("the usage runs no fix"),
            reset: |_| unreachable!("the usage runs no reset"),
            skip: |_, _| Vec::new(),
        }
    }

    #[test]
    fn the_usage_shows_the_flag_of_each_option_the_table_takes() {
        let padding_only = usage(&test_tool(&[REGION_PADDING]));

        assert!(padding_only.contains("[--region-padding P]"));
        assert!(!padding_only.contains("--receiver-roots"));
        assert!(
            usage(&test_tool(&options::ALL)).contains(
                "[--receiver-roots NAMES] [--receiver-comparison C] [--region-padding P] [--return-gaps G]"
            )
        );
        assert!(!usage(&test_tool(&[])).contains("--region-padding"));
    }

    #[test]
    fn fix_refuses_to_overwrite_a_save_of_the_same_length() {
        fn input() -> PathBuf {
            std::env::temp_dir().join(format!("stanza-save-{}.x", std::process::id()))
        }

        let mut tool = test_tool(&[]);
        tool.fix = |_, _, _, _| {
            std::fs::write(input(), "new text").unwrap();
            Ok(Fixed {
                text: "fixed".into(),
                passes: 1,
                settled: true,
            })
        };

        std::fs::File::create_new(input()).unwrap();
        std::fs::write(input(), "old text").unwrap();
        let args = vec!["fix".into(), input().to_string_lossy().into_owned()];
        let result = run_command(&tool, args);
        let saved = std::fs::read(input()).unwrap();
        std::fs::remove_file(input()).unwrap();

        assert_eq!(result, Ok(ExitCode::from(2)));
        assert_eq!(saved, b"new text");
    }

    #[test]
    fn an_unsettled_fix_never_writes_partial_text_or_blames_a_missing_formatter() {
        if let Some(input) = std::env::var_os("STANZA_UNSETTLED_TEST") {
            let mut tool = test_tool(&[]);
            tool.fix = |_, _, _, passes| {
                Ok(Fixed {
                    text: "partial".into(),
                    passes,
                    settled: false,
                })
            };
            for args in [
                "fix",
                "format --formatter none",
                "format --formatter none --check",
            ] {
                let mut words: Vec<_> = args.split_whitespace().map(str::to_owned).collect();
                words.push(input.to_string_lossy().into_owned());

                assert_eq!(run_command(&tool, words), Ok(ExitCode::from(1)));
                assert_eq!(std::fs::read(&input).unwrap(), b"original");
            }
            return;
        }

        let input = std::env::temp_dir().join(format!("stanza-unsettled-{}.x", std::process::id()));
        std::fs::File::create_new(&input).unwrap();
        std::fs::write(&input, "original").unwrap();
        let output = std::process::Command::new(std::env::current_exe().unwrap())
            .args(["an_unsettled_fix_never_writes", "--nocapture"])
            .env("STANZA_UNSETTLED_TEST", &input)
            .output()
            .unwrap();
        std::fs::remove_file(input).unwrap();

        let stdout = String::from_utf8_lossy(&output.stdout);
        let stderr = String::from_utf8_lossy(&output.stderr);
        assert!(output.status.success(), "{stdout}\n{stderr}");
        assert_eq!(stdout.matches("did not settle after").count(), 3);
        assert!(!stdout.contains("would format"));
        assert!(!stderr.contains("the formatter changes"));
    }

    fn parse(command: Command, words: &[&str]) -> Result<Arguments, String> {
        parse_with(command, words, &options::ALL)
    }

    fn parse_with(
        command: Command,
        words: &[&str],
        table_options: &[&str],
    ) -> Result<Arguments, String> {
        parse_arguments(
            command,
            words.iter().map(|word| (*word).to_string()).collect(),
            table_options,
        )
    }

    #[test]
    fn the_flags_of_check_are_read_with_a_space_or_an_equals_sign() {
        let arguments = parse(
            Command::Check,
            &[
                "src",
                "--level=stanza",
                "--enable",
                "a,b",
                "--enable=c",
                "--disable",
                "d",
                "--exclude",
                "gen/**",
                "--config",
                "x.toml",
                "tests",
            ],
        )
        .expect("parses");

        assert_eq!(
            arguments.paths,
            [PathBuf::from("src"), PathBuf::from("tests")]
        );
        assert_eq!(arguments.level.as_deref(), Some("stanza"));
        assert_eq!(arguments.enable, ["a", "b", "c"]);
        assert_eq!(arguments.disable, ["d"]);
        assert_eq!(arguments.exclude, ["gen/**"]);
        assert_eq!(arguments.config, Some(PathBuf::from("x.toml")));
    }

    #[test]
    fn only_format_takes_a_formatter_check_and_reset() {
        let arguments = parse(
            Command::Format,
            &["--formatter", "none", "--check", "--reset"],
        )
        .expect("parses");

        assert_eq!(arguments.formatter.as_deref(), Some("none"));
        assert!(arguments.check);
        assert!(arguments.reset);

        assert!(parse(Command::Check, &["--check"]).is_err());
        assert!(parse(Command::Fix, &["--formatter", "none"]).is_err());
        assert!(parse(Command::Fix, &["--reset"]).is_err());
        assert_eq!(
            parse(Command::Format, &["--reset=yes"]).expect_err("refused"),
            "--reset takes no value"
        );
    }

    #[test]
    fn an_exclusion_cannot_swallow_the_check_flag() {
        for value in ["--check", "--", "", ", "] {
            let error = parse(Command::Format, &["--exclude", value]).unwrap_err();
            assert!(error.contains("--exclude"), "{error}");
        }

        let parsed = parse(Command::Format, &["--exclude=--check", "--check"]).unwrap();
        assert!(parsed.check);
        assert_eq!(parsed.exclude, ["--check"]);
    }

    #[test]
    fn a_missing_value_and_an_unknown_flag_are_errors() {
        assert_eq!(
            parse(Command::Check, &["--level"]).expect_err("refused"),
            "--level needs a value"
        );

        assert_eq!(
            parse(Command::Check, &["--nope"]).expect_err("refused"),
            "unknown option --nope for this command"
        );
    }

    #[test]
    fn the_receiver_flags_set_the_options_a_table_takes() {
        let arguments = parse(
            Command::Fix,
            &["--receiver-roots", "db,cache", "--receiver-comparison=path"],
        )
        .expect("parses");

        assert_eq!(
            arguments.receiver_roots,
            Some(ReceiverRoots::Names(vec!["db".into(), "cache".into()]))
        );
        assert_eq!(
            arguments.receiver_comparison,
            Some(ReceiverComparison::Path)
        );

        assert_eq!(
            parse(Command::Check, &["--receiver-roots=*"])
                .expect("parses")
                .receiver_roots,
            Some(ReceiverRoots::All)
        );
        assert_eq!(
            parse(Command::Check, &["--receiver-comparison", "full"]).expect_err("refused"),
            "--receiver-comparison 'full' must be one of: root, path."
        );
        assert_eq!(
            parse_with(Command::Check, &["--receiver-roots", "db"], &[]).expect_err("refused"),
            "unknown option --receiver-roots for this command"
        );
        assert!(parse(Command::Rules, &["--receiver-roots", "db"]).is_err());
    }

    #[test]
    fn after_a_double_dash_every_argument_is_a_path() {
        let arguments = parse(Command::Check, &["--", "--odd"]).expect("parses");

        assert_eq!(arguments.paths, [PathBuf::from("--odd")]);
    }
}
