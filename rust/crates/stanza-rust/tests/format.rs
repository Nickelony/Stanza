//! `stanza-rs format` runs rustfmt first and the rules after it. A stand-in program for rustfmt stands in the tests,
//! so they pin what the command does with a formatter, and one test runs the real rustfmt where it is installed.

#![cfg(unix)]

mod common;

use std::os::unix::fs::PermissionsExt;
use std::process::Command;

use common::{Scratch, run_in};

// Removes the trailing spaces of every line and writes LF, as rustfmt does for a text on standard input,
// records how it was started, and prints `newline_style` for `--print-config`: `Auto`, or FAKE_NEWLINE when it is set.
// FAKE_PRINT_FAIL makes the `--print-config` query fail.
const FAKE: &str = "#!/bin/sh\nprintf '%s\\n' \"$@\" >> \"$FAKE_LOG\"\npwd >> \"$FAKE_LOG\"\nif [ \"$1\" = '--print-config' ]; then if [ -n \"$FAKE_PRINT_FAIL\" ]; then exit 1; fi; echo \"newline_style = \\\"${FAKE_NEWLINE:-Auto}\\\"\"; exit 0; fi\nif [ -n \"$FAKE_FAIL\" ]; then echo 'error: cannot format' >&2; exit 1; fi\nif [ -n \"$FAKE_GROW\" ]; then sed 's/[ ]*$//'; echo '// Again.'; elif [ -n \"$FAKE_DROP_BLANKS\" ]; then sed '/^$/d;s/[ ]*$//'; else sed 's/\\r$//;s/[ ]*$//'; fi\n";

// A script that is written and made executable in one step can still be open for writing in a child that another test's
// fork started, and running it then fails with "Text file busy". So the body is written under another name,
// and a child process copies it: the copy is never held open by this process.
fn install(scratch: &Scratch, name: &str, body: &str) {
    let source = scratch.file(&format!("bin/{name}.body"), body);
    let path = scratch.path().join("bin").join(name);

    let copied = Command::new("cp")
        .arg(&source)
        .arg(&path)
        .status()
        .expect("cp runs");

    assert!(copied.success(), "the script can be copied");

    let mut permissions = std::fs::metadata(&path).expect("metadata").permissions();
    permissions.set_mode(0o755);
    std::fs::set_permissions(&path, permissions).expect("the script can be made executable");
}

// Runs the command with only the scratch `bin` directory and the system tools on the path.
fn format_in(scratch: &Scratch, arguments: &[&str], extra: &[(&str, &str)]) -> common::Ran {
    let bin = scratch.path().join("bin");
    let path = format!("{}:/usr/bin:/bin", bin.display());

    let output = Command::new(env!("CARGO_BIN_EXE_stanza-rs"))
        .current_dir(scratch.path())
        .env("PATH", path)
        .env("FAKE_LOG", scratch.path().join("log.txt"))
        .envs(extra.iter().copied())
        .args(["format", "--enable", "separate-declaration-runs"])
        .args(arguments)
        .output()
        .expect("the binary runs");

    common::Ran {
        code: output.status.code().expect("a code"),
        stdout: String::from_utf8_lossy(&output.stdout).into_owned(),
        stderr: String::from_utf8_lossy(&output.stderr).into_owned(),
    }
}

// Trailing spaces for the formatter to remove, padding and a run of `let` for the rules.
const UNFORMATTED: &str = "fn main() {  \n\n    let a = 1;  \n    let b = 2;\n    call();\n}\n";
const FORMATTED: &str = "fn main() {\n    let a = 1;\n    let b = 2;\n\n    call();\n}\n";

fn project(name: &str) -> Scratch {
    let scratch = Scratch::new(name);

    install(&scratch, "rustfmt", FAKE);
    scratch.file(
        "Cargo.toml",
        "[package]\nname = \"a\"\nedition = \"2021\"\n",
    );
    scratch.file("src/lib.rs", UNFORMATTED);

    scratch
}

#[test]
fn format_runs_the_formatter_first_and_the_rules_after_it() {
    let scratch = project("order");
    let ran = format_in(&scratch, &["src"], &[]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("src/lib.rs"), FORMATTED);
    assert!(ran.stdout.contains("formatted"), "{}", ran.stdout);
}

