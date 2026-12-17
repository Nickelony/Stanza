//! Runs the `stanza-rs` binary against `stanza.toml` files and flags: every key, every error and the command line.

mod common;

use common::{MULTI_LINE, PADDING, RUNS, SAMPLE, Scratch, run_in, set};

fn sample_in(name: &str, config: &str) -> Scratch {
    let scratch = Scratch::new(name);

    scratch.file("a.rs", SAMPLE);

    if !config.is_empty() {
        scratch.file("stanza.toml", config);
    }

    scratch
}

#[test]
fn without_a_file_the_recommended_level_runs() {
    let scratch = sample_in("default", "");
    let ran = run_in(scratch.path(), &["check", "."]);

    assert_eq!(ran.code, 1);
    assert_eq!(ran.rules(), set(&[PADDING]));
}

#[test]
fn without_a_path_the_working_directory_is_read() {
    let scratch = sample_in("no-path", "");

    assert_eq!(run_in(scratch.path(), &["check"]).code, 1);
}

#[test]
fn the_level_picks_the_rules() {
    for (level, expected) in [
        ("none", set(&[])),
        ("minimal", set(&[PADDING])),
        ("recommended", set(&[PADDING])),
        ("stanza", set(&[PADDING, RUNS, MULTI_LINE])),
    ] {
        let scratch = sample_in(
            &format!("level-{level}"),
            &format!("[rust]\nlevel = \"{level}\"\n"),
        );

        let ran = run_in(scratch.path(), &["check", "."]);

        assert_eq!(ran.rules(), expected, "{level}");
        assert_eq!(ran.code, i32::from(!expected.is_empty()), "{level}");
    }
}

#[test]
fn enable_adds_a_rule_to_the_level_and_disable_removes_one() {
    let scratch = sample_in(
        "enable",
        "[rust]\nlevel = \"minimal\"\nenable = [\"separate-declaration-runs\"]\n",
    );

    assert_eq!(
        run_in(scratch.path(), &["check", "."]).rules(),
        set(&[PADDING, RUNS])
    );

    let scratch = sample_in(
        "disable",
        "[rust]\nlevel = \"stanza\"\ndisable = [\"separate-declaration-runs\"]\n",
    );

    assert_eq!(
        run_in(scratch.path(), &["check", "."]).rules(),
        set(&[PADDING, MULTI_LINE])
    );
}

#[test]
fn disable_applies_last() {
    let scratch = sample_in(
        "disable-last",
        "[rust]\nlevel = \"stanza\"\nenable = [\"remove-block-padding\"]\ndisable = [\"remove-block-padding\"]\n",
    );

    assert_eq!(
        run_in(scratch.path(), &["check", "."]).rules(),
        set(&[RUNS, MULTI_LINE])
    );
}

#[test]
fn exclude_skips_the_globs_it_names() {
    let scratch = Scratch::new("exclude");

    scratch.file("src/a.rs", SAMPLE);
    scratch.file("generated/b.rs", SAMPLE);
    scratch.file("src/c.gen.rs", SAMPLE);
    scratch.file(
        "stanza.toml",
        "[rust]\nexclude = [\"generated/**\", \"*.gen.rs\"]\n",
    );

    let ran = run_in(scratch.path(), &["check", "."]);

    assert!(ran.stdout.contains("a.rs"));
    assert!(!ran.stdout.contains("b.rs"));
    assert!(!ran.stdout.contains("c.gen.rs"));
    assert!(ran.stderr.contains("1 files,"), "{}", ran.stderr);
}

#[cfg(unix)]
#[test]
fn an_absolute_exclusion_follows_the_project_link() {
    let scratch = Scratch::new("exclude-link");
    let project = scratch.path().join("project");
    let link = scratch.path().join("linked");

    scratch.file("project/gen/a.rs", SAMPLE);
    scratch.file("project/src/gen/b.rs", SAMPLE);
    std::os::unix::fs::symlink(project, &link).unwrap();

    for suffix in ["gen", "gen/**/*.rs", "g?n/*.rs"] {
        let pattern = link.join(suffix);
        let ran = run_in(
            &link,
            &["check", ".", "--exclude", pattern.to_str().unwrap()],
        );

        assert_eq!(ran.code, 1);
        assert!(!ran.stdout.contains("a.rs"));
        assert!(ran.stdout.contains("b.rs"));
    }
}

