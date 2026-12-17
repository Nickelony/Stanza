//! How `stanza-rs format` runs rustfmt: on one file through standard input, with the edition of the crate that holds it.

use std::collections::{HashSet, VecDeque};
use std::ffi::OsString;
use std::path::{Path, PathBuf};

use ra_ap_syntax::Edition;
use stanza_core::cli::Dialects;
use stanza_core::formatter::{EndingsSpec, FormatterSpec, resolved};
use toml::{Table, Value};

/// The edition `cargo fmt` would pass for a file that no package holds: the one Stanza reads with.
const EDITION_WITHOUT_PACKAGE: &str = "2024";

/// The edition of a package that names none, as Cargo reads it.
const DEFAULT_EDITION: &str = "2015";

/// rustfmt reads the text from standard input, so it never follows a `mod` to another file.
/// It writes LF for a text that came through standard input, so a CRLF file gets its endings back unless `newline_style` says otherwise.
/// It runs in the real directory of the file, with every link followed, where it finds the nearest `rustfmt.toml`,
/// and takes the edition on the command line from the path as written, as `cargo fmt` does.
pub const FORMATTER: FormatterSpec = FormatterSpec {
    name: "rustfmt",
    arguments,
    validate_input: |_| Ok(()),
    in_file_directory: true,
    keeps_crlf: Some(EndingsSpec {
        query: |path| {
            vec![
                OsString::from("--print-config"),
                OsString::from("current"),
                path.as_os_str().to_os_string(),
            ]
        },
        key: "newline_style",
        follows_text: "Auto",
    }),
};

fn arguments(path: &Path) -> Vec<OsString> {
    vec![
        OsString::from("--edition"),
        OsString::from(edition_of(path)),
    ]
}

pub(crate) fn syntax_edition(path: &Path, dialects: &mut Dialects) -> Edition {
    source_settings(path, dialects, None).0
}

// Module discovery reads the manifests first and records crate roots alongside the edition cache.
pub(crate) fn source_settings(
    path: &Path,
    dialects: &mut Dialects,
    mut targets: Option<&mut HashSet<PathBuf>>,
) -> (Edition, bool) {
    let Some(source) = normalized(path) else {
        return (Edition::CURRENT, false);
    };
    let Some(directory) = source.parent() else {
        return (Edition::CURRENT, false);
    };
    let mut lookup = |directory: &Path| {
        dialects
            .entry(directory.to_path_buf())
            .or_insert_with_key(|directory| package_edition(directory, targets.as_deref_mut()))
            .parse()
            .unwrap_or(Edition::CURRENT)
    };

    // A file link keeps its own Cargo target identity and layout but takes the edition of its destination.
    let mut edition = lookup(directory);
    if let Some(destination) = file_link_target(path)
        && let Some(parent) = destination.parent()
        && parent != directory
    {
        edition = lookup(parent);
    }

    (
        edition,
        targets.is_some_and(|paths| paths.contains(&source)),
    )
}

/// The edition of the nearest Cargo package, including a value inherited from its workspace.
#[must_use]
pub fn edition_of(path: &Path) -> String {
    file_link_target(path)
        .or_else(|| normalized(path))
        .as_deref()
        .and_then(Path::parent)
        .map_or_else(
            || EDITION_WITHOUT_PACKAGE.to_string(),
            |directory| package_edition(directory, None),
        )
}

// `cargo fmt` finds the package of a file by the path as written, so a link in a parent directory does not move the file,
// unless a `..` steps out of it (see `normalized`):
// only a file that is itself a link takes the place of its target.
fn file_link_target(path: &Path) -> Option<PathBuf> {
    if std::fs::symlink_metadata(path).is_ok_and(|own| own.file_type().is_symlink()) {
        normalized(&resolved(path))
    } else {
        None
    }
}

