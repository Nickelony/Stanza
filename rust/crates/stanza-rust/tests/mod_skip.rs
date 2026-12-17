//! A `mod other;` that `#[rustfmt::skip]` marks leaves the file it names alone, as `cargo fmt` leaves it.

mod common;

use common::{Scratch, run_in};

const PADDED: &str = "fn f() {\n\n    work();\n\n}\n";

fn project(name: &str) -> Scratch {
    let scratch = Scratch::new(name);

    scratch.file(
        "src/lib.rs",
        "#[rustfmt::skip]\nmod generated;\n\n#[cfg_attr(feature = \"x\", rustfmt::skip)]\nmod conditional;\n\nmod checked;\n",
    );

    scratch.file("src/generated.rs", &format!("mod inner;\n\n{PADDED}"));
    scratch.file("src/generated/inner.rs", PADDED);
    scratch.file("src/conditional.rs", PADDED);
    scratch.file("src/checked.rs", PADDED);

    scratch
}

#[test]
fn check_leaves_out_the_skipped_files_and_says_why() {
    let scratch = project("check");
    let ran = run_in(scratch.path(), &["check", "src"]);

    assert_eq!(ran.code, 1);
    assert!(ran.stdout.contains("checked.rs"), "{}", ran.stdout);
    assert!(!ran.stdout.contains("generated.rs"), "{}", ran.stdout);
    assert!(!ran.stdout.contains("inner.rs"), "{}", ran.stdout);
    assert!(!ran.stdout.contains("conditional.rs"), "{}", ran.stdout);

    assert!(
        ran.stderr.contains(
            "generated.rs: skipped, because `mod generated;` in src/lib.rs is marked rustfmt::skip"
        ),
        "{}",
        ran.stderr
    );

    assert!(
        ran.stderr
            .contains("inner.rs: skipped, because `mod inner;` in ")
            && ran
                .stderr
                .contains("lies inside a module that is marked rustfmt::skip"),
        "{}",
        ran.stderr
    );

    assert!(
        ran.stderr.contains("conditional.rs: skipped"),
        "{}",
        ran.stderr
    );
}

#[test]
fn fix_writes_the_other_files_and_not_the_skipped_ones() {
    let scratch = project("fix");

    run_in(scratch.path(), &["fix", "src"]);

    assert_eq!(scratch.read("src/checked.rs"), "fn f() {\n    work();\n}\n");
    assert_eq!(scratch.read("src/generated/inner.rs"), PADDED);
    assert_eq!(scratch.read("src/conditional.rs"), PADDED);
    assert_eq!(
        scratch.read("src/generated.rs"),
        format!("mod inner;\n\n{PADDED}")
    );
}

#[test]
fn an_unmarked_module_is_checked_as_usual() {
    let scratch = Scratch::new("unmarked");

    scratch.file("src/lib.rs", "mod a;\n");
    scratch.file("src/a.rs", PADDED);

    let ran = run_in(scratch.path(), &["check", "src"]);

    assert!(ran.stdout.contains("a.rs"), "{}", ran.stdout);
    assert!(!ran.stderr.contains("skipped"), "{}", ran.stderr);
}