#[test]
fn the_formatter_reads_the_text_from_standard_input_in_the_directory_of_the_file() {
    let scratch = project("arguments");

    format_in(&scratch, &["src"], &[]);

    let log = scratch.read("log.txt");
    let lines: Vec<&str> = log.lines().collect();

    // `--edition` and the edition of the package, and then the directory the formatter ran in, once per run.
    assert_eq!(&lines[..2], ["--edition", "2021"]);
    assert!(lines[2].ends_with("/src"), "{}", lines[2]);
}

#[test]
fn a_link_takes_the_edition_of_the_package_its_target_is_in() {
    let scratch = project("link-edition");

    scratch.file(
        "other/Cargo.toml",
        "[package]\nname = \"b\"\nedition = \"2018\"\n",
    );
    scratch.file("other/src/lib.rs", UNFORMATTED);
    std::fs::remove_file(scratch.path().join("src/lib.rs")).expect("the file goes");
    std::os::unix::fs::symlink("../other/src/lib.rs", scratch.path().join("src/lib.rs"))
        .expect("a link can be made");

    let ran = format_in(&scratch, &["src/lib.rs"], &[]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);

    let log = scratch.read("log.txt");
    let lines: Vec<&str> = log.lines().collect();

    assert_eq!(&lines[..2], ["--edition", "2018"], "{log}");
    assert!(lines[2].ends_with("/other/src"), "{log}");
}

#[test]
fn a_link_in_a_parent_directory_does_not_move_the_file_to_another_package() {
    let scratch = Scratch::new("parent-link");

    install(&scratch, "rustfmt", FAKE);
    scratch.file(
        "pkg/Cargo.toml",
        "[package]\nname = \"a\"\nedition = \"2021\"\n",
    );
    scratch.file("shared/src/lib.rs", UNFORMATTED);
    std::os::unix::fs::symlink("../shared/src", scratch.path().join("pkg/src"))
        .expect("a link can be made");

    let ran = format_in(&scratch, &["pkg/src/lib.rs"], &[]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);

    // `cargo fmt` places the file by the path as written, so the package at `pkg` decides, not the directory the link leads to.
    let log = scratch.read("log.txt");
    let lines: Vec<&str> = log.lines().collect();

    assert_eq!(&lines[..2], ["--edition", "2021"], "{log}");
}

// `pkg/src` is a link to `shared/src`, and a `..` after it leads to `shared`, whose package is edition 2018.
fn linked_source_tree(name: &str) -> Scratch {
    let scratch = Scratch::new(name);

    install(&scratch, "rustfmt", FAKE);
    scratch.file(
        "pkg/Cargo.toml",
        "[package]\nname = \"p\"\nedition = \"2021\"\n",
    );
    scratch.file(
        "shared/Cargo.toml",
        "[package]\nname = \"s\"\nedition = \"2018\"\n",
    );
    scratch.file("shared/lib.rs", UNFORMATTED);
    std::fs::create_dir_all(scratch.path().join("shared/src")).expect("a directory");
    std::os::unix::fs::symlink("../shared/src", scratch.path().join("pkg/src"))
        .expect("a link can be made");

    scratch
}

#[test]
fn a_parent_step_after_a_link_leads_to_the_package_of_the_target() {
    let scratch = linked_source_tree("step-after-link");

    let ran = format_in(&scratch, &["pkg/src/../lib.rs"], &[]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);

    let log = scratch.read("log.txt");

    assert_eq!(
        &log.lines().collect::<Vec<_>>()[..2],
        ["--edition", "2018"],
        "{log}"
    );
}

#[test]
fn a_directory_argument_that_steps_up_from_a_link_walks_the_package_of_the_target() {
    let scratch = linked_source_tree("directory-after-link");

    let ran = format_in(&scratch, &["pkg/src/.."], &[]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);

    let log = scratch.read("log.txt");

    assert_eq!(
        &log.lines().collect::<Vec<_>>()[..2],
        ["--edition", "2018"],
        "{log}"
    );
}

#[test]
fn a_parent_step_out_of_a_directory_below_a_link_stays_in_the_package_of_the_link() {
    let scratch = linked_source_tree("step-below-link");

    std::fs::create_dir_all(scratch.path().join("shared/src/sub")).expect("a directory");
    scratch.file("shared/src/lib.rs", UNFORMATTED);

    let ran = format_in(&scratch, &["pkg/src/sub/../lib.rs"], &[]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);

    // `sub/..` is the directory `pkg/src`, so the file is `pkg/src/lib.rs`, which `cargo fmt` places in the package at `pkg`.
    let log = scratch.read("log.txt");

    assert_eq!(
        &log.lines().collect::<Vec<_>>()[..2],
        ["--edition", "2021"],
        "{log}"
    );
}

