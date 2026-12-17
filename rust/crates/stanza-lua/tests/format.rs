//! Stand-ins exercise formatter failures. CI requires the real StyLua, which is optional locally.

#![cfg(unix)]

mod common;

use std::os::unix::fs::PermissionsExt;
use std::process::Command;

use common::{Scratch, run_in};

// Removes the trailing spaces of every line, as a formatter would, and records how it was started.
const FAKE: &str = "#!/bin/sh\nprintf '%s\\n' \"$@\" >> \"$FAKE_LOG\"\nif [ -n \"$FAKE_FAIL\" ]; then echo 'error: cannot format' >&2; exit 1; fi\nif [ -n \"$FAKE_GROW\" ]; then sed 's/[ ]*$//'; echo '-- Again.'; elif [ -n \"$FAKE_DROP_BLANKS\" ]; then sed '/^$/d;s/[ ]*$//'; else sed 's/[ ]*$//'; fi\n";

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

    let output = Command::new(env!("CARGO_BIN_EXE_stanza-lua"))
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

// Trailing spaces for the formatter to remove, padding and a run of `local` for the rules.
const UNFORMATTED: &str = "function f()  \n\n  local a = 1  \n  local b = 2\n  call()\nend\n";
const FORMATTED: &str = "function f()\n  local a = 1\n  local b = 2\n\n  call()\nend\n";

// What the rules alone make of the unformatted text: the trailing spaces stay.
const RULES_ONLY: &str = "function f()  \n  local a = 1  \n  local b = 2\n\n  call()\nend\n";

fn project(name: &str) -> Scratch {
    let scratch = Scratch::new(name);

    install(&scratch, "stylua", FAKE);
    scratch.file("src/a.lua", UNFORMATTED);

    scratch
}

#[test]
fn a_bare_cr_never_reaches_stylua() {
    let scratch = Scratch::new("bare-cr");
    let text = "\u{feff}f()\r\n-- note\rlocal x = [[\n\n\nfoo()\n--]]\n";
    install(&scratch, "stylua", FAKE);
    scratch.file("a.luau", text);

    for flags in [&[][..], &["--check"], &["--reset"]] {
        let ran = format_in(&scratch, flags, &[]);

        assert!(!scratch.path().join("log.txt").exists(), "{flags:?}");
        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(ran.stderr.contains("bare CR on line 2"), "{}", ran.stderr);
        assert_eq!(scratch.read("a.luau"), text);
    }
}

#[test]
fn format_runs_the_formatter_first_and_the_rules_after_it() {
    let scratch = project("order");
    let ran = format_in(&scratch, &["src"], &[]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("src/a.lua"), FORMATTED);
    assert!(ran.stdout.contains("formatted"), "{}", ran.stdout);
}

#[test]
fn the_formatter_reads_the_text_from_standard_input_and_is_told_the_path_of_the_file() {
    let scratch = project("arguments");

    format_in(&scratch, &["src"], &[]);

    let log = scratch.read("log.txt");
    let lines: Vec<&str> = log.lines().collect();

    assert_eq!(
        &lines[..5],
        [
            "--search-parent-directories",
            "--respect-ignores",
            "--stdin-filepath",
            "src/a.lua",
            "-"
        ]
    );
}

#[test]
fn a_second_run_changes_nothing() {
    let scratch = project("second-run");

    format_in(&scratch, &["src"], &[]);

    let again = format_in(&scratch, &["src"], &[]);

    assert_eq!(again.code, 0);
    assert!(!again.stdout.contains("formatted"), "{}", again.stdout);
    assert_eq!(scratch.read("src/a.lua"), FORMATTED);
}

#[test]
fn check_writes_nothing_and_exits_with_1_when_a_file_would_change() {
    let scratch = project("check");
    let ran = format_in(&scratch, &["--check", "src"], &[]);

    assert_eq!(ran.code, 1);
    assert!(ran.stdout.contains("would format"), "{}", ran.stdout);
    assert_eq!(scratch.read("src/a.lua"), UNFORMATTED);

    scratch.file("src/a.lua", FORMATTED);

    assert_eq!(format_in(&scratch, &["--check", "src"], &[]).code, 0);
}

#[test]
fn none_runs_no_formatter_and_the_rules_still_run() {
    let scratch = project("none");
    let ran = format_in(&scratch, &["--formatter", "none", "src"], &[]);

    assert_eq!(ran.code, 0);
    assert_eq!(scratch.read("src/a.lua"), RULES_ONLY);
    assert!(!scratch.path().join("log.txt").exists());
}

