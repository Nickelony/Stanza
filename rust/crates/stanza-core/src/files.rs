//! Finds the files a command line names, and writes a fixed file back.

use std::hash::{BuildHasher, RandomState};
use std::io::{self, Read, Write};
use std::path::{Path, PathBuf};

use same_file::Handle;

use crate::glob::Exclusion;

/// The files of a run, and the paths a walk could not open.
pub struct Collected {
    pub files: Vec<PathBuf>,

    /// A directory or entry that could not be read, with its error. The run reports each and handles the other files.
    pub failures: Vec<(PathBuf, io::Error)>,
}

/// Lists the files to read: a file argument as given, and every file with one of the extensions under a directory argument.
///
/// A directory walk skips `target` and the directories whose name starts with a dot, never opens a directory
/// that `is_excluded` says yes to, and lists files in name order.
/// A file argument that `is_excluded` says yes to is left out too.
///
/// A path that does not exist, leads through a file, or is a link that loops, is a `NotFound` error before any file is listed,
/// as in Python Stanza.
/// A link to a directory inside a directory is not walked, as `os.walk` leaves it.
/// Every other failure is per file: a directory the walk cannot open is a failure of the result,
/// and a named file that cannot be examined or read fails when the run reads it, after the other files are handled.
pub fn collect_files(
    paths: &[PathBuf],
    extensions: &[&str],
    is_excluded: &dyn Fn(&Path) -> bool,
) -> io::Result<Collected> {
    for path in paths {
        if is_missing(path) {
            return Err(io::Error::new(
                io::ErrorKind::NotFound,
                format!("{}: no such file or directory", path.display()),
            ));
        }
    }

    let mut collected = Collected {
        files: Vec::new(),
        failures: Vec::new(),
    };

    for path in paths {
        if is_excluded(path) {
            continue;
        }

        if path.is_dir() {
            walk(path, extensions, is_excluded, &mut collected);
        } else {
            collected.files.push(path.clone());
        }
    }

    Ok(collected)
}

// A path that is not there: absent, a path through something that is no directory, or a link that loops.
// Python reports all three as absent too.
// Every other error is the file's own, whether the path is a link or not, and fails when the run reads it.
fn is_missing(path: &Path) -> bool {
    std::fs::metadata(path).is_err_and(|error| {
        matches!(
            error.kind(),
            io::ErrorKind::NotFound | io::ErrorKind::NotADirectory
        ) || is_loop(&error)
    })
}

// The error of a path that leads through too many links, which has no stable `ErrorKind`.
fn is_loop(error: &io::Error) -> bool {
    #[cfg(any(target_os = "linux", target_os = "android"))]
    const LOOP: i32 = 40;
    #[cfg(any(
        target_os = "macos",
        target_os = "ios",
        target_os = "freebsd",
        target_os = "netbsd",
        target_os = "openbsd",
        target_os = "dragonfly"
    ))]
    const LOOP: i32 = 62;
    #[cfg(any(target_os = "illumos", target_os = "solaris"))]
    const LOOP: i32 = 90;
    // ERROR_CANT_RESOLVE_FILENAME
    #[cfg(windows)]
    const LOOP: i32 = 1921;
    #[cfg(not(any(
        target_os = "linux",
        target_os = "android",
        target_os = "macos",
        target_os = "ios",
        target_os = "freebsd",
        target_os = "netbsd",
        target_os = "openbsd",
        target_os = "dragonfly",
        target_os = "illumos",
        target_os = "solaris",
        windows
    )))]
    const LOOP: i32 = -1;

    error.raw_os_error() == Some(LOOP)
}

fn walk(
    directory: &Path,
    extensions: &[&str],
    is_excluded: &dyn Fn(&Path) -> bool,
    collected: &mut Collected,
) {
    let read =
        std::fs::read_dir(directory).and_then(|entries| entries.collect::<Result<Vec<_>, _>>());

    let mut entries = match read {
        Ok(entries) => entries,
        Err(error) => {
            collected.failures.push((directory.to_path_buf(), error));
            return;
        }
    };

    entries.sort_by_key(std::fs::DirEntry::file_name);

    for entry in entries {
        let path = entry.path();
        let name = entry.file_name();
        let name = name.to_string_lossy();

        // The type of the entry itself, so a link to a directory is not walked, as `os.walk` leaves it, and a loop of links ends.
        let kind = match entry.file_type() {
            Ok(kind) => kind,
            Err(error) => {
                collected.failures.push((path, error));
                continue;
            }
        };

        if kind.is_dir() {
            if name != "target" && !name.starts_with('.') && !is_excluded(&path) {
                walk(&path, extensions, is_excluded, collected);
            }
        } else if (!kind.is_symlink() || !path.is_dir())
            && path
                .extension()
                .is_some_and(|extension| extensions.iter().any(|wanted| extension == *wanted))
            && !is_excluded(&path)
        {
            collected.files.push(path);
        }
    }
}

// Keeping the file open prevents reuse of its identity while the formatter runs.
pub(crate) struct Source<'a> {
    pub path: &'a Path,
    pub text: String,
    target: PathBuf,
    original: Option<Handle>,
}

