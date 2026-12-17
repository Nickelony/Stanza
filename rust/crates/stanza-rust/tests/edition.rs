mod common;

use common::{Scratch, run_in};

const PADDED: &str = "fn f() {}\n\n\nfn g() {}\n";

#[test]
fn a_skipped_declaration_uses_the_package_edition_even_in_an_unlisted_parent() {
    for name in ["gen", "r#gen", "ordinary"] {
        let scratch = Scratch::new("edition-skip");
        scratch.file(
            "Cargo.toml",
            "[workspace]\nmembers = [\"pkg\"]\n[workspace.package]\nedition = \"2021\"\n",
        );
        scratch.file("pkg/src/lib.rs", "mod api;\n");
        let package = scratch.path().join("pkg");

        for edition in ["edition = \"2021\"", "edition.workspace = true"] {
            scratch.file(
                "pkg/Cargo.toml",
                &format!("[package]\nname = \"pkg\"\n{edition}\n"),
            );
            scratch.file(
                "pkg/src/api/mod.rs",
                &format!("#[rustfmt::skip]\nmod {name};\n"),
            );
            let child = format!("src/api/{}.rs", name.trim_start_matches("r#"));
            let file = format!("pkg/{child}");
            scratch.file(&file, PADDED);

            for paths in [&["src/lib.rs", child.as_str()][..], &["src"][..]] {
                for command in ["check", "fix", "format", "format --reset --formatter none"] {
                    let mut args: Vec<_> = command.split_whitespace().collect();
                    args.extend_from_slice(paths);
                    let ran = run_in(&package, &args);

                    assert_eq!(ran.code, 0, "{name} {args:?}: {}", ran.stderr);
                    assert!(ran.stderr.contains(".rs: skipped,"), "{}", ran.stderr);
                    assert_eq!(scratch.read(&file), PADDED);
                }
            }

            scratch.file("pkg/src/api/mod.rs", &format!("mod {name};\n"));
            let ran = run_in(&package, &["fix", "src"]);
            assert_eq!(ran.code, 0, "{}", ran.stderr);
            assert_eq!(scratch.read(&file), "fn f() {}\n\nfn g() {}\n");
        }
    }
}

fn check_shared_module(scratch: &Scratch, directory: &str) {
    scratch.file(
        "old/Cargo.toml",
        "[package]\nname = \"old\"\nedition = \"2021\"\n",
    );
    let parent = format!("{directory}/mod.rs");
    let child = format!("{directory}/gen.rs");
    for name in ["gen", "r#gen"] {
        scratch.file(&parent, &format!("#[rustfmt::skip]\nmod {name};\n"));
        scratch.file(&child, PADDED);
        for command in ["check", "fix", "format", "format --reset --formatter none"] {
            let mut args: Vec<_> = command.split_whitespace().collect();
            args.extend(["old/src/lib.rs", &child]);
            let ran = run_in(scratch.path(), &args);
            assert_eq!(ran.code, 0, "{args:?}: {}", ran.stderr);
            assert!(ran.stderr.contains("gen.rs: skipped,"), "{}", ran.stderr);
            assert_eq!(scratch.read(&child), PADDED);
        }
    }

    scratch.file(&parent, "mod gen;\n");
    let ran = run_in(scratch.path(), &["fix", "old/src/lib.rs", &child]);
    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read(&child), "fn f() {}\n\nfn g() {}\n");
}

#[test]
fn a_path_outside_the_crate_keeps_the_declaring_edition_for_skips() {
    let scratch = Scratch::new("edition-path");
    scratch.file(
        "old/src/lib.rs",
        "#[path = \"../../shared/mod.rs\"]\nmod shared;\n",
    );
    check_shared_module(&scratch, "shared");
    scratch.file(
        "shared/Cargo.toml",
        "[package]\nname = \"shared\"\nedition = \"2024\"\n",
    );
    check_shared_module(&scratch, "shared");
}