#[test]
fn the_key_names_the_formatter_when_the_flag_does_not() {
    let scratch = project("key");

    scratch.file("stanza.toml", "[lua]\nformatter = \"none\"\n");

    format_in(&scratch, &["src"], &[]);

    assert!(!scratch.path().join("log.txt").exists());

    let flag = format_in(&scratch, &["--formatter", "stylua", "src"], &[]);

    assert_eq!(flag.code, 0);
    assert!(scratch.path().join("log.txt").exists());
}

#[test]
fn auto_goes_without_a_formatter_that_is_not_installed_and_says_so() {
    let scratch = project("auto-missing");

    std::fs::remove_file(scratch.path().join("bin/stylua")).expect("the stand-in goes");

    let ran = format_in(&scratch, &["src"], &[]);

    assert_eq!(ran.code, 0);
    assert!(
        ran.stderr
            .contains("note: stylua was not found on the path, so the rules ran alone."),
        "{}",
        ran.stderr
    );

    assert_eq!(scratch.read("src/a.lua"), RULES_ONLY);
}

#[test]
fn a_formatter_that_is_named_and_not_installed_is_an_error_before_any_file_is_read() {
    let scratch = project("named-missing");

    std::fs::remove_file(scratch.path().join("bin/stylua")).expect("the stand-in goes");

    let ran = format_in(&scratch, &["--formatter", "stylua", "src"], &[]);

    assert_eq!(ran.code, 2);
    assert!(
        ran.stderr.contains("stylua is not installed."),
        "{}",
        ran.stderr
    );
    assert_eq!(scratch.read("src/a.lua"), UNFORMATTED);
}

#[test]
fn a_formatter_that_refuses_a_file_ends_the_run_with_2_and_leaves_the_file() {
    let scratch = project("refuses");
    let ran = format_in(&scratch, &["src"], &[("FAKE_FAIL", "1")]);

    assert_eq!(ran.code, 2);
    assert!(
        ran.stderr.contains("stylua: error: cannot format"),
        "{}",
        ran.stderr
    );
    assert_eq!(scratch.read("src/a.lua"), UNFORMATTED);
}

#[test]
fn a_formatter_that_removes_the_lines_the_rules_write_settles_the_file() {
    let scratch = project("drop-blanks");

    for arguments in [&["src"][..], &["src"][..], &["--check", "src"][..]] {
        let ran = format_in(&scratch, arguments, &[("FAKE_DROP_BLANKS", "1")]);

        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert!(ran.stderr.contains("0 not settled"), "{}", ran.stderr);
        assert_eq!(scratch.read("src/a.lua"), FORMATTED);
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
        scratch.read("src/a.lua"),
        format!("{FORMATTED}{}", "-- Again.\n".repeat(3))
    );
}

#[test]
fn a_byte_order_mark_stays_out_of_the_formatters_way_and_in_the_file() {
    let scratch = project("bom");

    scratch.file("src/a.lua", &format!("\u{feff}{UNFORMATTED}"));

    let ran = format_in(&scratch, &["src"], &[]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("src/a.lua"), format!("\u{feff}{FORMATTED}"));
}

fn stylua_available() -> bool {
    let version = Command::new("stylua").arg("--version").output();

    if let Ok(required) = std::env::var("STANZA_STYLUA_VERSION") {
        let output = version.expect("the pinned StyLua must be installed");
        assert!(output.status.success(), "stylua --version failed");
        assert_eq!(
            String::from_utf8_lossy(&output.stdout).trim(),
            format!("stylua {required}")
        );
    } else if version.is_err() {
        eprintln!("stylua is not installed, so only the stand-ins ran");
        return false;
    }

    true
}

#[test]
fn the_real_stylua_takes_a_dash_prefixed_path_after_the_separator() {
    if !stylua_available() {
        return;
    }

    let scratch = Scratch::new("dash");
    for path in ["-new.lua", "--new.lua"] {
        scratch.file(path, "local x=1\n");
        let ran = run_in(
            scratch.path(),
            &["format", "--formatter", "stylua", "--", path],
        );

        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert_eq!(scratch.read(path), "local x = 1\n");
        assert_eq!(
            run_in(scratch.path(), &["format", "--check", "--", path]).code,
            0
        );
    }
}

#[test]
fn the_blank_line_the_real_stylua_removes_between_arguments_settles() {
    if !stylua_available() {
        return;
    }

    let scratch = Scratch::new("arguments-settle");
    let options = ["--enable", "separate-multi-line-arguments", "a.lua"];
    scratch.file(
        "a.lua",
        "add(function(value)\n\treturn value\nend, 2, function(value)\n\treturn value\nend)\n",
    );

    let first = run_in(scratch.path(), &[&["format"][..], &options].concat());

    assert_eq!(first.code, 0, "{}", first.stderr);
    assert!(
        scratch
            .read("a.lua")
            .contains("\tend,\n\n\t2,\n\n\tfunction(value)"),
        "{}",
        scratch.read("a.lua")
    );

    let check = run_in(
        scratch.path(),
        &[&["format", "--check"][..], &options].concat(),
    );

    assert_eq!(check.code, 0, "{}", check.stderr);
}