#[test]
fn a_parent_step_out_of_a_link_that_leads_to_a_sibling_directory_stays_in_the_package_of_the_link()
{
    let scratch = linked_source_tree("step-out-of-inner-link");

    std::fs::create_dir_all(scratch.path().join("shared/src/sub")).expect("a directory");
    scratch.file("shared/src/lib.rs", UNFORMATTED);
    std::os::unix::fs::symlink("sub", scratch.path().join("shared/src/inner"))
        .expect("a link can be made");

    let ran = format_in(&scratch, &["pkg/src/inner/../lib.rs"], &[]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);

    // `inner` leads to `sub`, so `inner/..` is `pkg/src` again, and the link `src` itself is not stepped out of.
    let log = scratch.read("log.txt");

    assert_eq!(
        &log.lines().collect::<Vec<_>>()[..2],
        ["--edition", "2021"],
        "{log}"
    );
}

#[test]
fn a_parent_step_out_of_a_link_that_leads_out_of_the_tree_reads_the_package_of_its_target() {
    let scratch = linked_source_tree("step-out-of-outer-link");

    scratch.file("other/Cargo.toml", "[package]\nname = \"o\"\n");
    scratch.file("other/lib.rs", UNFORMATTED);
    std::fs::create_dir_all(scratch.path().join("other/d")).expect("a directory");
    std::os::unix::fs::symlink("../../other/d", scratch.path().join("shared/src/out"))
        .expect("a link can be made");

    let ran = format_in(&scratch, &["pkg/src/out/../lib.rs"], &[]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);

    // A package that names no edition reads as 2015.
    let log = scratch.read("log.txt");

    assert_eq!(
        &log.lines().collect::<Vec<_>>()[..2],
        ["--edition", "2015"],
        "{log}"
    );
}

#[test]
fn a_second_run_changes_nothing() {
    let scratch = project("second-run");

    format_in(&scratch, &["src"], &[]);

    let again = format_in(&scratch, &["src"], &[]);

    assert_eq!(again.code, 0);
    assert!(!again.stdout.contains("formatted"), "{}", again.stdout);
    assert_eq!(scratch.read("src/lib.rs"), FORMATTED);
}

#[test]
fn check_writes_nothing_and_exits_with_1_when_a_file_would_change() {
    let scratch = project("check");
    let ran = format_in(&scratch, &["--check", "src"], &[]);

    assert_eq!(ran.code, 1);
    assert!(ran.stdout.contains("would format"), "{}", ran.stdout);
    assert_eq!(scratch.read("src/lib.rs"), UNFORMATTED);

    scratch.file("src/lib.rs", FORMATTED);

    assert_eq!(format_in(&scratch, &["--check", "src"], &[]).code, 0);
}

#[test]
fn none_runs_no_formatter_and_the_rules_still_run() {
    let scratch = project("none");
    let ran = format_in(&scratch, &["--formatter", "none", "src"], &[]);

    assert_eq!(ran.code, 0);

    // The trailing spaces stay, because no formatter ran, and the rules wrote their lines.
    assert_eq!(
        scratch.read("src/lib.rs"),
        "fn main() {  \n    let a = 1;  \n    let b = 2;\n\n    call();\n}\n"
    );

    assert!(!scratch.path().join("log.txt").exists());
}

#[test]
fn the_key_names_the_formatter_when_the_flag_does_not() {
    let scratch = project("key");

    scratch.file("stanza.toml", "[rust]\nformatter = \"none\"\n");

    format_in(&scratch, &["src"], &[]);

    assert!(!scratch.path().join("log.txt").exists());

    let flag = format_in(&scratch, &["--formatter", "rustfmt", "src"], &[]);

    assert_eq!(flag.code, 0);
    assert!(scratch.path().join("log.txt").exists());
}

#[test]
fn auto_goes_without_a_formatter_that_is_not_installed_and_says_so() {
    let scratch = project("auto-missing");

    std::fs::remove_file(scratch.path().join("bin/rustfmt")).expect("the stand-in goes");

    let ran = format_in(&scratch, &["src"], &[]);

    assert_eq!(ran.code, 0);
    assert!(
        ran.stderr
            .contains("note: rustfmt was not found on the path, so the rules ran alone."),
        "{}",
        ran.stderr
    );

    assert_eq!(
        scratch.read("src/lib.rs"),
        "fn main() {  \n    let a = 1;  \n    let b = 2;\n\n    call();\n}\n"
    );
}

