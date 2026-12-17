//! Runs the formatter of a project over a text, so the rules can run after it.
//!
//! The text goes in through standard input and the formatted text comes out of standard output, so the formatter reads one file,
//! never the files a module names, and the command never leaves a file half written.
//! The formatter is found on the path, in no directory that the working directory could stand for,
//! so a checkout cannot plant the program that `format` then starts.

use std::collections::HashMap;
use std::ffi::{OsStr, OsString};
use std::io::Write;
use std::path::{Path, PathBuf};
use std::process::{Command, Stdio};
use std::sync::Mutex;

use crate::config::{AUTO, NO_FORMATTER};
use crate::error::{Error, FormatterError};

/// How a language runs its formatter.
pub struct FormatterSpec {
    /// The name of the formatter, which is also its program: `rustfmt` or `stylua`.
    pub name: &'static str,

    /// Rejects input the formatter could change before the rules see it.
    pub validate_input: fn(&str) -> Result<(), Error>,

    /// The arguments that make the formatter read a text from standard input as if it were the file at the path.
    pub arguments: fn(&Path) -> Vec<OsString>,

    /// True when the formatter finds its configuration from its working directory, so it runs in the directory of the file.
    pub in_file_directory: bool,

    /// Set when the formatter writes LF whatever the text held, and a CRLF file must keep its endings.
    pub keeps_crlf: Option<EndingsSpec>,
}

/// How to ask a formatter which line endings its configuration asks for.
pub struct EndingsSpec {
    /// The arguments that make the formatter print the configuration it applies to the file at the path.
    pub query: fn(&Path) -> Vec<OsString>,

    /// The key of the setting, as the printed configuration names it.
    pub key: &'static str,

    /// The value of the key that means the formatter follows the text, so a CRLF text is meant to stay CRLF.
    pub follows_text: &'static str,
}

/// A formatter that was found on the path.
pub struct Formatter {
    program: PathBuf,
    spec: &'static FormatterSpec,

    // The line-ending setting the formatter printed for each directory, so a run asks once per directory.
    settings: Mutex<HashMap<PathBuf, Option<String>>>,
}

/// What a search for the formatter of a run came to.
pub enum Found {
    /// A formatter to run before the rules.
    Formatter(Formatter),

    /// `formatter = "none"`, so the command runs the rules alone.
    NotWanted,

    /// `formatter = "auto"` and no formatter on the path, so the command runs the rules alone and says so.
    Missing,
}

/// Finds the formatter a `formatter` value asks for.
///
/// `none` finds nothing to run. `auto` takes the formatter when it is on the path and goes without it when it is not.
/// The name of the formatter needs it, and a run that cannot find it is an error.
pub fn find(spec: &'static FormatterSpec, choice: &str) -> Result<Found, FormatterError> {
    if choice == NO_FORMATTER {
        return Ok(Found::NotWanted);
    }

    let program = which(spec.name);

    match (program, choice == AUTO) {
        (Some(program), _) => Ok(Found::Formatter(Formatter {
            program,
            spec,
            settings: Mutex::new(HashMap::new()),
        })),
        (None, true) => Ok(Found::Missing),
        (None, false) => Err(FormatterError::new(format!(
            "{name} is not installed. Install it, or set formatter to \"auto\" or \"none\".",
            name = spec.name
        ))),
    }
}