// The path made absolute with `.` and `..` folded away, for a path that no link in a parent directory may move.
// A `..` is read as the file system reads it: it steps out of the directory before it, and when that directory is a link,
// out of the directory the link leads to. Only that link is replaced by its target, and the target is folded the same way.
// Every other component stays as written, so a link that no `..` steps out of is not followed.
fn normalized(path: &Path) -> Option<PathBuf> {
    // A limit on the links followed for one path, so a cycle of links ends.
    const LINK_LIMIT: usize = 40;

    let mut queue: VecDeque<OsString> = std::path::absolute(path)
        .ok()?
        .components()
        .map(|component| component.as_os_str().to_os_string())
        .collect();

    let mut folded = PathBuf::new();
    let mut hops = 0;

    while let Some(item) = queue.pop_front() {
        if item == ".." {
            let target = std::fs::symlink_metadata(&folded)
                .is_ok_and(|own| own.file_type().is_symlink())
                .then(|| std::fs::read_link(&folded).ok())
                .flatten()
                .filter(|_| hops < LINK_LIMIT);

            folded.pop();

            if let Some(target) = target {
                hops += 1;
                queue.push_front(item);

                for component in target.components().rev() {
                    queue.push_front(component.as_os_str().to_os_string());
                }
            }
        } else if item != "." {
            folded.push(item);
        }
    }

    Some(folded)
}

fn package_edition(path: &Path, targets: Option<&mut HashSet<PathBuf>>) -> String {
    for directory in path.ancestors() {
        let Some(manifest) = read_manifest(&directory.join("Cargo.toml")) else {
            continue;
        };

        let Some(package) = manifest.get("package").and_then(Value::as_table) else {
            continue;
        };

        if let Some(targets) = targets {
            // Cache only this source directory so a path into a different package cannot affect its roots.
            collect_targets(&manifest, package, |target| {
                if let Some(file) = normalized(&directory.join(target))
                    && file.parent() == Some(path)
                {
                    targets.insert(file);
                }
            });
        }
        return match package.get("edition") {
            Some(Value::String(edition)) => edition.clone(),
            Some(Value::Table(inherit))
                if inherit.get("workspace") == Some(&Value::Boolean(true)) =>
            {
                workspace_edition(directory, &manifest, package)
                    .unwrap_or_else(|| DEFAULT_EDITION.to_string())
            }
            _ => DEFAULT_EDITION.to_string(),
        };
    }

    EDITION_WITHOUT_PACKAGE.to_string()
}

// Only a listed target needs its own layout when another crate also imports it as a module.
fn collect_targets(manifest: &Table, package: &Table, mut add: impl FnMut(&str)) {
    if let Some(lib) = manifest.get("lib").and_then(Value::as_table) {
        add(lib
            .get("path")
            .and_then(Value::as_str)
            .unwrap_or("src/lib.rs"));
    } else if package.get("autolib").and_then(Value::as_bool) != Some(false) {
        add("src/lib.rs");
    }

    let mut main = package.get("autobins").and_then(Value::as_bool) != Some(false);
    if let Some(bins) = manifest.get("bin").and_then(Value::as_array) {
        for bin in bins {
            let path = bin.get("path").and_then(Value::as_str);
            if bin.get("name") == package.get("name") {
                main = path.is_none();
            }
            if let Some(path) = path {
                add(path);
            }
        }
    }
    if main {
        add("src/main.rs");
    }
}

fn read_manifest(path: &Path) -> Option<Table> {
    std::fs::read_to_string(path).ok()?.parse::<Table>().ok()
}

fn workspace_edition(directory: &Path, manifest: &Table, package: &Table) -> Option<String> {
    let root = if let Some(path) = package.get("workspace") {
        read_manifest(&directory.join(path.as_str()?).join("Cargo.toml"))?
    } else if manifest.contains_key("workspace") {
        return inherited_edition(manifest);
    } else {
        directory.ancestors().skip(1).find_map(|ancestor| {
            read_manifest(&ancestor.join("Cargo.toml"))
                .filter(|manifest| manifest.contains_key("workspace"))
        })?
    };

    inherited_edition(&root)
}

