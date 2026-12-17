//! Runs the `stanza-lua` binary against `stanza.toml` files and flags: every key, every error and the command line.

mod common;

use common::{MULTI_LINE, PADDING, RUNS, SAMPLE, Scratch, run_in, set};

const IMPORTS: &str = "local a = require('a')\na.run()\n";

fn sample_in(name: &str, config: &str) -> Scratch {
    let scratch = Scratch::new(name);

    scratch.file("a.lua", SAMPLE);

    if !config.is_empty() {
        scratch.file("stanza.toml", config);
    }

    scratch
}

#[test]
fn without_a_file_the_recommended_level_runs() {
    let scratch = sample_in("default", "");
    scratch.file("imports.lua", IMPORTS);
    let ran = run_in(scratch.path(), &["check", "."]);

    assert_eq!(ran.code, 1);
    assert_eq!(ran.rules(), set(&[PADDING, "separate-import-section"]));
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
        ("recommended", set(&[PADDING, "separate-import-section"])),
        (
            "stanza",
            set(&[PADDING, RUNS, MULTI_LINE, "separate-import-section"]),
        ),
    ] {
        let scratch = sample_in(
            &format!("level-{level}"),
            &format!("[lua]\nlevel = \"{level}\"\n"),
        );

        scratch.file("imports.lua", IMPORTS);
        let ran = run_in(scratch.path(), &["check", "."]);

        assert_eq!(ran.rules(), expected, "{level}");
        assert_eq!(ran.code, i32::from(!expected.is_empty()), "{level}");
    }
}

#[test]
fn enable_adds_a_rule_to_the_level_and_disable_removes_one() {
    let scratch = sample_in(
        "enable",
        "[lua]\nlevel = \"minimal\"\nenable = [\"separate-declaration-runs\"]\n",
    );

    assert_eq!(
        run_in(scratch.path(), &["check", "."]).rules(),
        set(&[PADDING, RUNS])
    );

    let scratch = sample_in(
        "disable",
        "[lua]\nlevel = \"stanza\"\ndisable = [\"separate-declaration-runs\"]\n",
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
        "[lua]\nlevel = \"stanza\"\nenable = [\"remove-block-padding\"]\ndisable = [\"remove-block-padding\"]\n",
    );

    assert_eq!(
        run_in(scratch.path(), &["check", "."]).rules(),
        set(&[RUNS, MULTI_LINE])
    );
}

#[test]
fn exclude_skips_the_globs_it_names() {
    let scratch = Scratch::new("exclude");

    scratch.file("src/a.lua", SAMPLE);
    scratch.file("generated/b.lua", SAMPLE);
    scratch.file("src/c.gen.lua", SAMPLE);
    scratch.file(
        "stanza.toml",
        "[lua]\nexclude = [\"generated/**\", \"*.gen.lua\"]\n",
    );

    let ran = run_in(scratch.path(), &["check", "."]);

    assert!(ran.stdout.contains("a.lua"));
    assert!(!ran.stdout.contains("b.lua"));
    assert!(!ran.stdout.contains("c.gen.lua"));
    assert!(ran.stderr.contains("1 files,"), "{}", ran.stderr);
}

#[test]
fn an_exclusion_can_start_at_the_working_directory_or_its_parent() {
    let scratch = Scratch::new("exclude-relative");
    let outside = scratch.file("gen/outside.lua", SAMPLE);

    scratch.file("client/gen/local.lua", SAMPLE);
    scratch.file("client/src/gen/nested.lua", SAMPLE);
    scratch.file("client/stanza.toml", "[lua]\nexclude = ['../gen/**']\n");

    let ran = run_in(
        &scratch.path().join("client"),
        &[
            "check",
            ".",
            outside.to_str().unwrap(),
            "--exclude",
            "./gen/**",
        ],
    );

    assert_eq!(ran.code, 1);
    assert!(ran.stdout.contains("nested.lua"));
    assert!(!ran.stdout.contains("local.lua"));
    assert!(!ran.stdout.contains("outside.lua"));
}