#[test]
fn a_save_during_formatting_survives_even_when_the_replacement_has_identical_bytes() {
    let scratch = Scratch::new("save");
    install(
        &scratch,
        "stylua",
        "#!/bin/sh\ncat\nif test -f saved; then mv saved src/a.lua; fi\n",
    );

    for saved in ["local x = 42\n", UNFORMATTED] {
        scratch.file("src/a.lua", UNFORMATTED);
        scratch.file("saved", saved);

        let ran = format_in(&scratch, &["src"], &[]);

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(ran.stderr.contains("src/a.lua: error:"), "{}", ran.stderr);
        assert!(!ran.stdout.contains("formatted"));
        assert_eq!(scratch.read("src/a.lua"), saved);
        assert_eq!(
            std::fs::read_dir(scratch.path().join("src"))
                .unwrap()
                .count(),
            1
        );
    }
}

#[test]
fn format_rechecks_exclusions_when_an_earlier_file_redirects_a_link() {
    for check in [false, true] {
        let scratch = Scratch::new("later-link");
        scratch.file("first.lua", UNFORMATTED);
        scratch.file("ordinary.lua", UNFORMATTED);
        scratch.file("generated/protected.lua", UNFORMATTED);
        std::os::unix::fs::symlink("ordinary.lua", scratch.path().join("second.lua")).unwrap();

        install(
            &scratch,
            "stylua",
            "#!/bin/sh\nln -sf generated/protected.lua second.lua\nsed 's/[ ]*$//'\n",
        );

        let mut args = vec!["--exclude", "generated/**", "first.lua", "second.lua"];
        if check {
            args.push("--check");
        }

        let ran = format_in(&scratch, &args, &[]);

        assert_eq!(ran.code, i32::from(check), "{}", ran.stderr);
        assert!(ran.stdout.contains("first.lua"), "{}", ran.stdout);
        assert!(!ran.stdout.contains("second.lua"), "{}", ran.stdout);
        assert!(ran.stderr.contains("1 files,"), "{}", ran.stderr);
        assert_eq!(
            scratch.read("first.lua"),
            if check { UNFORMATTED } else { FORMATTED }
        );
        assert_eq!(scratch.read("ordinary.lua"), UNFORMATTED);
        assert_eq!(scratch.read("generated/protected.lua"), UNFORMATTED);
        assert_eq!(scratch.read("second.lua"), UNFORMATTED);
    }
}

#[test]
fn formatting_refuses_an_in_place_edit_and_a_redirected_link() {
    let scratch = Scratch::new("redirect");
    scratch.file("src/a.lua", UNFORMATTED);
    std::os::unix::fs::symlink("src/a.lua", scratch.path().join("link.lua")).unwrap();
    scratch.file("other.lua", UNFORMATTED);

    install(
        &scratch,
        "stylua",
        "#!/bin/sh\ncat\nln -sf other.lua link.lua\n",
    );
    let ran = format_in(&scratch, &["link.lua"], &[]);
    assert_eq!(ran.code, 2, "{}", ran.stderr);
    assert_eq!(scratch.read("src/a.lua"), UNFORMATTED);
    assert_eq!(scratch.read("other.lua"), UNFORMATTED);

    install(
        &scratch,
        "stylua",
        "#!/bin/sh\ncat\nprintf 'later save' > src/a.lua\n",
    );
    let ran = format_in(&scratch, &["src"], &[]);
    assert_eq!(ran.code, 2, "{}", ran.stderr);
    assert_eq!(scratch.read("src/a.lua"), "later save");
}

#[test]
fn the_real_stylua_formats_the_text_and_then_the_rules_run() {
    if !stylua_available() {
        return;
    }

    let scratch = Scratch::new("real");
    scratch.file(
        "stanza.toml",
        "[lua]\nenable = [\"separate-declaration-runs\"]\n",
    );

    // StyLua writes tabs unless the project says otherwise, so the project says spaces.
    scratch.file(
        "stylua.toml",
        "indent_type = \"Spaces\"\nindent_width = 2\n",
    );
    scratch.file(
        "src/a.lua",
        "function f( )\n\n local a   = 1\n local b = 2\n call()\nend\n",
    );

    let path = std::env::var("PATH").expect("a path");

    let output = Command::new(env!("CARGO_BIN_EXE_stanza-lua"))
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
    assert_eq!(scratch.read("src/a.lua"), FORMATTED);

    // The configuration sits in the root, and the file in a directory below it: StyLua searches the parents.
    let second = run_in(scratch.path(), &["format", "--check", "src"]);

    assert_eq!(second.code, 0, "{}", second.stderr);
}