impl Formatter {
    /// Formats a text as the file at the path, and fails when the formatter refuses it or does not run.
    pub fn format(&self, path: &Path, text: &str) -> Result<String, FormatterError> {
        (self.spec.validate_input)(text).map_err(|error| FormatterError::new(error.to_string()))?;

        let name = self.spec.name;
        let fail = |message: String| FormatterError::new(format!("{name}: {message}"));

        // A link is followed once, so the formatter, its query and the cache all look at the directory of the file itself.
        let real = resolved(path);

        let mut command = Command::new(&self.program);

        command
            .args((self.spec.arguments)(path))
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .stderr(Stdio::piped());

        if self.spec.in_file_directory {
            command.current_dir(directory_of(&real));
        }

        let mut child = command
            .spawn()
            .map_err(|error| fail(format!("could not start: {error}")))?;

        let mut stdin = child.stdin.take().expect("standard input is piped");
        let input = text.to_string();

        // The formatter may write before it has read everything, so the input goes in from a thread of its own.
        let writer = std::thread::spawn(move || stdin.write_all(input.as_bytes()));

        let output = child
            .wait_with_output()
            .map_err(|error| fail(format!("did not finish: {error}")))?;

        // A formatter that refuses a text may close its input early, so a failed write is the formatter's to explain.
        let written = writer.join().expect("the writer thread does not panic");

        if !output.status.success() {
            let message = String::from_utf8_lossy(&output.stderr).trim().to_string();

            return Err(fail(if message.is_empty() {
                format!("exit code {}", output.status.code().unwrap_or(-1))
            } else {
                message
            }));
        }

        written.map_err(|error| fail(format!("could not read the text: {error}")))?;

        let formatted = String::from_utf8(output.stdout)
            .map_err(|_| fail("wrote text that is not UTF-8".to_string()))?;

        // Rust also treats the left-to-right and right-to-left marks as whitespace.
        let blank = |text: &str| {
            text.chars()
                .all(|ch| ch.is_whitespace() || matches!(ch, '\u{200e}' | '\u{200f}'))
        };
        if blank(formatted.trim_start_matches('\u{feff}')) && !blank(text) {
            return Err(fail("empty output for nonblank input".to_string()));
        }

        Ok(self.restore_endings(&real, text, formatted))
    }

    // `cargo fmt` keeps the endings of a file, and a formatter that reads standard input may write LF instead.
    // A setting that asks for other endings is the formatter's own business, so it is left alone.
    fn restore_endings(&self, path: &Path, text: &str, formatted: String) -> String {
        let Some(endings) = &self.spec.keeps_crlf else {
            return formatted;
        };

        // The formatter follows the ending of the first line, so only a text whose first line ends in CRLF is meant to stay CRLF.
        if !follows_crlf(text) || formatted.contains('\r') {
            return formatted;
        }

        // A formatter that does not say it follows the text is left alone, and so is one that cannot be asked.
        if self.setting(path, endings).as_deref() != Some(endings.follows_text) {
            return formatted;
        }

        formatted.replace('\n', "\r\n")
    }

    // The value the formatter prints for the key in the directory of the file, or none when the query fails
    // or prints nothing for the key. The answer is kept for the directory.
    fn setting(&self, path: &Path, endings: &EndingsSpec) -> Option<String> {
        let directory = directory_of(path);

        if let Some(known) = self
            .settings
            .lock()
            .expect("the cache is not poisoned")
            .get(&directory)
        {
            return known.clone();
        }

        // The query runs in the directory of the file, so it names the file by its whole path.
        let absolute = std::path::absolute(path).unwrap_or_else(|_| path.to_path_buf());

        let answer = Command::new(&self.program)
            .args((endings.query)(&absolute))
            .current_dir(&directory)
            .stdin(Stdio::null())
            .output()
            .ok()
            .filter(|output| output.status.success())
            .and_then(|output| {
                String::from_utf8_lossy(&output.stdout)
                    .lines()
                    .find_map(|line| {
                        let (key, value) = line.split_once('=')?;

                        (key.trim() == endings.key)
                            .then(|| value.trim().trim_matches('"').to_string())
                    })
            });

        self.settings
            .lock()
            .expect("the cache is not poisoned")
            .insert(directory, answer.clone());

        answer
    }
}

// True when the text is meant to be CRLF as rustfmt decides its `Auto` style: its first line ends in CRLF,
// or it has no line ending and the platform's own ending is CRLF.
fn follows_crlf(text: &str) -> bool {
    match text.find('\n') {
        Some(end) => text[..end].ends_with('\r'),
        None => cfg!(windows),
    }
}