#[test]
fn a_formatter_that_is_named_and_not_installed_is_an_error_before_any_file_is_read() {
    let scratch = project("named-missing");

    std::fs::remove_file(scratch.path().join("bin/rustfmt")).expect("the stand-in goes");

    let ran = format_in(&scratch, &["--formatter", "rustfmt", "src"], &[]);

    assert_eq!(ran.code, 2);
    assert!(
        ran.stderr.contains("rustfmt is not installed."),
        "{}",
        ran.stderr
    );
    assert_eq!(scratch.read("src/lib.rs"), UNFORMATTED);
}

#[test]
fn a_formatter_that_refuses_a_file_ends_the_run_with_2_and_leaves_the_file() {
    let scratch = project("refuses");
    let ran = format_in(&scratch, &["src"], &[("FAKE_FAIL", "1")]);

    assert_eq!(ran.code, 2);
    assert!(
        ran.stderr.contains("rustfmt: error: cannot format"),
        "{}",
        ran.stderr
    );
    assert_eq!(scratch.read("src/lib.rs"), UNFORMATTED);
}

#[test]
fn a_formatter_that_removes_the_lines_the_rules_write_settles_the_file() {
    let scratch = project("drop-blanks");

    for arguments in [&["src"][..], &["src"][..], &["--check", "src"][..]] {
        let ran = format_in(&scratch, arguments, &[("FAKE_DROP_BLANKS", "1")]);

        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert!(ran.stderr.contains("0 not settled"), "{}", ran.stderr);
        assert_eq!(scratch.read("src/lib.rs"), FORMATTED);
    }
}

#[test]
fn a_formatter_that_adds_a_line_on_every_run_leaves_the_file_unsettled() {
    let scratch = project("unsettled");
    let ran = format_in(&scratch, &["src"], &[("FAKE_GROW", "1")]);

    assert_eq!(ran.code, 1);
    assert!(
        ran.stderr.contains(
            "unsettled: the formatter changes what the rules wrote. Run the command again. If this repeats, disable the rule"
        ),
        "{}",
        ran.stderr
    );
    assert!(ran.stderr.contains("1 not settled"), "{}", ran.stderr);

    // The last fix is written, as the Python tool writes it.
    assert_eq!(
        scratch.read("src/lib.rs"),
        format!("{FORMATTED}{}", "// Again.\n".repeat(3))
    );
}

#[test]
fn a_byte_order_mark_stays_out_of_the_formatters_way_and_in_the_file() {
    let scratch = project("bom");

    scratch.file("src/lib.rs", &format!("\u{feff}{UNFORMATTED}"));

    let ran = format_in(&scratch, &["src"], &[]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("src/lib.rs"), format!("\u{feff}{FORMATTED}"));
}

fn installed(program: &str) -> bool {
    Command::new(program).arg("--version").output().is_ok()
}

#[test]
fn the_real_rustfmt_formats_the_text_and_then_the_rules_run() {
    if !installed("rustfmt") {
        eprintln!("rustfmt is not installed, so the stand-in tests are the only ones that ran");
        return;
    }

    let scratch = Scratch::new("real");
    scratch.file(
        "stanza.toml",
        "[rust]\nenable = [\"separate-declaration-runs\"]\n",
    );

    scratch.file(
        "Cargo.toml",
        "[package]\nname = \"a\"\nedition = \"2021\"\n",
    );
    scratch.file(
        "src/lib.rs",
        "fn main( ) {\n\n let a   = 1;\n let b = 2;\n call();\n}\n",
    );

    // The real program is found on the system path, so the run keeps it.
    let path = std::env::var("PATH").expect("a path");

    let output = Command::new(env!("CARGO_BIN_EXE_stanza-rs"))
        .current_dir(scratch.path())
        .env("PATH", path)
        .args(["format", "src"])
        .output()
        .expect("the binary runs");

    assert_eq!(
        output.status.code(),
        Some(0),
        "{}",
        String::from_utf8_lossy(&output.stderr)
    );
    assert_eq!(scratch.read("src/lib.rs"), FORMATTED);

    // And a second run has nothing left to do.
    let second = run_in(scratch.path(), &["format", "--check", "src"]);

    assert_eq!(second.code, 0, "{}", second.stderr);
}

