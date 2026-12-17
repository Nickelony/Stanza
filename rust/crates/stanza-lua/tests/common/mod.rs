//! What the tests that run the `stanza-lua` binary share: a scratch directory and a way to run the command in it.

#![allow(dead_code)]

use std::collections::BTreeSet;
use std::fs;
use std::path::{Path, PathBuf};
use std::process::{Command, Output};

/// A directory of its own, removed on drop even when it holds a read-only file.
pub struct Scratch(PathBuf);

impl Scratch {
    pub fn new(name: &str) -> Self {
        let path = std::env::temp_dir().join(format!("stanza-lua-{}-{name}", std::process::id()));

        let _ = fs::remove_dir_all(&path);
        fs::create_dir_all(&path).expect("a scratch directory can be made");

        Self(path)
    }

    pub fn path(&self) -> &Path {
        &self.0
    }

    /// Writes a file below the directory, making the directories above it, and returns its path.
    pub fn file(&self, name: &str, text: &str) -> PathBuf {
        let path = self.0.join(name);

        fs::create_dir_all(path.parent().expect("a file has a parent"))
            .expect("a directory can be made");

        fs::write(&path, text).expect("a scratch file can be written");

        path
    }

    pub fn read(&self, name: &str) -> String {
        fs::read_to_string(self.0.join(name)).expect("the file reads")
    }
}

impl Drop for Scratch {
    fn drop(&mut self) {
        let _ = fs::remove_dir_all(&self.0);
    }
}

/// What a command printed and how it ended.
pub struct Ran {
    pub code: i32,
    pub stdout: String,
    pub stderr: String,
}

impl Ran {
    /// The names of the rules the lines of a `check` report, without the lines.
    pub fn rules(&self) -> BTreeSet<String> {
        self.stdout
            .lines()
            .filter_map(|line| line.split(' ').nth(1))
            .map(str::to_string)
            .collect()
    }
}

pub fn run_in(directory: &Path, arguments: &[&str]) -> Ran {
    let output: Output = Command::new(env!("CARGO_BIN_EXE_stanza-lua"))
        .current_dir(directory)
        .args(arguments)
        .output()
        .expect("the binary runs");

    Ran {
        code: output.status.code().expect("the command ends with a code"),
        stdout: String::from_utf8_lossy(&output.stdout).into_owned(),
        stderr: String::from_utf8_lossy(&output.stderr).into_owned(),
    }
}

/// A body that every rule has something to say about: padding, a run of `local`, and a multi-line `while`.
pub const SAMPLE: &str = "function main()\n\n  local a = 1\n  local b = 2\n  call()\n  while ready() do\n    tick()\n  end\n  done()\nend\n";

pub const PADDING: &str = "remove-block-padding";
pub const RUNS: &str = "separate-declaration-runs";
pub const MULTI_LINE: &str = "separate-multi-line-constructs";

pub fn set(names: &[&str]) -> BTreeSet<String> {
    names.iter().map(|name| (*name).to_string()).collect()
}