#[cfg(unix)]
#[test]
fn an_excluded_directory_argument_is_skipped_but_a_named_link_uses_its_target() {
    let scratch = Scratch::new("exclude-directory");
    let target = scratch.file("gen/target.rs", SAMPLE);

    scratch.file("src/sub/ordinary.rs", SAMPLE);
    scratch.file("stanza.toml", "[rust]\nexclude = ['src/**']\n");
    std::os::unix::fs::symlink(target, scratch.path().join("src/link.rs")).unwrap();

    for argument in ["src", "./src", "src/sub/.."] {
        assert_eq!(run_in(scratch.path(), &["fix", argument]).code, 0);
        assert_eq!(scratch.read("gen/target.rs"), SAMPLE, "{argument}");
    }

    assert_eq!(run_in(scratch.path(), &["check", "src/link.rs"]).code, 1);
}

#[test]
fn exclude_applies_to_a_file_named_on_the_command_line() {
    let scratch = sample_in("exclude-named", "[rust]\nexclude = [\"a.rs\"]\n");
    let ran = run_in(scratch.path(), &["check", "a.rs"]);

    assert_eq!(ran.code, 0);
    assert!(ran.stderr.contains("0 files,"), "{}", ran.stderr);
}

#[test]
fn the_formatter_key_takes_its_words() {
    for word in ["auto", "rustfmt", "none"] {
        let scratch = sample_in(
            &format!("formatter-{word}"),
            &format!("[rust]\nformatter = \"{word}\"\n"),
        );

        // `check` never runs the formatter, so the key is read and checked and nothing more.
        assert_eq!(run_in(scratch.path(), &["check", "."]).code, 1, "{word}");
    }
}

#[test]
fn a_configuration_error_names_the_key_and_ends_the_run_with_2() {
    for (config, message) in [
        (
            "[rust]\nlevl = \"stanza\"\n",
            "Unknown key in [rust]: levl.",
        ),
        ("[rust]\nlevel = 3\n", "'level' in [rust] must be a string."),
        (
            "[rust]\nlevel = \"loud\"\n",
            "'level' in [rust] must be one of: none, minimal, recommended, stanza.",
        ),
        (
            "[rust]\nenable = \"remove-block-padding\"\n",
            "'enable' in [rust] must be a list of strings.",
        ),
        (
            "[rust]\ndisable = [1]\n",
            "'disable' in [rust] must be a list of strings.",
        ),
        (
            "[rust]\nexclude = true\n",
            "'exclude' in [rust] must be a list of strings.",
        ),
        (
            "[rust]\nformatter = 1\n",
            "'formatter' in [rust] must be a string.",
        ),
        (
            "[rust]\nformatter = \"stylua\"\n",
            "'formatter' in [rust] must be one of: auto, rustfmt, none.",
        ),
        (
            "[rust]\nenable = [\"nope\"]\n",
            "'enable' in [rust] names the unknown rule 'nope'.",
        ),
        (
            "[rust]\ndisable = [\"nope\"]\n",
            "'disable' in [rust] names the unknown rule 'nope'.",
        ),
        (
            "[rust]\nregion-padding = \"loose\"\n",
            "'region-padding' in [rust] must be one of: padded, tight.",
        ),
        (
            "[rust]\nreturn-gaps = \"multiline_or_unrelated\"\n",
            "'return-gaps' in [rust] must be one of: multiline, multiline-or-unrelated, unrelated.",
        ),
        (
            "[rust]\nreturn-gaps = true\n",
            "'return-gaps' in [rust] must be one of: multiline, multiline-or-unrelated, unrelated.",
        ),
        ("rust = 3\n", "[rust] must be a table."),
    ] {
        let scratch = sample_in("error", config);
        let ran = run_in(scratch.path(), &["check", "."]);

        assert_eq!(ran.code, 2, "{config}");
        assert!(ran.stderr.contains(message), "{config}: {}", ran.stderr);
        assert!(ran.stdout.is_empty(), "{config}: no file is handled");
    }
}