#[test]
fn a_known_layout_takes_precedence_over_a_guess_in_another_edition() {
    let scratch = Scratch::new("edition-layout");
    scratch.file(
        "old/Cargo.toml",
        "[package]\nname = \"old\"\nedition = \"2021\"\n",
    );
    scratch.file(
        "old/src/lib.rs",
        "#[path = \"../../parallel/bridge.rs\"]\nmod shared;\n",
    );
    scratch.file(
        "parallel/Cargo.toml",
        "[package]\nname = \"parallel\"\nedition = \"2024\"\n",
    );
    scratch.file(
        "parallel/src/lib.rs",
        "#[path = \"../bridge/child.rs\"]\nmod active;\n",
    );
    scratch.file("parallel/bridge.rs", "#[rustfmt::skip]\nmod child;\n");
    scratch.file("parallel/child.rs", PADDED);
    scratch.file("parallel/bridge/child.rs", PADDED);

    let checked = run_in(scratch.path(), &["check", "."]);
    assert_eq!(checked.code, 1, "{}", checked.stderr);
    let fixed = run_in(scratch.path(), &["fix", "."]);
    assert_eq!(fixed.code, 0, "{}", fixed.stderr);
    assert_eq!(scratch.read("parallel/child.rs"), PADDED);
    assert_eq!(
        scratch.read("parallel/bridge/child.rs"),
        "fn f() {}\n\nfn g() {}\n"
    );
}

#[test]
fn a_listed_crate_root_can_also_supply_children_below_its_stem() {
    let scratch = Scratch::new("edition-target");
    scratch.file(
        "new/Cargo.toml",
        "[package]\nname = \"new\"\nedition = \"2024\"\n",
    );
    for (stem, manifest, target) in [
        ("lib", "", true),
        ("main", "", true),
        ("lib", "[lib]\npath = \"other.rs\"\n", false),
        ("main", "autobins = false\n", false),
        ("entry", "[lib]\npath = \"src/entry.rs\"\n", true),
        (
            "entry",
            "[[bin]]\nname = \"app\"\npath = \"src/entry.rs\"\n",
            true,
        ),
    ] {
        scratch.file(
            "old/Cargo.toml",
            &format!("[package]\nname = \"old\"\nedition = \"2021\"\n{manifest}"),
        );
        scratch.file(
            "new/src/lib.rs",
            &format!("#[path = \"../../old/src\"]\nmod shared {{\n    mod {stem};\n}}\n"),
        );
        let root = format!("old/src/{stem}.rs");
        let nested = format!("old/src/{stem}/child.rs");
        let beside = "old/src/child.rs";
        scratch.file(&root, "#[rustfmt::skip]\nmod child;\n");
        scratch.file(&nested, PADDED);
        scratch.file(beside, PADDED);

        let ran = run_in(
            scratch.path(),
            &["fix", &root, "new/src/lib.rs", &nested, beside],
        );
        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert_eq!(scratch.read(&nested), PADDED, "{stem} {manifest}");
        assert_eq!(
            scratch.read(beside),
            if target {
                PADDED
            } else {
                "fn f() {}\n\nfn g() {}\n"
            },
            "{stem} {manifest}"
        );
    }
}

#[test]
fn a_skipped_import_does_not_hide_the_imported_crates_own_edition() {
    let scratch = Scratch::new("edition-skipped-target");
    scratch.file(
        "old/Cargo.toml",
        "[package]\nname = \"old\"\nedition = \"2021\"\n",
    );
    scratch.file("old/src/lib.rs", "#[rustfmt::skip]\nmod gen;\n");
    scratch.file("old/src/gen.rs", PADDED);
    scratch.file(
        "new/Cargo.toml",
        "[package]\nname = \"new\"\nedition = \"2024\"\n",
    );
    scratch.file(
        "new/src/lib.rs",
        "#[cfg(any())]\n#[rustfmt::skip]\n#[path = \"../../old/src/lib.rs\"]\nmod old;\n",
    );

    let ran = run_in(
        scratch.path(),
        &["format", "--reset", "--formatter", "none", "."],
    );
    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("old/src/gen.rs"), PADDED);
}

#[cfg(unix)]
#[test]
fn a_module_link_to_a_crate_root_keeps_its_own_layout() {
    let scratch = Scratch::new("module-link");
    scratch.file(
        "Cargo.toml",
        "[package]\nname = \"pkg\"\nedition = \"2021\"\n",
    );
    scratch.file("src/lib.rs", "#[rustfmt::skip]\nmod child;\n");
    scratch.file(
        "src/main.rs",
        "mod util {\n    mod bridge;\n    mod child;\n}\nfn main() {}\n",
    );
    scratch.file("src/child.rs", PADDED);
    scratch.file("src/util/child.rs", PADDED);
    scratch.file("src/util/bridge/child.rs", PADDED);
    std::os::unix::fs::symlink("../lib.rs", scratch.path().join("src/util/bridge.rs")).unwrap();

    let ran = run_in(scratch.path(), &["fix", "."]);
    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("src/child.rs"), PADDED);
    assert_eq!(scratch.read("src/util/bridge/child.rs"), PADDED);
    assert_eq!(
        scratch.read("src/util/child.rs"),
        "fn f() {}\n\nfn g() {}\n"
    );
}