/// The path with its links followed, in the form a program takes: on Windows without the `\\?\` prefix that `canonicalize` adds.
/// A path that cannot be resolved stays as written.
#[must_use]
pub fn resolved(path: &Path) -> PathBuf {
    match std::fs::canonicalize(path) {
        Ok(real) => match real.to_str().and_then(without_verbatim_prefix) {
            Some(plain) => PathBuf::from(plain),
            None => real,
        },
        Err(_) => path.to_path_buf(),
    }
}

// The ordinary form of a verbatim drive or UNC path, as the `dunce` crate finds it, or `None` when the path has none:
// it is not verbatim, or only the verbatim form can name it (a reserved name, a trailing dot or space, or past the old length limit).
fn without_verbatim_prefix(text: &str) -> Option<String> {
    const LIMIT: usize = 260;

    let plain = if let Some(unc) = text.strip_prefix(r"\\?\UNC\") {
        format!(r"\\{unc}")
    } else {
        let drive = text.strip_prefix(r"\\?\")?;
        let mut characters = drive.chars();

        let is_drive = characters.next().is_some_and(|c| c.is_ascii_alphabetic())
            && characters.next() == Some(':')
            && matches!(characters.next(), None | Some('\\'));

        if !is_drive {
            return None;
        }

        // A bare drive is the current directory on it, so the root is spelled out.
        if drive.len() == 2 {
            format!("{drive}\\")
        } else {
            drive.to_string()
        }
    };

    let reserved = plain.split('\\').any(|part| {
        let stem = part
            .split('.')
            .next()
            .unwrap_or("")
            .trim_end()
            .to_ascii_uppercase();

        part.ends_with(['.', ' '])
            || part.contains(['/', '*', '?', '"', '<', '>', '|'])
            || matches!(
                stem.as_str(),
                "CON" | "PRN" | "AUX" | "NUL" | "CONIN$" | "CONOUT$"
            )
            || ((stem.starts_with("COM") || stem.starts_with("LPT"))
                && stem.chars().count() == 4
                && stem.ends_with(|c: char| matches!(c, '1'..='9' | '¹' | '²' | '³')))
    });

    (plain.len() < LIMIT && !reserved).then_some(plain)
}

// The directory that holds the file, made absolute so a relative path still names it from the working directory.
fn directory_of(path: &Path) -> PathBuf {
    let parent = path
        .parent()
        .filter(|parent| !parent.as_os_str().is_empty())
        .unwrap_or_else(|| Path::new("."));

    std::path::absolute(parent).unwrap_or_else(|_| parent.to_path_buf())
}

// Finds a program on the path, in no directory that the working directory could stand for.
// `Command` looks in the working directory first on Windows, so the program is named by its whole path instead.
fn which(name: &str) -> Option<PathBuf> {
    let current = std::env::current_dir()
        .ok()
        .and_then(|directory| directory.canonicalize().ok());

    which_in(name, &std::env::var_os("PATH")?, current.as_deref())
}

fn which_in(name: &str, path: &OsStr, current: Option<&Path>) -> Option<PathBuf> {
    let extensions = executable_extensions(name);

    for directory in std::env::split_paths(path) {
        if !directory.is_absolute() {
            continue;
        }

        if current.is_some_and(|current| directory.canonicalize().ok().as_deref() == Some(current))
        {
            continue;
        }

        for extension in &extensions {
            let candidate = directory.join(format!("{name}{extension}"));

            if is_executable(&candidate) {
                return Some(candidate);
            }
        }
    }

    None
}

#[cfg(windows)]
fn executable_extensions(name: &str) -> Vec<String> {
    let pathext = std::env::var("PATHEXT").unwrap_or_else(|_| ".COM;.EXE;.BAT;.CMD".to_string());

    let extensions: Vec<String> = pathext
        .split(';')
        .filter(|extension| !extension.is_empty())
        .map(str::to_string)
        .collect();

    if extensions
        .iter()
        .any(|extension| name.to_lowercase().ends_with(&extension.to_lowercase()))
    {
        vec![String::new()]
    } else {
        extensions
    }
}

#[cfg(not(windows))]
fn executable_extensions(_name: &str) -> Vec<String> {
    vec![String::new()]
}

#[cfg(unix)]
fn is_executable(path: &Path) -> bool {
    use std::os::unix::fs::PermissionsExt;

    std::fs::metadata(path)
        .is_ok_and(|metadata| metadata.is_file() && metadata.permissions().mode() & 0o111 != 0)
}

#[cfg(not(unix))]
fn is_executable(path: &Path) -> bool {
    path.is_file()
}

#[cfg(all(test, unix))]
mod tests {
    use super::*;

    #[test]
    fn a_verbatim_drive_path_loses_its_prefix() {
        assert_eq!(
            without_verbatim_prefix(r"\\?\C:\Users\a\b.rs").as_deref(),
            Some(r"C:\Users\a\b.rs")
        );
        assert_eq!(without_verbatim_prefix(r"\\?\C:").as_deref(), Some(r"C:\"));
    }

    #[test]
    fn a_verbatim_unc_path_becomes_an_ordinary_one() {
        assert_eq!(
            without_verbatim_prefix(r"\\?\UNC\server\share\a.rs").as_deref(),
            Some(r"\\server\share\a.rs")
        );
    }

    #[test]
    fn a_path_without_an_ordinary_form_keeps_its_prefix() {
        for text in [
            r"C:\plain\path",
            "/unix/path",
            r"\\?\Volume{1234}\a",
            r"\\?\C:\dir\aux.txt",
            r"\\?\C:\dir\aux .txt",
            r"\\?\C:\dir\conout$",
            r"\\?\C:\dir\name.",
            r"\\?\C:\dir\com1",
            r"\\?\C:\dir\COM¹",
            r"\\?\C:\dir\lpt².txt",
            r"\\?\C:\dir\Lpt³",
        ] {
            assert_eq!(without_verbatim_prefix(text), None, "{text}");
        }

        let long = format!(r"\\?\C:\{}", "a".repeat(300));
        assert_eq!(without_verbatim_prefix(&long), None);
    }
    use std::os::unix::fs::PermissionsExt;

    fn scratch(name: &str) -> PathBuf {
        let path = std::env::temp_dir().join(format!("stanza-which-{}-{name}", std::process::id()));

        let _ = std::fs::remove_dir_all(&path);
        std::fs::create_dir_all(&path).expect("a scratch directory can be made");

        path
    }

    fn program(directory: &Path, name: &str, mode: u32) {
        let path = directory.join(name);

        std::fs::write(&path, "#!/bin/sh\n").expect("a program can be written");
        std::fs::set_permissions(&path, std::fs::Permissions::from_mode(mode))
            .expect("the mode can be set");
    }

    #[test]
    fn the_first_directory_with_an_executable_wins() {
        let (first, second) = (scratch("first"), scratch("second"));

        program(&first, "tool", 0o644);
        program(&second, "tool", 0o755);

        let path = std::env::join_paths([&first, &second]).expect("a path");

        assert_eq!(which_in("tool", &path, None), Some(second.join("tool")));

        let _ = std::fs::remove_dir_all(first);
        let _ = std::fs::remove_dir_all(second);
    }

    #[test]
    fn the_working_directory_and_a_relative_entry_are_never_searched() {
        let directory = scratch("planted");

        program(&directory, "tool", 0o755);

        let path = std::env::join_paths([&directory]).expect("a path");
        let current = directory.canonicalize().expect("the directory exists");

        assert_eq!(which_in("tool", &path, Some(&current)), None);
        assert_eq!(which_in("tool", OsStr::new(".:bin:"), None), None);

        let _ = std::fs::remove_dir_all(directory);
    }
}