fn inherited_edition(manifest: &Table) -> Option<String> {
    manifest
        .get("workspace")?
        .get("package")?
        .get("edition")?
        .as_str()
        .map(str::to_string)
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::fs;
    use std::path::PathBuf;

    struct Tree(PathBuf);

    impl Tree {
        fn new(name: &str) -> Self {
            let path =
                std::env::temp_dir().join(format!("stanza-edition-{}-{name}", std::process::id()));

            let _ = fs::remove_dir_all(&path);
            fs::create_dir_all(&path).expect("a scratch directory can be made");

            Self(path)
        }

        fn file(&self, name: &str, text: &str) -> PathBuf {
            let path = self.0.join(name);

            fs::create_dir_all(path.parent().expect("a parent")).expect("a directory can be made");
            fs::write(&path, text).expect("a file can be written");

            path
        }
    }

    impl Drop for Tree {
        fn drop(&mut self) {
            let _ = fs::remove_dir_all(&self.0);
        }
    }

    #[test]
    fn a_parent_step_is_folded_away_by_name() {
        let tree = Tree::new("parent-step");

        tree.file(
            "Cargo.toml",
            "[package]\nname = \"a\"\nedition = \"2021\"\n",
        );
        tree.file("src/lib.rs", "");

        let file = tree.0.join("other").join("..").join("src").join("lib.rs");

        assert_eq!(edition_of(&file), "2021");
    }

    #[test]
    fn a_package_names_its_edition() {
        let tree = Tree::new("package");

        tree.file(
            "Cargo.toml",
            "[package]\nname = \"a\"\nedition = \"2021\"\n",
        );
        let file = tree.file("src/lib.rs", "");

        assert_eq!(edition_of(&file), "2021");
    }

    #[test]
    fn a_package_without_an_edition_is_2015() {
        let tree = Tree::new("none");

        tree.file("Cargo.toml", "[package]\nname = \"a\"\n");
        let file = tree.file("src/lib.rs", "");

        assert_eq!(edition_of(&file), "2015");
    }

    #[test]
    fn a_member_inherits_the_edition_of_its_workspace() {
        let tree = Tree::new("workspace");

        tree.file(
            "Cargo.toml",
            "[workspace]\nmembers = [\"a\"]\n[workspace.package]\nedition = \"2018\"\n",
        );
        tree.file(
            "a/Cargo.toml",
            "[package]\nname = \"a\"\nedition.workspace = true\n",
        );
        let file = tree.file("a/src/lib.rs", "");

        assert_eq!(edition_of(&file), "2018");
    }

    #[test]
    fn a_root_package_inherits_from_its_own_workspace() {
        let tree = Tree::new("root");
        tree.file(
            "Cargo.toml",
            "[package]\nname = \"a\"\nedition.workspace = true\n[workspace.package]\nedition = \"2021\"\n",
        );

        assert_eq!(edition_of(&tree.file("src/lib.rs", "")), "2021");
    }

    #[test]
    fn an_explicit_workspace_takes_precedence_over_a_parent_workspace() {
        let tree = Tree::new("sibling");
        tree.file("Cargo.toml", "[workspace.package]\nedition = \"2018\"\n");
        tree.file(
            "workspace/Cargo.toml",
            "[workspace]\nmembers = [\"../a\"]\n[workspace.package]\nedition = \"2021\"\n",
        );
        tree.file(
            "a/Cargo.toml",
            "[package]\nname = \"a\"\nworkspace = \"../workspace\"\nedition.workspace = true\n",
        );

        assert_eq!(edition_of(&tree.file("a/src/lib.rs", "")), "2021");
    }

    #[test]
    fn a_file_in_no_package_gets_the_edition_stanza_reads_with() {
        let tree = Tree::new("loose");
        let file = tree.file("a.rs", "");

        assert_eq!(edition_of(&file), "2024");
    }
}