#[test]
fn exclude_applies_to_a_file_named_on_the_command_line() {
    let scratch = sample_in("exclude-named", "[lua]\nexclude = [\"a.lua\"]\n");
    let ran = run_in(scratch.path(), &["check", "a.lua"]);

    assert_eq!(ran.code, 0);
    assert!(ran.stderr.contains("0 files,"), "{}", ran.stderr);
}

#[test]
fn the_formatter_key_takes_its_words() {
    for word in ["auto", "stylua", "none"] {
        let scratch = sample_in(
            &format!("formatter-{word}"),
            &format!("[lua]\nformatter = \"{word}\"\n"),
        );

        // `check` never runs the formatter, so the key is read and checked and nothing more.
        assert_eq!(run_in(scratch.path(), &["check", "."]).code, 1, "{word}");
    }
}

#[test]
fn a_configuration_error_names_the_key_and_ends_the_run_with_2() {
    for (config, message) in [
        ("[lua]\nlevl = \"stanza\"\n", "Unknown key in [lua]: levl."),
        ("[lua]\nlevel = 3\n", "'level' in [lua] must be a string."),
        (
            "[lua]\nlevel = \"loud\"\n",
            "'level' in [lua] must be one of: none, minimal, recommended, stanza.",
        ),
        (
            "[lua]\nenable = \"remove-block-padding\"\n",
            "'enable' in [lua] must be a list of strings.",
        ),
        (
            "[lua]\ndisable = [1]\n",
            "'disable' in [lua] must be a list of strings.",
        ),
        (
            "[lua]\nexclude = true\n",
            "'exclude' in [lua] must be a list of strings.",
        ),
        (
            "[lua]\nformatter = 1\n",
            "'formatter' in [lua] must be a string.",
        ),
        (
            "[lua]\nformatter = \"rustfmt\"\n",
            "'formatter' in [lua] must be one of: auto, stylua, none.",
        ),
        (
            "[lua]\nenable = [\"nope\"]\n",
            "'enable' in [lua] names the unknown rule 'nope'.",
        ),
        (
            "[lua]\ndisable = [\"nope\"]\n",
            "'disable' in [lua] names the unknown rule 'nope'.",
        ),
        (
            "[lua]\nregion-padding = \"loose\"\n",
            "'region-padding' in [lua] must be one of: padded, tight.",
        ),
        (
            "[lua]\nreturn-gaps = \"multiline_or_unrelated\"\n",
            "'return-gaps' in [lua] must be one of: multiline, multiline-or-unrelated, unrelated.",
        ),
        (
            "[lua]\nreturn-gaps = true\n",
            "'return-gaps' in [lua] must be one of: multiline, multiline-or-unrelated, unrelated.",
        ),
        ("lua = 3\n", "[lua] must be a table."),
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
        "[rust]\nlevl = 1\nlevel = \"none\"\n\n[lua]\nlevel = \"stanza\"\n",
    );

    assert_eq!(
        run_in(scratch.path(), &["check", "."]).rules(),
        set(&[PADDING, RUNS, MULTI_LINE])
    );
}

#[test]
fn a_file_that_has_only_another_table_is_passed_over() {
    let scratch = Scratch::new("passed-over");

    scratch.file("stanza.toml", "[lua]\nlevel = \"stanza\"\n");
    scratch.file("nested/stanza.toml", "[rust]\nlevl = 1\n");
    scratch.file("nested/a.lua", SAMPLE);

    let ran = run_in(&scratch.path().join("nested"), &["check", "."]);

    assert_eq!(ran.rules(), set(&[PADDING, RUNS, MULTI_LINE]));
}