#[test]
fn a_file_that_is_not_toml_is_an_error() {
    let scratch = sample_in("syntax", "[rust\n");
    let ran = run_in(scratch.path(), &["check", "."]);

    assert_eq!(ran.code, 2);
    assert!(ran.stderr.contains("Cannot read"), "{}", ran.stderr);
}

#[test]
fn the_other_tables_of_the_file_are_ignored() {
    let scratch = sample_in(
        "other-tables",
        "[lua]\nlevl = 1\nlevel = \"none\"\n\n[rust]\nlevel = \"stanza\"\n",
    );

    assert_eq!(
        run_in(scratch.path(), &["check", "."]).rules(),
        set(&[PADDING, RUNS, MULTI_LINE])
    );
}

#[test]
fn a_file_that_has_only_another_table_is_passed_over() {
    let scratch = Scratch::new("passed-over");

    scratch.file("stanza.toml", "[rust]\nlevel = \"stanza\"\n");
    scratch.file("nested/stanza.toml", "[lua]\nlevl = 1\n");
    scratch.file("nested/a.rs", SAMPLE);

    let ran = run_in(&scratch.path().join("nested"), &["check", "."]);

    assert_eq!(ran.rules(), set(&[PADDING, RUNS, MULTI_LINE]));
}

#[test]
fn the_nearest_file_upward_wins_and_stanza_toml_beats_the_dotted_name() {
    let scratch = Scratch::new("nearest");

    scratch.file("stanza.toml", "[rust]\nlevel = \"none\"\n");
    scratch.file(
        "a/.stanza.toml",
        "[rust]\nlevel = \"none\"\nenable = [\"separate-declaration-runs\"]\n",
    );
    scratch.file("a/b/stanza.toml", "[rust]\nlevel = \"stanza\"\n");
    scratch.file("a/b/.stanza.toml", "[rust]\nlevel = \"none\"\n");
    scratch.file("a/b/c/x.rs", SAMPLE);

    let deep = run_in(&scratch.path().join("a/b/c"), &["check", "."]);
    assert_eq!(deep.rules(), set(&[PADDING, RUNS, MULTI_LINE]));

    let middle = run_in(&scratch.path().join("a"), &["check", "b"]);
    assert_eq!(middle.rules(), set(&[RUNS]));

    let top = run_in(scratch.path(), &["check", "a"]);
    assert!(top.rules().is_empty());
}

#[test]
fn config_names_the_file_to_read() {
    let scratch = sample_in("named", "[rust]\nlevel = \"none\"\n");
    scratch.file("other/custom.toml", "[rust]\nlevel = \"stanza\"\n");

    let named = run_in(
        scratch.path(),
        &["check", "--config", "other/custom.toml", "."],
    );

    assert_eq!(named.rules(), set(&[PADDING, RUNS, MULTI_LINE]));

    let missing = run_in(scratch.path(), &["check", "--config", "nope.toml", "."]);

    assert_eq!(missing.code, 2);
    assert!(missing.stderr.contains("Cannot read"), "{}", missing.stderr);

    // A named file without the table gives the defaults.
    scratch.file("lua-only.toml", "[lua]\nlevel = \"none\"\n");

    let without = run_in(scratch.path(), &["check", "--config", "lua-only.toml", "."]);

    assert_eq!(without.rules(), set(&[PADDING]));
}

