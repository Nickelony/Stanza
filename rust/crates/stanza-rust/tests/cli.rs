//! Runs the `stanza-rs` binary on files in a scratch directory, to pin how `fix` writes them.

use std::fs;
use std::path::{Path, PathBuf};
use std::process::{Command, Output};

const UNFIXED: &str = "fn main() {\n\n    work();\n\n}\n";
const FIXED: &str = "fn main() {\n    work();\n}\n";

// A directory of its own, removed on drop even when it holds a read-only file.
struct Scratch(PathBuf);

impl Scratch {
    fn new(name: &str) -> Self {
        let path = std::env::temp_dir().join(format!("stanza-rs-{}-{name}", std::process::id()));

        let _ = fs::remove_dir_all(&path);
        fs::create_dir_all(&path).expect("a scratch directory can be made");

        Self(path)
    }

    fn file(&self, name: &str, text: &str) -> PathBuf {
        let path = self.0.join(name);

        fs::write(&path, text).expect("a scratch file can be written");

        path
    }

    fn leftovers(&self) -> Vec<String> {
        fs::read_dir(&self.0)
            .expect("the scratch directory can be read")
            .map(|entry| {
                entry
                    .expect("an entry can be read")
                    .file_name()
                    .to_string_lossy()
                    .into_owned()
            })
            .filter(|name| name.ends_with(".stanza-tmp"))
            .collect()
    }
}

impl Drop for Scratch {
    fn drop(&mut self) {
        if let Ok(entries) = fs::read_dir(&self.0) {
            for entry in entries.flatten() {
                make_writable(&entry.path());
            }
        }

        let _ = fs::remove_dir_all(&self.0);
    }
}

#[allow(clippy::permissions_set_readonly_false)]
fn make_writable(path: &Path) {
    if let Ok(metadata) = fs::metadata(path) {
        let mut permissions = metadata.permissions();

        permissions.set_readonly(false);
        let _ = fs::set_permissions(path, permissions);
    }
}

fn fix(path: &Path) -> Output {
    Command::new(env!("CARGO_BIN_EXE_stanza-rs"))
        .arg("fix")
        .arg(path)
        .output()
        .expect("the binary runs")
}

#[test]
fn fix_writes_the_file_and_leaves_no_temporary_file() {
    let scratch = Scratch::new("writes");
    let path = scratch.file("a.rs", UNFIXED);

    let output = fix(&path);

    assert_eq!(fs::read_to_string(&path).expect("the file reads"), FIXED);
    assert!(String::from_utf8_lossy(&output.stdout).contains("fixed"));
    assert!(scratch.leftovers().is_empty());
}

#[test]
fn fix_refuses_a_read_only_file_and_says_nothing_was_fixed() {
    let scratch = Scratch::new("read-only");
    let path = scratch.file("a.rs", UNFIXED);

    let mut permissions = fs::metadata(&path)
        .expect("the file has metadata")
        .permissions();
    permissions.set_readonly(true);
    fs::set_permissions(&path, permissions).expect("the file can be made read-only");

    let output = fix(&path);

    assert_eq!(output.status.code(), Some(2));
    assert!(String::from_utf8_lossy(&output.stderr).contains("read-only"));
    assert!(!String::from_utf8_lossy(&output.stdout).contains("fixed"));
    assert_eq!(fs::read_to_string(&path).expect("the file reads"), UNFIXED);
    assert!(scratch.leftovers().is_empty());

    // A second run must not be blocked by anything the first one left.
    assert_eq!(fix(&path).status.code(), Some(2));
}

#[cfg(unix)]
#[test]
fn fix_refuses_a_broken_configuration_link() {
    for (name, target) in [
        ("stanza.toml", "shared.toml"),
        (".stanza.toml", ".stanza.toml"),
    ] {
        let scratch = Scratch::new(name);
        let path = scratch.file("a.rs", UNFIXED);

        std::os::unix::fs::symlink(target, scratch.0.join(name)).expect("a link can be made");

        let output = Command::new(env!("CARGO_BIN_EXE_stanza-rs"))
            .current_dir(&scratch.0)
            .args(["fix", "a.rs"])
            .output()
            .expect("the binary runs");

        assert_eq!(output.status.code(), Some(2));
        assert!(String::from_utf8_lossy(&output.stderr).contains(name));
        assert_eq!(fs::read_to_string(&path).expect("the file reads"), UNFIXED);
    }
}

#[cfg(unix)]
#[test]
fn fix_writes_through_a_symbolic_link() {
    let scratch = Scratch::new("link");
    let target = scratch.file("target.rs", UNFIXED);
    let link = scratch.0.join("link.rs");

    std::os::unix::fs::symlink(&target, &link).expect("a link can be made");
    fix(&link);

    assert!(
        fs::symlink_metadata(&link)
            .expect("the link exists")
            .file_type()
            .is_symlink()
    );
    assert_eq!(
        fs::read_to_string(&target).expect("the target reads"),
        FIXED
    );
}