#[test]
fn the_nearest_file_upward_wins_and_stanza_toml_beats_the_dotted_name() {
    let scratch = Scratch::new("nearest");

    scratch.file("stanza.toml", "[lua]\nlevel = \"none\"\n");
    scratch.file(
        "a/.stanza.toml",
        "[lua]\nlevel = \"none\"\nenable = [\"separate-declaration-runs\"]\n",
    );
    scratch.file("a/b/stanza.toml", "[lua]\nlevel = \"stanza\"\n");
    scratch.file("a/b/.stanza.toml", "[lua]\nlevel = \"none\"\n");
    scratch.file("a/b/c/x.lua", SAMPLE);

    let deep = run_in(&scratch.path().join("a/b/c"), &["check", "."]);
    assert_eq!(deep.rules(), set(&[PADDING, RUNS, MULTI_LINE]));

    let middle = run_in(&scratch.path().join("a"), &["check", "b"]);
    assert_eq!(middle.rules(), set(&[RUNS]));

    let top = run_in(scratch.path(), &["check", "a"]);
    assert!(top.rules().is_empty());
}

#[test]
fn config_names_the_file_to_read() {
    let scratch = sample_in("named", "[lua]\nlevel = \"none\"\n");
    scratch.file("other/custom.toml", "[lua]\nlevel = \"stanza\"\n");

    let named = run_in(
        scratch.path(),
        &["check", "--config", "other/custom.toml", "."],
    );

    assert_eq!(named.rules(), set(&[PADDING, RUNS, MULTI_LINE]));

    let missing = run_in(scratch.path(), &["check", "--config", "nope.toml", "."]);

    assert_eq!(missing.code, 2);
    assert!(missing.stderr.contains("Cannot read"), "{}", missing.stderr);

    // A named file without the table gives the defaults.
    scratch.file("rust-only.toml", "[rust]\nlevel = \"none\"\n");

    let without = run_in(
        scratch.path(),
        &["check", "--config", "rust-only.toml", "."],
    );

    assert_eq!(without.rules(), set(&[PADDING]));
}

#[test]
fn the_flags_add_to_the_file_and_disable_applies_last() {
    let scratch = sample_in("flags", "[lua]\nlevel = \"none\"\n");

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

    scratch.file("one/a.lua", SAMPLE);
    scratch.file("two/b.lua", SAMPLE);
    scratch.file("stanza.toml", "[lua]\nexclude = [\"one/**\"]\n");

    let ran = run_in(scratch.path(), &["check", "--exclude", "two/**", "."]);

    assert_eq!(ran.code, 0);
    assert!(ran.stderr.contains("0 files,"), "{}", ran.stderr);
}