#[test]
fn the_blank_line_the_real_rustfmt_removes_between_arguments_settles() {
    if !installed("rustfmt") {
        eprintln!("rustfmt is not installed, so the stand-in tests are the only ones that ran");
        return;
    }

    let scratch = Scratch::new("arguments-settle");
    scratch.file("stanza.toml", "[rust]\nlevel = \"stanza\"\n");
    scratch.file(
        "a.rs",
        "fn main() {\n    let total = add(\n        1,\n        compute(|value| {\n            let doubled = value * 2;\n            doubled + 1\n        }),\n        3,\n    );\n}\n",
    );

    let first = run_in(scratch.path(), &["format", "a.rs"]);

    assert_eq!(first.code, 0, "{}", first.stderr);
    assert!(
        scratch.read("a.rs").contains("1,\n\n        compute("),
        "{}",
        scratch.read("a.rs")
    );
    assert_eq!(
        run_in(scratch.path(), &["format", "--check", "a.rs"]).code,
        0
    );
}

fn crlf(text: &str) -> String {
    text.replace('\n', "\r\n")
}

#[test]
fn a_crlf_file_stays_crlf_through_the_formatter_and_the_rules() {
    let scratch = project("crlf");

    scratch.file("src/lib.rs", &crlf(UNFORMATTED));

    let ran = format_in(&scratch, &["src"], &[]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("src/lib.rs"), crlf(FORMATTED));

    let again = format_in(&scratch, &["--check", "src"], &[]);

    assert_eq!(again.code, 0, "{}", again.stdout);
}

#[test]
fn a_newline_style_of_the_project_decides_the_endings_instead() {
    let scratch = project("newline-style");

    scratch.file("src/lib.rs", &crlf(UNFORMATTED));

    let ran = format_in(&scratch, &["src"], &[("FAKE_NEWLINE", "Unix")]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("src/lib.rs"), FORMATTED);
}

#[test]
fn the_real_rustfmt_keeps_the_crlf_endings_of_a_file() {
    if !installed("rustfmt") {
        eprintln!("rustfmt is not installed, so the stand-in tests are the only ones that ran");
        return;
    }

    let scratch = Scratch::new("real-crlf");
    scratch.file(
        "stanza.toml",
        "[rust]\nenable = [\"separate-declaration-runs\"]\n",
    );

    scratch.file(
        "Cargo.toml",
        "[package]\nname = \"a\"\nedition = \"2021\"\n",
    );
    scratch.file(
        "src/lib.rs",
        &crlf("fn main() {\n\n  let a  = 1;\n  let b = 2;\n  call();\n}\n"),
    );

    let path = std::env::var("PATH").expect("a path");

    let output = Command::new(env!("CARGO_BIN_EXE_stanza-rs"))
        .current_dir(scratch.path())
        .env("PATH", path)
        .args(["format", "src"])
        .output()
        .expect("the binary runs");

    assert_eq!(
        output.status.code(),
        Some(0),
        "{}",
        String::from_utf8_lossy(&output.stderr)
    );
    assert_eq!(scratch.read("src/lib.rs"), crlf(FORMATTED));
}

#[test]
fn a_failed_query_for_the_newline_style_leaves_the_endings_rustfmt_wrote() {
    let scratch = project("query-fails");

    scratch.file("src/lib.rs", &crlf(UNFORMATTED));

    let ran = format_in(&scratch, &["src"], &[("FAKE_PRINT_FAIL", "1")]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("src/lib.rs"), FORMATTED);
}

#[test]
fn the_endings_follow_the_first_line_of_the_text() {
    let scratch = project("mixed");

    let lf_first = UNFORMATTED.replace("{  \n\n", "{  \n\r\n");
    scratch.file("src/lib.rs", &lf_first);

    format_in(&scratch, &["src"], &[]);

    assert!(!scratch.read("src/lib.rs").contains('\r'));

    let crlf_first = UNFORMATTED.replacen('\n', "\r\n", 1);
    scratch.file("src/lib.rs", &crlf_first);

    format_in(&scratch, &["src"], &[]);

    assert_eq!(scratch.read("src/lib.rs"), crlf(FORMATTED));
}

#[test]
fn the_newline_style_is_asked_once_for_each_directory() {
    let scratch = project("cached");

    scratch.file("src/lib.rs", &crlf(UNFORMATTED));
    scratch.file("src/other.rs", &crlf(UNFORMATTED));

    format_in(&scratch, &["src"], &[]);

    let queries = scratch
        .read("log.txt")
        .lines()
        .filter(|line| *line == "--print-config")
        .count();

    assert_eq!(queries, 1);
}