#[test]
fn the_flags_add_to_the_file_and_disable_applies_last() {
    let scratch = sample_in("flags", "[rust]\nlevel = \"none\"\n");

    let level = run_in(scratch.path(), &["check", "--level", "minimal", "."]);
    assert_eq!(level.rules(), set(&[PADDING]));

    let enable = run_in(
        scratch.path(),
        &[
            "check",
            "--enable",
            "separate-multi-line-constructs,remove-block-padding",
            ".",
        ],
    );

    assert_eq!(enable.rules(), set(&[PADDING, MULTI_LINE]));

    let both = run_in(
        scratch.path(),
        &[
            "check",
            "--level=stanza",
            "--enable",
            "remove-block-padding",
            "--disable",
            "remove-block-padding",
            "--disable",
            "separate-declaration-runs",
            ".",
        ],
    );

    assert_eq!(both.rules(), set(&[MULTI_LINE]));
}

#[test]
fn the_exclude_flag_adds_to_the_key() {
    let scratch = Scratch::new("exclude-flag");

    scratch.file("one/a.rs", SAMPLE);
    scratch.file("two/b.rs", SAMPLE);
    scratch.file("stanza.toml", "[rust]\nexclude = [\"one/**\"]\n");

    let ran = run_in(scratch.path(), &["check", "--exclude", "two/**", "."]);

    assert_eq!(ran.code, 0);
    assert!(ran.stderr.contains("0 files,"), "{}", ran.stderr);
}

#[test]
fn the_receiver_flags_select_and_compare_receivers_over_the_key() {
    let groups = "fn f() {\n    db.a();\n    db.b();\n    cache.c();\n    cache.d();\n}\n";
    let paths =
        "fn f() {\n    item.a();\n    item.b();\n    item.child.a();\n    item.child.b();\n}\n";
    let scratch = Scratch::new("receiver-flags");

    scratch.file("groups.rs", groups);
    scratch.file("paths.rs", paths);
    scratch.file(
        "stanza.toml",
        "[rust]\nlevel = \"none\"\nenable = [\"separate-receiver-groups\"]\nreceiver-roots = [\"other\"]\n",
    );

    for (arguments, code) in [
        (vec!["check", "groups.rs"], 0),
        (
            vec!["check", "groups.rs", "--receiver-roots", "db,cache"],
            1,
        ),
        (vec!["check", "groups.rs", "--receiver-roots=*"], 1),
        (vec!["check", "paths.rs", "--receiver-roots", "item"], 0),
        (
            vec![
                "check",
                "paths.rs",
                "--receiver-roots",
                "item",
                "--receiver-comparison",
                "path",
            ],
            1,
        ),
    ] {
        let ran = run_in(scratch.path(), &arguments);

        assert_eq!(ran.code, code, "{arguments:?}: {}", ran.stdout);
    }
}

#[test]
fn the_return_flag_overrides_the_key_without_enabling_the_rule() {
    let scratch = Scratch::new("return-gaps");
    scratch.file("test.rs", "fn f() {\n    audit();\n    return result;\n}\n");
    scratch.file("stanza.toml", "[rust]\nlevel = \"none\"\nenable = [\"separate-jump-statements\"]\nreturn-gaps = \"unrelated\"\n");

    for (args, code) in [
        (vec!["check"], 1),
        (vec!["check", "--return-gaps", "multiline"], 0),
        (vec!["check", "--return-gaps=multiline-or-unrelated"], 1),
        (
            vec![
                "check",
                "--return-gaps=unrelated",
                "--disable",
                "separate-jump-statements",
            ],
            0,
        ),
        (vec!["check", "--level=stanza"], 0),
    ] {
        let ran = run_in(scratch.path(), &args);
        assert_eq!(ran.code, code, "{args:?}: {}", ran.stderr);
    }
}