#[cfg(unix)]
#[test]
fn a_skipped_module_and_its_children_stay_skipped_under_every_link() {
    let scratch = project("aliases");

    for (file, alias) in [
        ("generated.rs", "alias.rs"),
        ("generated/inner.rs", "other.rs"),
    ] {
        std::os::unix::fs::symlink(file, scratch.path().join("src").join(alias)).expect("a link");
    }

    let ran = run_in(scratch.path(), &["fix", "src"]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(
        scratch.read("src/generated.rs"),
        format!("mod inner;\n\n{PADDED}")
    );
    assert_eq!(scratch.read("src/generated/inner.rs"), PADDED);
    assert_eq!(scratch.read("src/checked.rs"), "fn f() {\n    work();\n}\n");
    for name in ["generated", "alias", "inner", "other"] {
        assert!(
            ran.stderr.contains(&format!("{name}.rs: skipped,")),
            "{}",
            ran.stderr
        );
    }
}

#[test]
fn a_path_attribute_skips_the_file_its_string_literal_names() {
    let scratch = Scratch::new("path-literals");

    for literal in [
        r#""generated.rs""#,
        r#"r"generated.rs""#,
        r##"r#"generated.rs"#"##,
        r#""gen\x65rated\u{2e}rs""#,
    ] {
        scratch.file(
            "lib.rs",
            &format!("#[rustfmt::skip]\n#[path = {literal}]\nmod other;\n"),
        );
        scratch.file("generated.rs", PADDED);
        scratch.file("other.rs", PADDED);

        let ran = run_in(scratch.path(), &["fix", "."]);

        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert_eq!(scratch.read("generated.rs"), PADDED, "{literal}");
        assert_eq!(scratch.read("other.rs"), "fn f() {\n    work();\n}\n");
    }
}

const FIXED: &str = "fn f() {\n    work();\n}\n";

#[cfg(unix)]
#[test]
fn two_skipped_links_resolve_children_from_their_own_directories_in_either_order() {
    let scratch = Scratch::new("linked-parents");
    let one = "#[rustfmt::skip]\n#[path = r\"one/mod.rs\"]\nmod one;\n";
    let two = "#[rustfmt::skip]\n#[path = \"two/mod.rs\"]\nmod two;\n";

    scratch.file("one/mod.rs", "mod child;\n");
    scratch.file("two/child.rs", PADDED);
    std::os::unix::fs::symlink("../one/mod.rs", scratch.path().join("two/mod.rs")).unwrap();

    for (first, second) in [(one, two), (two, one)] {
        scratch.file("lib.rs", &format!("{first}{second}"));
        scratch.file("one/child.rs", PADDED);
        scratch.file("ordinary.rs", PADDED);

        let ran = run_in(scratch.path(), &["fix", "."]);

        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert_eq!(scratch.read("one/child.rs"), PADDED);
        assert_eq!(scratch.read("two/child.rs"), PADDED);
        assert_eq!(scratch.read("ordinary.rs"), FIXED);
        assert_eq!(ran.stderr.matches(": skipped,").count(), 4);
    }
}

#[test]
fn a_file_named_by_path_resolves_children_beside_it_even_when_they_have_their_own_skip() {
    let scratch = Scratch::new("explicit-parent");

    scratch.file(
        "lib.rs",
        "#[rustfmt::skip]\n#[path = r\"dir/../dir/generated.rs\"]\nmod x;\n",
    );
    for child in ["mod child;\n", "#[rustfmt::skip]\nmod child;\n"] {
        scratch.file("dir/generated.rs", child);
        scratch.file("dir/child.rs", PADDED);
        scratch.file("dir/generated/child.rs", PADDED);

        let ran = run_in(scratch.path(), &["fix", "."]);

        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert_eq!(scratch.read("dir/child.rs"), PADDED);
        assert_eq!(scratch.read("dir/generated/child.rs"), FIXED);
    }
}

#[test]
fn the_same_file_can_be_a_plain_module_and_a_module_named_by_path() {
    let scratch = Scratch::new("both-contexts");

    for (parent, child) in [("#[rustfmt::skip]\n", ""), ("", "#[rustfmt::skip]\n")] {
        scratch.file(
            "lib.rs",
            &format!("{parent}mod host;\n{parent}#[path = \"host.rs\"]\nmod alias;\n"),
        );
        scratch.file("host.rs", &format!("{child}mod child;\n"));
        scratch.file("host/child.rs", PADDED);
        scratch.file("child.rs", PADDED);

        let ran = run_in(scratch.path(), &["fix", "."]);

        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert_eq!(scratch.read("host/child.rs"), PADDED);
        assert_eq!(scratch.read("child.rs"), PADDED);
        let count = if parent.is_empty() { 2 } else { 3 };
        assert_eq!(ran.stderr.matches(": skipped,").count(), count);
    }
}

#[test]
fn an_inline_path_replaces_the_directory_of_the_module() {
    let scratch = Scratch::new("inline-directory");

    scratch.file("lib.rs", "mod host;\n");
    scratch.file(
        "host.rs",
        "#[path = r\"custom\"]\n#[rustfmt::skip]\nmod wrapper { mod generated; }\n",
    );
    scratch.file("custom/generated.rs", PADDED);
    scratch.file("host/custom/generated.rs", PADDED);
    scratch.file("host/wrapper/generated.rs", PADDED);

    let ran = run_in(scratch.path(), &["fix", "."]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("custom/generated.rs"), PADDED);
    assert_eq!(scratch.read("host/custom/generated.rs"), FIXED);
    assert_eq!(scratch.read("host/wrapper/generated.rs"), FIXED);
}

#[test]
fn the_path_attribute_can_use_a_raw_identifier() {
    let scratch = Scratch::new("raw-identifier");

    scratch.file(
        "lib.rs",
        "#[rustfmt::skip]\n#[r#path = \"target.rs\"]\nmod x;\n",
    );
    scratch.file("target.rs", PADDED);
    scratch.file("x.rs", PADDED);

    let ran = run_in(scratch.path(), &["fix", "."]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("target.rs"), PADDED);
    assert_eq!(scratch.read("x.rs"), FIXED);
}

#[cfg(unix)]
#[test]
fn a_cycle_through_a_directory_link_and_a_parent_step_reports_each_file_once() {
    let scratch = Scratch::new("context-cycle");

    scratch.file(
        "lib.rs",
        "#[rustfmt::skip]\n#[path = \"nested/mod.rs\"]\nmod nested;\n",
    );
    scratch.file(
        "nested/mod.rs",
        "#[path = \"../link/mod.rs\"]\nmod again;\nmod child;\n",
    );
    scratch.file("nested/child.rs", PADDED);
    std::os::unix::fs::symlink("nested", scratch.path().join("link")).unwrap();

    let ran = run_in(scratch.path(), &["fix", "."]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("nested/child.rs"), PADDED);
    assert_eq!(ran.stderr.matches(": skipped,").count(), 2);
}

#[test]
fn a_skip_inside_an_inline_module_uses_the_unmarked_parents_path() {
    let scratch = Scratch::new("unmarked-path");
    scratch.file("lib.rs", "#[path = \"outer.rs\"] mod outer;\n");
    scratch.file(
        "outer.rs",
        "mod wrapper { #[rustfmt::skip] #[path = \"host.rs\"] mod host; }\n",
    );
    scratch.file("wrapper/host.rs", PADDED);

    let ran = run_in(scratch.path(), &["fix", "wrapper", "outer.rs", "lib.rs"]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("wrapper/host.rs"), PADDED);
}

#[test]
fn a_skip_follows_explicit_paths_through_unmarked_parents() {
    let scratch = Scratch::new("transitive-path");
    scratch.file("lib.rs", "#[path = \"outer.rs\"] mod outer;\n");
    scratch.file(
        "outer.rs",
        "mod wrapper { #[path = \"host.rs\"] mod host; }\n",
    );
    scratch.file("wrapper/host.rs", "#[rustfmt::skip] mod child;\n");
    scratch.file("wrapper/child.rs", PADDED);
    scratch.file("wrapper/host/child.rs", PADDED);

    let ran = run_in(scratch.path(), &["fix", "wrapper", "lib.rs", "outer.rs"]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("wrapper/child.rs"), PADDED);
    assert_eq!(scratch.read("wrapper/host/child.rs"), FIXED);
}

#[test]
fn a_module_named_main_or_lib_uses_its_own_directory_even_when_a_sibling_matches() {
    for (root, name) in [("lib.rs", "main"), ("main.rs", "lib")] {
        let scratch = Scratch::new(name);

        for (parent, child) in [("#[rustfmt::skip] ", ""), ("", "#[rustfmt::skip] ")] {
            scratch.file(root, &format!("{parent}mod {name};\n"));
            scratch.file(&format!("{name}.rs"), &format!("{child}mod child;\n"));
            scratch.file(&format!("{name}/child.rs"), PADDED);
            scratch.file("child.rs", PADDED);

            let ran = run_in(scratch.path(), &["fix", "."]);

            assert_eq!(ran.code, 0, "{}", ran.stderr);
            assert_eq!(scratch.read(&format!("{name}/child.rs")), PADDED);
            assert_eq!(scratch.read("child.rs"), FIXED);
        }
    }
}

#[test]
fn a_cycle_of_unmarked_modules_reaches_the_marked_child_once() {
    let scratch = Scratch::new("unmarked-cycle");

    scratch.file("lib.rs", "#[path = \"dir/a.rs\"] mod a;\n");
    scratch.file("dir/a.rs", "#[path = \"b.rs\"] mod b;\n");
    scratch.file(
        "dir/b.rs",
        "#[path = \"../dir/a.rs\"] mod again;\n#[rustfmt::skip] mod child;\n",
    );
    scratch.file("dir/child.rs", PADDED);
    scratch.file("dir/b/child.rs", PADDED);

    let ran = run_in(scratch.path(), &["fix", "."]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("dir/child.rs"), PADDED);
    assert_eq!(scratch.read("dir/b/child.rs"), FIXED);
    assert_eq!(ran.stderr.matches(": skipped,").count(), 1);
}

#[cfg(unix)]
#[test]
fn an_import_through_a_file_link_does_not_hide_the_crate_root() {
    let scratch = Scratch::new("root-link");

    scratch.file("lib.rs", "mod host;\n#[rustfmt::skip] mod child;\n");
    scratch.file("host.rs", "#[path = \"side/link.rs\"] mod imported;\n");
    scratch.file("side/host.rs", PADDED);
    std::os::unix::fs::symlink("../lib.rs", scratch.path().join("side/link.rs")).unwrap();

    for args in [
        vec!["fix", "."],
        vec!["fix", "side", "host.rs", "child.rs", "lib.rs"],
    ] {
        scratch.file("child.rs", PADDED);
        scratch.file("side/child.rs", PADDED);
        scratch.file("side/host.rs", PADDED);

        let ran = run_in(scratch.path(), &args);

        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert_eq!(scratch.read("child.rs"), PADDED);
        assert_eq!(scratch.read("side/child.rs"), PADDED);
        assert_eq!(scratch.read("side/host.rs"), FIXED);
    }
}

fn check_competing_roots(root: &str, other: &str, both: bool) {
    let scratch = Scratch::new(if both {
        "competing-both"
    } else {
        "competing-one"
    });
    let entry = format!("{root}.rs");
    let module = format!("{other}.rs");
    let target = format!("{other}/{root}.rs");
    let second = format!("{root}/{other}.rs");

    for reverse in [false, true] {
        scratch.file(&entry, &format!("mod {other};\n\n{PADDED}"));
        scratch.file(
            &module,
            &format!("#[rustfmt::skip] mod {root};\n\n{PADDED}"),
        );
        scratch.file(&target, PADDED);
        let mut paths = vec![entry.as_str(), module.as_str(), target.as_str()];

        if both {
            scratch.file(&second, PADDED);
            paths.push(&second);
        }
        if reverse {
            paths.reverse();
        }
        paths.insert(0, "fix");

        let ran = run_in(scratch.path(), &paths);

        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert_eq!(scratch.read(&target), PADDED);
        assert!(scratch.read(&module).ends_with(FIXED));
        if both {
            assert!(scratch.read(&entry).ends_with(PADDED));
            assert_eq!(scratch.read(&second), PADDED);
        } else {
            assert!(scratch.read(&entry).ends_with(FIXED));
        }
    }
}

#[test]
fn only_the_root_that_resolves_the_imports_supplies_skips() {
    check_competing_roots("main", "lib", false);
    check_competing_roots("lib", "main", false);
}

#[test]
fn both_possible_roots_supply_skips_when_both_resolve_the_imports() {
    check_competing_roots("main", "lib", true);
    check_competing_roots("lib", "main", true);
}

#[test]
fn an_unlisted_module_supplies_the_directory_of_a_listed_parent_without_being_fixed() {
    for bridge in ["bridge.inc", "bridge.rs"] {
        let scratch = Scratch::new("bridge");
        let text = format!("#[path = \"host.rs\"] mod x;\n\n{PADDED}");

        scratch.file("lib.rs", &format!("#[path = \"{bridge}\"] mod bridge;\n"));
        scratch.file(bridge, &text);
        scratch.file("host.rs", "#[rustfmt::skip] mod leaf;\n");

        for names in [
            ["lib.rs", "host.rs", "leaf.rs", "host"],
            ["host", "leaf.rs", "host.rs", "lib.rs"],
        ] {
            scratch.file("leaf.rs", PADDED);
            scratch.file("host/leaf.rs", PADDED);
            let mut args = vec!["fix"];
            args.extend(names);

            let ran = run_in(scratch.path(), &args);

            assert_eq!(ran.code, 0, "{}", ran.stderr);
            assert_eq!(scratch.read("leaf.rs"), PADDED);
            assert_eq!(scratch.read("host/leaf.rs"), FIXED);
            assert_eq!(scratch.read(bridge), text);
        }
    }
}

#[test]
fn unresolved_roots_still_honor_each_others_skips_in_either_order() {
    let scratch = Scratch::new("unresolved-roots");
    let lib = format!("#[rustfmt::skip] mod main;\n\n{PADDED}");
    let main = format!("#[rustfmt::skip] mod lib;\n\n{PADDED}");

    scratch.file("lib.rs", &lib);
    scratch.file("main.rs", &main);

    for args in [["fix", "lib.rs", "main.rs"], ["fix", "main.rs", "lib.rs"]] {
        let ran = run_in(scratch.path(), &args);

        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert_eq!(scratch.read("lib.rs"), lib);
        assert_eq!(scratch.read("main.rs"), main);
        assert_eq!(ran.stderr.matches(": skipped,").count(), 2);
    }
}

#[test]
fn a_skip_reaches_conditional_paths_and_the_default_module() {
    let scratch = Scratch::new("conditional-paths");
    scratch.file(
        "lib.rs",
        r#"#[rustfmt::skip]
#[cfg_attr(all(), path = "generated.rs")]
mod g;
#[rustfmt::skip]
mod parent;
#[cfg_attr(all(), path = "ordinary.rs")]
mod checked;
"#,
    );
    scratch.file(
        "parent.rs",
        r#"#[cfg_attr(unix, allow(dead_code), cfg_attr(test, path = r"nested.rs"))]
mod item;
"#,
    );
    for name in ["generated", "g", "nested", "ordinary"] {
        scratch.file(&format!("{name}.rs"), PADDED);
    }
    let ran = run_in(scratch.path(), &["fix", "."]);
    assert_eq!(ran.code, 0, "{}", ran.stderr);
    for name in ["generated", "g", "nested"] {
        assert_eq!(scratch.read(&format!("{name}.rs")), PADDED, "{name}");
    }
    assert_eq!(scratch.read("ordinary.rs"), FIXED);
}

#[test]
fn conditional_inline_paths_only_follow_module_attributes() {
    let scratch = Scratch::new("conditional-inline");
    scratch.file("lib.rs", "mod host;\n");
    scratch.file(
        "host.rs",
        r#"#[rustfmt::skip]
#[cfg_attr(unix, path = "custom")]
mod wrapper {
    #[cfg_attr(path = "predicate.rs", doc = "path", path = "extra.rs")]
    mod generated;
}
"#,
    );
    for dir in ["custom", "host/wrapper", "host/custom"] {
        for name in ["generated", "extra", "predicate"] {
            scratch.file(&format!("{dir}/{name}.rs"), PADDED);
        }
    }
    let ran = run_in(scratch.path(), &["fix", "."]);
    assert_eq!(ran.code, 0, "{}", ran.stderr);
    for dir in ["custom", "host/wrapper"] {
        assert_eq!(scratch.read(&format!("{dir}/generated.rs")), PADDED);
        assert_eq!(scratch.read(&format!("{dir}/extra.rs")), PADDED);
        assert_eq!(scratch.read(&format!("{dir}/predicate.rs")), FIXED);
    }
    assert_eq!(scratch.read("host/custom/extra.rs"), FIXED);
}

#[test]
fn raw_cfg_attr_paths_keep_their_literals_and_skip_only_module_candidates() {
    let scratch = Scratch::new("raw-conditional");
    for attr in [
        r#"r#cfg_attr(all(), path = "r#cfg_attr.rs")"#,
        r#"cfg_attr(all(), r#cfg_attr(all(), path = "r#cfg_attr.rs"))"#,
        r#"r#cfg_attr(path = "other.rs", r#cfg_attr(any(), r#path = r"r#cfg_attr.rs"))"#,
    ] {
        scratch.file("lib.rs", &format!("#[rustfmt::skip]\n#[{attr}]\nmod g;\n"));
        for name in ["r#cfg_attr.rs", "cfg_attr.rs", "other.rs", "g.rs"] {
            scratch.file(name, PADDED);
        }
        let ran = run_in(scratch.path(), &["fix", "."]);
        assert_eq!(ran.code, 0, "{}", ran.stderr);
        assert_eq!(scratch.read("r#cfg_attr.rs"), PADDED, "{attr}");
        assert_eq!(scratch.read("g.rs"), PADDED);
        assert_eq!(scratch.read("cfg_attr.rs"), FIXED);
        assert_eq!(scratch.read("other.rs"), FIXED);
    }
}

#[test]
fn absolute_module_paths_need_no_enclosing_directory() {
    let scratch = Scratch::new("absolute-files");
    let direct = scratch.file("custom/direct.rs", PADDED);
    let conditional = scratch.file("custom/conditional.rs", PADDED);
    scratch.file("relative.rs", PADDED);
    scratch.file(
        "lib.rs",
        &format!(
            r#"#[rustfmt::skip]
mod wrapper {{
    #[path = r"{}"]
    mod direct;
    #[r#cfg_attr(all(), path = r"{}")]
    mod conditional;
    #[path = "relative.rs"]
    mod other;
    mod relative;
}}
"#,
            direct.display(),
            conditional.display()
        ),
    );
    let ran = run_in(scratch.path(), &["fix", "."]);
    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(ran.stderr.matches(": skipped,").count(), 2);
    assert_eq!(scratch.read("custom/direct.rs"), PADDED);
    assert_eq!(scratch.read("custom/conditional.rs"), PADDED);
    assert_eq!(scratch.read("relative.rs"), FIXED);
}

#[test]
fn an_absolute_inline_directory_restarts_the_search_after_missing_parents() {
    let scratch = Scratch::new("absolute-directory");
    scratch.file("custom/inner/g.rs", PADDED);
    scratch.file("inner/g.rs", PADDED);
    scratch.file(
        "lib.rs",
        &format!(
            r#"#[rustfmt::skip]
mod wrapper {{
    mod missing {{
        #[cfg_attr(all(), path = r"{}")]
        mod restart {{
            mod inner {{ mod g; }}
        }}
    }}
}}
"#,
            scratch.path().join("custom").display()
        ),
    );
    let ran = run_in(scratch.path(), &["fix", "."]);
    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(ran.stderr.matches(": skipped,").count(), 1);
    assert_eq!(scratch.read("custom/inner/g.rs"), PADDED);
    assert_eq!(scratch.read("inner/g.rs"), FIXED);
}