#[test]
fn the_real_stylua_leaves_a_file_of_the_styluaignore_alone() {
    if !stylua_available() {
        return;
    }

    let scratch = Scratch::new("styluaignore");
    scratch.file(
        "stanza.toml",
        "[lua]\nenable = [\"separate-declaration-runs\"]\n",
    );

    scratch.file(
        "stylua.toml",
        "indent_type = \"Spaces\"\nindent_width = 2\n",
    );
    scratch.file(".styluaignore", "generated/\n");

    let text = "local   a=1\nlocal b = 2\ncall()\n";

    scratch.file("generated/a.lua", text);
    scratch.file("src/a.lua", text);

    let path = std::env::var("PATH").expect("a path");

    let output = Command::new(env!("CARGO_BIN_EXE_stanza-lua"))
        .current_dir(scratch.path())
        .env("PATH", path)
        .args(["format", "generated", "src"])
        .output()
        .expect("the binary runs");

    assert_eq!(
        output.status.code(),
        Some(0),
        "{}",
        String::from_utf8_lossy(&output.stderr)
    );

    // StyLua formats `src/a.lua` and skips the ignored file, and the rules write their blank line in both.
    assert_eq!(
        scratch.read("src/a.lua"),
        "local a = 1\nlocal b = 2\n\ncall()\n"
    );
    assert_eq!(
        scratch.read("generated/a.lua"),
        "local   a=1\nlocal b = 2\n\ncall()\n"
    );
}

#[test]
fn the_real_stylua_keeps_block_padding_on_preserve_and_the_rules_remove_it_for_good() {
    if !stylua_available() {
        return;
    }

    let scratch = Scratch::new("preserve");

    // With `Preserve`, StyLua keeps the blank lines at the start and end of a block, so `remove-block-padding` removes them.
    scratch.file(
        "stylua.toml",
        "indent_type = \"Spaces\"\nindent_width = 2\nblock_newline_gaps = \"Preserve\"\n",
    );
    scratch.file(
        "src/a.lua",
        "function f()\n\n  local a = 1\n  call(a)\n\nend\n",
    );

    let path = std::env::var("PATH").expect("a path");

    let output = Command::new(env!("CARGO_BIN_EXE_stanza-lua"))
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
    assert_eq!(
        scratch.read("src/a.lua"),
        "function f()\n  local a = 1\n  call(a)\nend\n"
    );

    // StyLua never writes the removed lines back, so a second run finds the file settled.
    let second = run_in(scratch.path(), &["format", "--check", "src"]);

    assert_eq!(second.code, 0, "{}", second.stderr);
}

#[test]
fn whitespace_output_cannot_replace_a_comment() {
    let scratch = Scratch::new("blank-output");

    install(
        &scratch,
        "stylua",
        "#!/bin/sh\ncat >/dev/null\nprintf ' \\n'\n",
    );
    scratch.file("a.lua", "-- comment\n");
    let ran = format_in(&scratch, &["a.lua"], &[]);

    assert_eq!(ran.code, 2, "{}", ran.stderr);
    assert!(
        ran.stderr.contains("stylua: empty output"),
        "{}",
        ran.stderr
    );
    assert_eq!(scratch.read("a.lua"), "-- comment\n");
}

#[test]
fn a_formatter_can_empty_a_blank_file_and_keeps_its_byte_order_mark() {
    let scratch = Scratch::new("empty-output");

    install(&scratch, "stylua", "#!/bin/sh\ncat >/dev/null\n");
    for (text, expected) in [("", ""), (" \t\n", ""), ("\u{feff}\n", "\u{feff}")] {
        scratch.file("a.lua", text);
        let ran = format_in(&scratch, &["a.lua"], &[]);

        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert_eq!(scratch.read("a.lua"), expected);
    }
}

#[test]
fn the_real_stylua_and_the_rules_leave_ignored_fields_intact() {
    if !stylua_available() {
        return;
    }
    let scratch = Scratch::new("ignored-fields");
    let field = "x = function()\n f()\n\n\n g()\n --#region A\n --#endregion A\nend";
    for (start, end) in [("ignore", ""), ("ignore start", "-- stylua: ignore end\n")] {
        let text = format!("local t = {{\n-- stylua: {start}\n{field},\n{end}y = 1,\n}}\n");
        scratch.file("a.lua", &text);
        let ran = run_in(
            scratch.path(),
            &[
                "format",
                "--formatter",
                "stylua",
                "--enable",
                "remove-empty-regions",
                "a.lua",
            ],
        );
        assert_eq!(ran.code, 0, "{}", ran.stderr);
        let written = scratch.read("a.lua");
        assert!(written.contains(field), "{written}");
    }
}