#[test]
fn a_flag_with_an_unknown_word_is_an_error() {
    let scratch = sample_in("flag-errors", "");

    for (arguments, message) in [
        (
            vec!["check", "--level", "loud", "."],
            "--level 'loud' must be one of: none, minimal, recommended, stanza.",
        ),
        (
            vec!["check", "--enable", "nope", "."],
            "--enable names the unknown rule 'nope'.",
        ),
        (
            vec!["check", "--disable", "nope", "."],
            "--disable names the unknown rule 'nope'.",
        ),
        (
            vec!["format", "--formatter", "stylua", "."],
            "--formatter 'stylua' must be one of: auto, rustfmt, none.",
        ),
        (vec!["check", "--nope", "."], "unknown option --nope"),
        (
            vec!["check", "--receiver-roots", "a.b", "."],
            "--receiver-roots 'a.b' must be names parted by commas, or *.",
        ),
        (
            vec!["check", "--receiver-comparison", "full", "."],
            "--receiver-comparison 'full' must be one of: root, path.",
        ),
        (
            vec!["check", "--region-padding", "loose", "."],
            "--region-padding 'loose' must be one of: padded, tight.",
        ),
        (
            vec!["check", "--return-gaps", "loose"],
            "--return-gaps 'loose' must be one of: multiline, multiline-or-unrelated, unrelated.",
        ),
        (vec!["check", "--level"], "--level needs a value"),
        (vec!["fix", "--check", "."], "unknown option --check"),
        (vec!["lint"], "usage:"),
    ] {
        let ran = run_in(scratch.path(), &arguments);

        assert_eq!(ran.code, 2, "{arguments:?}");
        assert!(
            ran.stderr.contains(message),
            "{arguments:?}: {}",
            ran.stderr
        );
    }
}

#[test]
fn rules_lists_each_rule_with_its_level() {
    let scratch = Scratch::new("rules");
    let ran = run_in(scratch.path(), &["rules"]);

    assert_eq!(ran.code, 0);

    let lines: Vec<&str> = ran.stdout.lines().collect();

    assert_eq!(lines.len(), stanza_rust::ALL_RULES.len());
    assert!(
        lines
            .iter()
            .any(|line| line.starts_with("minimal ") && line.contains(PADDING))
    );
    assert!(
        lines
            .iter()
            .any(|line| line.starts_with("stanza ") && line.contains(RUNS))
    );
    assert!(
        lines
            .iter()
            .any(|line| line.starts_with("stanza ") && line.contains(MULTI_LINE))
    );
}

#[test]
fn fix_reads_the_configuration_too() {
    let scratch = sample_in("fix", "[rust]\nlevel = \"stanza\"\n");
    let ran = run_in(scratch.path(), &["fix", "."]);

    assert_eq!(ran.code, 0);

    assert_eq!(
        scratch.read("a.rs"),
        "fn main() {\n    let a = 1;\n    let b = 2;\n\n    call();\n\n    loop {\n        tick();\n    }\n\n    done();\n}\n"
    );
}

#[test]
fn the_exclude_flag_splits_at_commas() {
    let scratch = Scratch::new("exclude-commas");

    scratch.file("one/a.rs", SAMPLE);
    scratch.file("two/b.rs", SAMPLE);

    let ran = run_in(
        scratch.path(),
        &["check", "--exclude", "one/**,two/**", "."],
    );

    assert_eq!(ran.code, 0, "{}", ran.stdout);
    assert!(ran.stderr.contains("0 files,"), "{}", ran.stderr);
}

#[test]
fn a_missing_path_ends_the_run_before_any_file_is_fixed() {
    let scratch = Scratch::new("missing-path");

    scratch.file("a.rs", SAMPLE);

    for command in ["check", "fix"] {
        let ran = run_in(scratch.path(), &[command, "a.rs", "nowhere.rs"]);

        assert_eq!(ran.code, 2, "{command}");
        assert!(
            ran.stderr.contains("nowhere.rs: no such file or directory"),
            "{}",
            ran.stderr
        );
        assert_eq!(scratch.read("a.rs"), SAMPLE, "{command} fixed a file");
        assert!(ran.stdout.is_empty(), "{}", ran.stdout);
    }
}