impl<'a> Source<'a> {
    pub fn read(path: &'a Path, exclusion: &Exclusion, writing: bool) -> io::Result<Option<Self>> {
        let target = if writing || !exclusion.is_empty() {
            std::fs::canonicalize(path)?
        } else {
            path.to_path_buf()
        };

        // An earlier formatter can redirect a link after collection. Check the target this read opens.
        if !exclusion.is_empty() && exclusion.matches_target(path, Some(&target)) {
            return Ok(None);
        }

        let (text, original) = if writing {
            let file = std::fs::File::open(&target)?;
            (io::read_to_string(&file)?, Some(Handle::from_file(file)?))
        } else {
            (std::fs::read_to_string(&target)?, None)
        };

        Ok(Some(Self {
            path,
            text,
            target,
            original,
        }))
    }

    pub fn replace(&self, text: &str) -> io::Result<()> {
        let original = self
            .original
            .as_ref()
            .ok_or_else(|| io::Error::other("a check cannot write a file"))?;
        replace(&self.target, text, || self.verify(original))
    }

    fn verify(&self, original: &Handle) -> io::Result<()> {
        let changed =
            || io::Error::other("the file changed since it was read, so it was left alone");

        if !std::fs::symlink_metadata(&self.target)?.is_file() {
            return Err(changed());
        }

        let mut current = Vec::with_capacity(self.text.len() + 1);
        std::fs::File::open(&self.target)?
            .take(self.text.len() as u64 + 1)
            .read_to_end(&mut current)?;

        if current != self.text.as_bytes()
            || std::fs::canonicalize(self.path)? != self.target
            || Handle::from_path(&self.target)? != *original
        {
            return Err(changed());
        }

        Ok(())
    }
}

/// Replaces a file with the text, keeping its permissions, and writes through a link to the file it points at.
///
/// A read-only file is refused, because that is the author's mark that it stays as it is.
/// A failed write leaves the original in place and tries to remove only its own temporary file.
pub fn write_atomically(path: &Path, text: &str) -> io::Result<()> {
    replace(&std::fs::canonicalize(path)?, text, || Ok(()))
}

fn replace(target: &Path, text: &str, verify: impl FnOnce() -> io::Result<()>) -> io::Result<()> {
    let permissions = std::fs::metadata(target)?.permissions();

    if permissions.readonly() {
        return Err(io::Error::new(
            io::ErrorKind::PermissionDenied,
            "the file is read-only, so it was left alone",
        ));
    }

    let nonce = RandomState::new().hash_one(target);
    let temporary = target.with_file_name(format!(".{nonce:016x}.stanza-tmp"));

    write_and_replace(
        &temporary,
        target,
        text,
        |file| file.set_permissions(permissions),
        verify,
    )
}

struct Pending<'a>(Option<&'a Path>);

impl Drop for Pending<'_> {
    fn drop(&mut self) {
        if let Some(path) = self.0 {
            let _ = std::fs::remove_file(path);
        }
    }
}

fn write_and_replace(
    temporary: &Path,
    target: &Path,
    text: &str,
    copy_permissions: impl FnOnce(&std::fs::File) -> io::Result<()>,
    verify: impl FnOnce() -> io::Result<()>,
) -> io::Result<()> {
    let mut options = std::fs::OpenOptions::new();
    options.write(true).create_new(true);

    #[cfg(unix)]
    {
        use std::os::unix::fs::OpenOptionsExt;

        options.mode(0o600);
    }

    // Drop the file before cleanup on platforms that cannot delete an open file.
    let mut pending = Pending(None);
    let mut file = options.open(temporary)?;
    pending.0 = Some(temporary);

    file.write_all(text.as_bytes())?;
    copy_permissions(&file)?;
    file.sync_all()?;
    drop(file);
    verify()?;
    std::fs::rename(temporary, target)?;
    pending.0.take();

    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::fs;

    #[test]
    fn a_collision_leaves_the_target_and_the_existing_file_alone() {
        let dir = std::env::temp_dir().join(format!("stanza-collision-{}", std::process::id()));
        fs::create_dir(&dir).unwrap();
        let target = dir.join("source");
        let temporary = dir.join("existing.stanza-tmp");
        fs::write(&target, "old").unwrap();
        fs::write(&temporary, "sentinel").unwrap();

        let error = write_and_replace(
            &temporary,
            &target,
            "new",
            |_| unreachable!(),
            || unreachable!(),
        )
        .unwrap_err();
        let original = fs::read_to_string(&target);
        let sentinel = fs::read_to_string(&temporary);
        fs::remove_dir_all(dir).unwrap();

        assert_eq!(error.kind(), io::ErrorKind::AlreadyExists);
        assert_eq!(original.unwrap(), "old");
        assert_eq!(sentinel.unwrap(), "sentinel");
    }

    #[test]
    fn a_failed_permission_copy_removes_the_temporary_file_and_preserves_the_original() {
        let dir = std::env::temp_dir().join(format!("stanza-partial-{}", std::process::id()));
        fs::create_dir(&dir).unwrap();
        let target = dir.join("source");
        let temporary = dir.join("partial.stanza-tmp");
        fs::write(&target, "old").unwrap();

        let error = write_and_replace(
            &temporary,
            &target,
            "replacement",
            |file| {
                assert_eq!(file.metadata()?.len(), "replacement".len() as u64);
                Err(io::ErrorKind::PermissionDenied.into())
            },
            || unreachable!(),
        )
        .unwrap_err();

        assert_eq!(error.kind(), io::ErrorKind::PermissionDenied);
        assert_eq!(fs::read_to_string(&target).unwrap(), "old");
        assert!(!temporary.exists());
        fs::remove_dir_all(dir).unwrap();
    }
}