#[test]
fn the_receiver_flags_select_and_compare_receivers_over_the_key() {
    let groups = "local function f()\n  db:a()\n  db:b()\n  cache:c()\n  cache:d()\nend\n";
    let paths =
        "local function f()\n  item:a()\n  item:b()\n  item.child:a()\n  item.child:b()\nend\n";
    let scratch = Scratch::new("receiver-flags");

    scratch.file("groups.lua", groups);
    scratch.file("paths.lua", paths);
    scratch.file(
        "stanza.toml",
        "[lua]\nlevel = \"none\"\nenable = [\"separate-receiver-groups\"]\nreceiver-roots = [\"other\"]\n",
    );

    for (arguments, code) in [
        (vec!["check", "groups.lua"], 0),
        (
            vec!["check", "groups.lua", "--receiver-roots", "db,cache"],
            1,
        ),
        (vec!["check", "groups.lua", "--receiver-roots=*"], 1),
        (vec!["check", "paths.lua", "--receiver-roots", "item"], 0),
        (
            vec![
                "check",
                "paths.lua",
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
    scratch.file("test.lua", "audit()\nreturn result\n");
    scratch.file("stanza.toml", "[lua]\nlevel = \"none\"\nenable = [\"separate-jump-statements\"]\nreturn-gaps = \"unrelated\"\n");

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
            vec!["format", "--formatter", "rustfmt", "."],
            "--formatter 'rustfmt' must be one of: auto, stylua, none.",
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

    assert_eq!(lines.len(), stanza_lua::ALL_RULES.len());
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
    let scratch = sample_in("fix", "[lua]\nlevel = \"stanza\"\n");
    let ran = run_in(scratch.path(), &["fix", "."]);

    assert_eq!(ran.code, 0);

    assert_eq!(
        scratch.read("a.lua"),
        "function main()\n  local a = 1\n  local b = 2\n\n  call()\n\n  while ready() do\n    tick()\n  end\n\n  done()\nend\n"
    );
}

#[test]
fn the_exclude_flag_splits_at_commas() {
    let scratch = Scratch::new("exclude-commas");

    scratch.file("one/a.lua", SAMPLE);
    scratch.file("two/b.lua", SAMPLE);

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

    scratch.file("a.lua", SAMPLE);

    for command in ["check", "fix"] {
        let ran = run_in(scratch.path(), &[command, "a.lua", "nowhere.lua"]);

        assert_eq!(ran.code, 2, "{command}");
        assert!(
            ran.stderr
                .contains("nowhere.lua: no such file or directory"),
            "{}",
            ran.stderr
        );
        assert_eq!(scratch.read("a.lua"), SAMPLE, "{command} fixed a file");
        assert!(ran.stdout.is_empty(), "{}", ran.stdout);
    }
}

#[test]
fn fix_keeps_the_crlf_endings_of_a_file() {
    let scratch = Scratch::new("crlf-fix");
    let crlf = SAMPLE.replace('\n', "\r\n");

    scratch.file("a.lua", &crlf);

    let ran = run_in(scratch.path(), &["fix", "a.lua"]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);

    let fixed = scratch.read("a.lua");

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

        scratch.file("a.lua", SAMPLE);
        let hidden = scratch.file("b.lua", SAMPLE);

        deny(&hidden);

        if !refused(&hidden) {
            return;
        }

        let ran = run_in(scratch.path(), &["fix", "a.lua", "b.lua"]);

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(ran.stderr.contains("b.lua: error:"), "{}", ran.stderr);
        assert!(ran.stderr.contains("ermission denied"), "{}", ran.stderr);
        assert_ne!(scratch.read("a.lua"), SAMPLE);
    }

    #[test]
    fn a_named_file_that_is_not_utf8_fails_alone() {
        let scratch = Scratch::new("not-utf8");

        scratch.file("a.lua", SAMPLE);
        std::fs::write(scratch.path().join("b.lua"), [0xff, 0xfe, 0x41]).expect("a file");

        let ran = run_in(scratch.path(), &["fix", "a.lua", "b.lua"]);

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(ran.stderr.contains("b.lua: error:"), "{}", ran.stderr);
        assert_ne!(scratch.read("a.lua"), SAMPLE);
    }

    #[test]
    fn a_directory_the_walk_cannot_open_is_a_failure_and_the_other_files_are_fixed() {
        let scratch = Scratch::new("unreadable-walk");

        scratch.file("a.lua", SAMPLE);
        let hidden = scratch.file("locked/b.lua", SAMPLE);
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
        assert_ne!(scratch.read("a.lua"), SAMPLE);
    }

    #[test]
    fn a_file_under_an_unreadable_directory_is_reported_with_its_real_error() {
        let scratch = Scratch::new("unreadable-directory");

        let hidden = scratch.file("locked/x.lua", SAMPLE);
        let directory = hidden.parent().expect("a parent").to_path_buf();

        deny(&directory);

        let ran = run_in(scratch.path(), &["check", "locked/x.lua"]);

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
    fn exclusions_follow_a_link_before_a_parent_step_for_files_and_directories() {
        let scratch = Scratch::new("link-parent");
        scratch.file("generated/sub/keep.txt", "");
        std::os::unix::fs::symlink("generated/sub", scratch.path().join("alias")).unwrap();

        for path in ["alias/../data.lua", "alias/.."] {
            for config in [false, true] {
                let mut args = vec!["fix", path];
                let table = if config {
                    "[lua]\nexclude = [\"generated/**\"]\n"
                } else {
                    args.extend(["--exclude", "generated/**"]);
                    "[lua]\n"
                };

                scratch.file("stanza.toml", table);
                scratch.file("generated/data.lua", SAMPLE);
                let ran = run_in(scratch.path(), &args);

                assert_eq!(ran.code, 0, "{}", ran.stderr);
                assert!(ran.stderr.contains("0 files,"), "{}", ran.stderr);
                assert_eq!(scratch.read("generated/data.lua"), SAMPLE);
            }
        }

        scratch.file("stanza.toml", "[lua]\n");
        let ran = run_in(scratch.path(), &["fix", "alias/../data.lua"]);
        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert_ne!(scratch.read("generated/data.lua"), SAMPLE);
    }

    #[test]
    fn a_link_to_a_directory_is_not_walked_so_a_loop_lists_each_file_once() {
        let scratch = Scratch::new("link-loop");

        scratch.file("src/a.lua", SAMPLE);
        std::os::unix::fs::symlink(".", scratch.path().join("src/loop")).expect("a link");

        let checked = run_in(scratch.path(), &["check", "src"]);

        assert_eq!(checked.code, 1, "{}", checked.stderr);
        assert!(checked.stdout.contains("src/a.lua:"), "{}", checked.stdout);
        assert!(!checked.stdout.contains("loop"), "{}", checked.stdout);

        let fixed = run_in(scratch.path(), &["fix", "src"]);

        assert_ne!(fixed.code, 2, "{}", fixed.stderr);
        assert!(fixed.stderr.contains("1 files,"), "{}", fixed.stderr);
        assert_ne!(scratch.read("src/a.lua"), SAMPLE);
    }

    #[test]
    fn a_named_link_that_loops_ends_the_command_before_any_file_as_a_missing_path() {
        let scratch = Scratch::new("link-self-loop");

        scratch.file("a.lua", SAMPLE);
        std::os::unix::fs::symlink("again.lua", scratch.path().join("again.lua")).expect("a link");

        let ran = run_in(scratch.path(), &["fix", "a.lua", "again.lua"]);

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(
            ran.stderr.contains("again.lua: no such file or directory"),
            "{}",
            ran.stderr
        );
        assert_eq!(scratch.read("a.lua"), SAMPLE);
    }

    #[test]
    fn a_named_link_into_a_directory_that_cannot_be_opened_fails_alone_like_a_plain_path() {
        use std::os::unix::fs::PermissionsExt;

        let scratch = Scratch::new("link-locked");

        scratch.file("a.lua", SAMPLE);
        let hidden = scratch.file("locked/x.lua", SAMPLE);
        let directory = hidden.parent().expect("a parent").to_path_buf();

        std::os::unix::fs::symlink("locked/x.lua", scratch.path().join("lnk.lua")).expect("a link");
        std::fs::set_permissions(&directory, std::fs::Permissions::from_mode(0o000))
            .expect("chmod");

        let denied = std::fs::metadata(&hidden).is_err();
        let ran = run_in(scratch.path(), &["fix", "a.lua", "lnk.lua"]);

        std::fs::set_permissions(&directory, std::fs::Permissions::from_mode(0o755))
            .expect("chmod");

        if !denied {
            return;
        }

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(ran.stderr.contains("lnk.lua: error:"), "{}", ran.stderr);
        assert!(!ran.stderr.contains("no such file"), "{}", ran.stderr);
        assert_ne!(scratch.read("a.lua"), SAMPLE);
    }

    #[test]
    fn a_path_through_a_file_is_a_missing_path_before_any_file_is_handled() {
        let scratch = Scratch::new("through-a-file");

        scratch.file("a.lua", SAMPLE);
        scratch.file("b.lua", SAMPLE);

        let ran = run_in(scratch.path(), &["fix", "b.lua", "a.lua/x.lua"]);

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(
            ran.stderr
                .contains("a.lua/x.lua: no such file or directory"),
            "{}",
            ran.stderr
        );
        assert_eq!(scratch.read("b.lua"), SAMPLE);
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
            concat!("stanza-lua ", env!("CARGO_PKG_VERSION"))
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