#[test]
fn fix_keeps_the_crlf_endings_of_a_file() {
    let scratch = Scratch::new("crlf-fix");
    let crlf = SAMPLE.replace('\n', "\r\n");

    scratch.file("a.rs", &crlf);

    let ran = run_in(scratch.path(), &["fix", "a.rs"]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);

    let fixed = scratch.read("a.rs");

    assert!(fixed.contains("\r\n"));
    assert!(!fixed.replace("\r\n", "").contains('\n'), "{fixed:?}");
}

#[cfg(unix)]
mod unreadable {
    use std::os::unix::fs::PermissionsExt;

    use super::*;

    // A process that may read anything, such as root, cannot be refused, so such a run proves nothing.
    fn refused(path: &std::path::Path) -> bool {
        std::fs::File::open(path).is_err()
    }

    fn deny(path: &std::path::Path) {
        std::fs::set_permissions(path, std::fs::Permissions::from_mode(0o000)).expect("chmod");
    }

    #[test]
    fn an_unreadable_named_file_is_a_failure_of_its_own_and_the_other_files_are_fixed() {
        let scratch = Scratch::new("unreadable-file");

        scratch.file("a.rs", SAMPLE);
        let hidden = scratch.file("b.rs", SAMPLE);

        deny(&hidden);

        if !refused(&hidden) {
            return;
        }

        let ran = run_in(scratch.path(), &["fix", "a.rs", "b.rs"]);

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(ran.stderr.contains("b.rs: error:"), "{}", ran.stderr);
        assert!(ran.stderr.contains("ermission denied"), "{}", ran.stderr);
        assert_ne!(scratch.read("a.rs"), SAMPLE);
    }

    #[test]
    fn a_named_file_that_is_not_utf8_fails_alone() {
        let scratch = Scratch::new("not-utf8");

        scratch.file("a.rs", SAMPLE);
        std::fs::write(scratch.path().join("b.rs"), [0xff, 0xfe, 0x41]).expect("a file");

        let ran = run_in(scratch.path(), &["fix", "a.rs", "b.rs"]);

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(ran.stderr.contains("b.rs: error:"), "{}", ran.stderr);
        assert_ne!(scratch.read("a.rs"), SAMPLE);
    }

    #[test]
    fn a_directory_the_walk_cannot_open_is_a_failure_and_the_other_files_are_fixed() {
        let scratch = Scratch::new("unreadable-walk");

        scratch.file("a.rs", SAMPLE);
        let hidden = scratch.file("locked/b.rs", SAMPLE);
        let directory = hidden.parent().expect("a parent").to_path_buf();

        deny(&directory);

        let denied = std::fs::read_dir(&directory).is_err();
        let ran = run_in(scratch.path(), &["fix", "."]);

        std::fs::set_permissions(&directory, std::fs::Permissions::from_mode(0o755))
            .expect("chmod");

        if !denied {
            return;
        }

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(ran.stderr.contains("locked: error:"), "{}", ran.stderr);
        assert_ne!(scratch.read("a.rs"), SAMPLE);
    }

    #[test]
    fn a_file_under_an_unreadable_directory_is_reported_with_its_real_error() {
        let scratch = Scratch::new("unreadable-directory");

        let hidden = scratch.file("locked/x.rs", SAMPLE);
        let directory = hidden.parent().expect("a parent").to_path_buf();

        deny(&directory);

        let ran = run_in(scratch.path(), &["check", "locked/x.rs"]);

        std::fs::set_permissions(&directory, std::fs::Permissions::from_mode(0o755))
            .expect("chmod");

        if ran.code == 1 {
            return;
        }

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(ran.stderr.contains("ermission denied"), "{}", ran.stderr);
        assert!(!ran.stderr.contains("no such file"), "{}", ran.stderr);
    }
}

#[cfg(unix)]
mod links {
    use super::*;