#[cfg(unix)]
#[test]
fn a_crate_root_that_is_itself_a_link_still_supplies_children_beside_it() {
    let scratch = Scratch::new("root-file-link");
    scratch.file(
        "Cargo.toml",
        "[package]\nname = \"pkg\"\nedition = \"2021\"\n",
    );
    scratch.file("src/contents.rs", "#[rustfmt::skip]\nmod child;\n");
    scratch.file("src/main.rs", "mod lib;\nfn main() {}\n");
    scratch.file("src/child.rs", PADDED);
    scratch.file("src/lib/child.rs", PADDED);
    std::os::unix::fs::symlink("contents.rs", scratch.path().join("src/lib.rs")).unwrap();

    let ran = run_in(
        scratch.path(),
        &[
            "fix",
            "src/lib.rs",
            "src/main.rs",
            "src/child.rs",
            "src/lib/child.rs",
        ],
    );
    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("src/child.rs"), PADDED);
    assert_eq!(scratch.read("src/lib/child.rs"), PADDED);
}

#[cfg(unix)]
#[test]
fn a_directory_link_preserves_skips_under_each_spelling_in_either_order() {
    let scratch = Scratch::new("edition-link");
    scratch.file("old/src/lib.rs", "mod outer {\n    mod api;\n}\n");
    scratch.file(
        "shared/Cargo.toml",
        "[package]\nname = \"shared\"\nedition = \"2024\"\n",
    );
    std::os::unix::fs::symlink("../../shared/outer", scratch.path().join("old/src/outer")).unwrap();
    check_shared_module(&scratch, "shared/outer/api");

    let direct = "shared/outer/api/mod.rs";
    let alias = "old/src/outer/api/mod.rs";
    let child = "shared/outer/api/gen.rs";
    scratch.file(direct, "#[rustfmt::skip]\nmod gen;\n");
    scratch.file(child, PADDED);
    for (a, b) in [(direct, alias), (alias, direct)] {
        let ran = run_in(scratch.path(), &["fix", a, b, child]);
        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(
            ran.stderr
                .contains("shared/outer/api/mod.rs: error: syntax error"),
            "{}",
            ran.stderr
        );
        assert_eq!(scratch.read(child), PADDED);
    }
}

#[test]
fn check_fix_and_reset_keep_the_edition_of_each_input() {
    let scratch = Scratch::new("mixed-editions");
    let before = "fn f() {\n\n    rng.gen::<u32>();\n}\n";
    let after = "fn f() {\n    rng.gen::<u32>();\n}\n";
    for edition in ["2021", "2024"] {
        scratch.file(
            &format!("{edition}/Cargo.toml"),
            &format!("[package]\nname = \"pkg\"\nedition = \"{edition}\"\n"),
        );
    }
    scratch.file("2024/lib.rs", before);
    scratch.file("outside.rs", before);
    for command in ["check", "fix", "format --reset --formatter none"] {
        scratch.file("2021/lib.rs", before);
        let mut args: Vec<_> = command.split_whitespace().collect();
        args.extend(["2021/lib.rs", "2024/lib.rs", "outside.rs"]);
        let ran = run_in(scratch.path(), &args);

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(
            ran.stderr.contains("2024/lib.rs: error: syntax error"),
            "{}",
            ran.stderr
        );
        assert!(!ran.stderr.contains("2021/lib.rs: error"), "{}", ran.stderr);
        assert!(
            ran.stderr.contains("outside.rs: error: syntax error"),
            "{}",
            ran.stderr
        );
        assert_eq!(scratch.read("2024/lib.rs"), before);
        assert_eq!(scratch.read("outside.rs"), before);
        if command == "check" {
            assert!(ran.stdout.contains("2021/lib.rs"), "{}", ran.stdout);
        } else {
            assert_eq!(scratch.read("2021/lib.rs"), after);
        }
    }
}