#[test]
fn the_real_rustfmt_honors_a_newline_style_beside_a_file_in_a_directory() {
    if !installed("rustfmt") {
        eprintln!("rustfmt is not installed, so the stand-in tests are the only ones that ran");
        return;
    }

    let scratch = Scratch::new("real-unix-sub");

    scratch.file(
        "Cargo.toml",
        "[package]\nname = \"a\"\nedition = \"2021\"\n",
    );
    scratch.file("sub/rustfmt.toml", "newline_style = \"Unix\"\n");
    scratch.file("sub/x.rs", &crlf("fn main() {\n  let a  = 1;\n}\n"));

    let path = std::env::var("PATH").expect("a path");

    let output = Command::new(env!("CARGO_BIN_EXE_stanza-rs"))
        .current_dir(scratch.path())
        .env("PATH", path)
        .args(["format", "sub/x.rs"])
        .output()
        .expect("the binary runs");

    assert_eq!(
        output.status.code(),
        Some(0),
        "{}",
        String::from_utf8_lossy(&output.stderr)
    );
    assert_eq!(scratch.read("sub/x.rs"), "fn main() {\n    let a = 1;\n}\n");
}

#[test]
fn the_real_rustfmt_asks_about_the_target_of_a_link_and_not_the_directory_of_the_link() {
    if !installed("rustfmt") {
        eprintln!("rustfmt is not installed, so the stand-in tests are the only ones that ran");
        return;
    }

    let scratch = Scratch::new("real-link");

    scratch.file(
        "Cargo.toml",
        "[package]\nname = \"a\"\nedition = \"2021\"\n",
    );
    scratch.file("other/rustfmt.toml", "newline_style = \"Unix\"\n");
    scratch.file("other/real.rs", "fn main() {\n  let a  = 1;\n}\n");
    scratch.file("src/a.rs", &crlf("fn main() {\n  let a  = 1;\n}\n"));

    std::os::unix::fs::symlink("../other/real.rs", scratch.path().join("src/0link.rs"))
        .expect("a link can be made");

    let path = std::env::var("PATH").expect("a path");

    let output = Command::new(env!("CARGO_BIN_EXE_stanza-rs"))
        .current_dir(scratch.path())
        .env("PATH", path)
        .args(["format", "src/0link.rs", "src/a.rs"])
        .output()
        .expect("the binary runs");

    assert_eq!(
        output.status.code(),
        Some(0),
        "{}",
        String::from_utf8_lossy(&output.stderr)
    );

    // The file beside no config keeps its CRLF, whatever the cache learned about the link's target.
    assert_eq!(
        scratch.read("src/a.rs"),
        crlf("fn main() {\n    let a = 1;\n}\n")
    );
    assert_eq!(
        scratch.read("other/real.rs"),
        "fn main() {\n    let a = 1;\n}\n"
    );
}

#[test]
fn a_text_without_a_line_ending_is_left_to_the_platform() {
    let scratch = project("no-newline");

    scratch.file("src/lib.rs", "fn main() {}");

    let ran = format_in(&scratch, &["src"], &[]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert!(!scratch.read("src/lib.rs").contains('\r'));
}

#[test]
fn a_successful_formatter_cannot_erase_nonblank_input() {
    let scratch = Scratch::new("empty-output");

    install(&scratch, "rustfmt", "#!/bin/sh\ncat >/dev/null\n");
    for text in [UNFORMATTED, "// comment\n", "\u{feff}fn main() {}\n"] {
        scratch.file("a.rs", text);
        let ran = format_in(&scratch, &["a.rs"], &[]);

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(
            ran.stderr.contains("rustfmt: empty output"),
            "{}",
            ran.stderr
        );
        assert_eq!(scratch.read("a.rs"), text);
    }
}

#[test]
fn direction_marks_are_whitespace_on_both_sides_of_rustfmt() {
    let scratch = Scratch::new("direction-marks");

    install(
        &scratch,
        "rustfmt",
        "#!/bin/sh\ncat >/dev/null\nprintf '%s\\n' \"$MARK\"\n",
    );
    for mark in ["\u{200e}", "\u{200f}"] {
        scratch.file("a.rs", UNFORMATTED);
        let ran = format_in(&scratch, &["a.rs"], &[("MARK", mark)]);

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert_eq!(scratch.read("a.rs"), UNFORMATTED);

        scratch.file("a.rs", &format!("\u{feff}{mark}\n"));
        let blank = format_in(&scratch, &["a.rs"], &[("MARK", "")]);

        assert_eq!(blank.code, 0, "{}", blank.stderr);
        assert_eq!(scratch.read("a.rs"), "\u{feff}\n");
    }
}