    #[test]
    fn a_link_to_a_directory_is_not_walked_so_a_loop_lists_each_file_once() {
        let scratch = Scratch::new("link-loop");

        scratch.file("src/a.rs", SAMPLE);
        std::os::unix::fs::symlink(".", scratch.path().join("src/loop")).expect("a link");

        let checked = run_in(scratch.path(), &["check", "src"]);

        assert_eq!(checked.code, 1, "{}", checked.stderr);
        assert!(checked.stdout.contains("src/a.rs:"), "{}", checked.stdout);
        assert!(!checked.stdout.contains("loop"), "{}", checked.stdout);

        let fixed = run_in(scratch.path(), &["fix", "src"]);

        assert_ne!(fixed.code, 2, "{}", fixed.stderr);
        assert!(fixed.stderr.contains("1 files,"), "{}", fixed.stderr);
        assert_ne!(scratch.read("src/a.rs"), SAMPLE);
    }

    #[test]
    fn a_named_link_that_loops_ends_the_command_before_any_file_as_a_missing_path() {
        let scratch = Scratch::new("link-self-loop");

        scratch.file("a.rs", SAMPLE);
        std::os::unix::fs::symlink("again.rs", scratch.path().join("again.rs")).expect("a link");

        let ran = run_in(scratch.path(), &["fix", "a.rs", "again.rs"]);

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(
            ran.stderr.contains("again.rs: no such file or directory"),
            "{}",
            ran.stderr
        );
        assert_eq!(scratch.read("a.rs"), SAMPLE);
    }

    #[test]
    fn a_named_link_into_a_directory_that_cannot_be_opened_fails_alone_like_a_plain_path() {
        use std::os::unix::fs::PermissionsExt;

        let scratch = Scratch::new("link-locked");

        scratch.file("a.rs", SAMPLE);
        let hidden = scratch.file("locked/x.rs", SAMPLE);
        let directory = hidden.parent().expect("a parent").to_path_buf();

        std::os::unix::fs::symlink("locked/x.rs", scratch.path().join("lnk.rs")).expect("a link");
        std::fs::set_permissions(&directory, std::fs::Permissions::from_mode(0o000))
            .expect("chmod");

        let denied = std::fs::metadata(&hidden).is_err();
        let ran = run_in(scratch.path(), &["fix", "a.rs", "lnk.rs"]);

        std::fs::set_permissions(&directory, std::fs::Permissions::from_mode(0o755))
            .expect("chmod");

        if !denied {
            return;
        }

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(ran.stderr.contains("lnk.rs: error:"), "{}", ran.stderr);
        assert!(!ran.stderr.contains("no such file"), "{}", ran.stderr);
        assert_ne!(scratch.read("a.rs"), SAMPLE);
    }

    #[test]
    fn a_path_through_a_file_is_a_missing_path_before_any_file_is_handled() {
        let scratch = Scratch::new("through-a-file");

        scratch.file("a.rs", SAMPLE);
        scratch.file("b.rs", SAMPLE);

        let ran = run_in(scratch.path(), &["fix", "b.rs", "a.rs/x.rs"]);

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(
            ran.stderr.contains("a.rs/x.rs: no such file or directory"),
            "{}",
            ran.stderr
        );
        assert_eq!(scratch.read("b.rs"), SAMPLE);
    }
}

#[test]
fn the_version_flag_prints_the_version_of_the_package() {
    let scratch = Scratch::new("version");

    for flag in ["--version", "-V"] {
        let ran = run_in(scratch.path(), &[flag]);

        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert_eq!(
            ran.stdout.trim_end(),
            concat!("stanza-rs ", env!("CARGO_PKG_VERSION"))
        );
    }
}

#[test]
fn the_help_flag_prints_the_usage_before_or_after_a_command() {
    let scratch = Scratch::new("help");

    for arguments in [
        &["--help"][..],
        &["-h"],
        &["check", "--help"],
        &["format", "src", "-h"],
    ] {
        let ran = run_in(scratch.path(), arguments);

        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert!(ran.stdout.starts_with("usage:"), "{}", ran.stdout);
    }

    // After `--`, the word is a path.
    assert_eq!(run_in(scratch.path(), &["check", "--", "--help"]).code, 2);
}
