//! What the Lua tool leaves out of a run: Luau definitions files, with a note.

mod common;

use common::{Scratch, run_in};

const PADDED: &str = "function f()\n\n  work()\n\nend\n";

#[test]
fn a_definitions_file_is_skipped_with_a_note_in_a_walk_and_when_named() {
    let scratch = Scratch::new("definitions");

    scratch.file("a.lua", PADDED);
    scratch.file("types.d.lua", "declare class Part\n  Name: string\nend\n");
    scratch.file("api.d.luau", "declare function print(...: any)\n");
    scratch.file("b.luau", PADDED);

    let walk = run_in(scratch.path(), &["check", "."]);

    assert_eq!(walk.code, 1, "{}", walk.stderr);
    assert!(walk.stdout.contains("a.lua"), "{}", walk.stdout);
    assert!(walk.stdout.contains("b.luau"), "{}", walk.stdout);
    assert!(
        walk.stderr
            .contains("types.d.lua: skipped, because a Luau definitions file"),
        "{}",
        walk.stderr
    );
    assert!(
        walk.stderr.contains("api.d.luau: skipped"),
        "{}",
        walk.stderr
    );
    assert!(walk.stderr.contains("2 files,"), "{}", walk.stderr);

    // A definitions file does not parse as Lua, and it is no error when the run skips it.
    let named = run_in(scratch.path(), &["check", "types.d.lua"]);

    assert_eq!(named.code, 0, "{}", named.stderr);
    assert!(
        named.stderr.contains("types.d.lua: skipped"),
        "{}",
        named.stderr
    );
}

#[test]
fn fix_leaves_a_definitions_file_untouched() {
    let scratch = Scratch::new("definitions-fix");
    let text = "declare class Part\n\n  Name: string\n\nend\n";

    scratch.file("types.d.lua", text);
    scratch.file("a.lua", PADDED);

    let ran = run_in(scratch.path(), &["fix", "."]);

    assert_eq!(ran.code, 0, "{}", ran.stderr);
    assert_eq!(scratch.read("types.d.lua"), text);
    assert_eq!(scratch.read("a.lua"), "function f()\n  work()\nend\n");
}

#[test]
fn a_file_that_only_ends_in_d_lua_in_its_name_is_still_lua() {
    let scratch = Scratch::new("not-definitions");

    scratch.file("end.lua", PADDED);
    scratch.file("old.d.lua.bak", "not read at all\n");

    let ran = run_in(scratch.path(), &["check", "."]);

    assert_eq!(ran.code, 1);
    assert!(!ran.stderr.contains("skipped"), "{}", ran.stderr);
}

#[test]
fn a_text_that_only_one_dialect_reads_is_read_as_that_dialect() {
    let scratch = Scratch::new("dialects");

    for (text, code) in [
        // Luau reads the label as a type assertion.
        ("local t = make()\n::again::\nuse(t)\n", 0),
        ("local t = make();\n::again::\nuse(t)\n", 0),
        ("repeat\n\tuse()\nuntil done\n::again::\nuse()\n", 0),
        // Lua 5.1 reads `goto` as a name.
        ("local goto = find(a)\ngoto(b)\nreturn t.goto\n", 0),
        ("goto again\n::again::\n", 0),
        // So does Luau.
        ("local goto: number = 1\nx.goto += 1\n", 0),
        ("local = 1\n", 2),
    ] {
        scratch.file("a.lua", text);
        let ran = run_in(scratch.path(), &["fix", "--level", "none", "a.lua"]);

        assert_eq!(ran.code, code, "{}", ran.stderr);
        assert_eq!(ran.stderr.contains("syntax error"), code == 2);
        assert_eq!(scratch.read("a.lua"), text);
    }
}

#[test]
fn a_syntax_error_names_the_line_the_best_dialect_stops_at() {
    let scratch = Scratch::new("dialect-errors");

    for (text, line) in [
        ("local t = make()\n::again::\nuse(t)\nlocal = 5\n", 4),
        ("local goto = 1\nlocal = 5\n", 2),
        ("local a: number = 1\nlocal = 5\n", 2),
        ("goto(3)\nlocal = 5\n", 2),
        ("local a = 1\ngoto\nlocal b = 2\n", 2),
        ("local a = 1\n::continue::\nend\n", 3),
        ("local = 1\nlocal s = `a`\n", 1),
        ("local s = `a`\nlocal = 1\n", 2),
        ("local a = 1\nlocal b = @ ~\nlocal c = 1\n", 2),
        ("local a = 1\nlocal b = 2\nlocal c = @ !\n", 3),
    ] {
        scratch.file("a.lua", text);
        let ran = run_in(scratch.path(), &["check", "a.lua"]);

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(
            ran.stderr.contains(&format!("line {line}")),
            "{}",
            ran.stderr
        );
        assert!(!ran.stderr.contains("panicked"), "{}", ran.stderr);
    }
}

#[test]
fn a_file_the_parser_panics_on_does_not_stop_the_others() {
    let scratch = Scratch::new("parser-panics");

    scratch.file("a.lua", PADDED);
    scratch.file("b.lua", "local a = @ ~\n");
    scratch.file("c.lua", "local = 1\nlocal s = `a`\n");
    scratch.file("d.lua", PADDED);

    let ran = run_in(scratch.path(), &["check", "."]);

    assert_eq!(ran.code, 2, "{}", ran.stderr);
    assert!(ran.stdout.contains("a.lua"), "{}", ran.stdout);
    assert!(ran.stdout.contains("d.lua"), "{}", ran.stdout);
    assert!(ran.stderr.contains("b.lua"), "{}", ran.stderr);
    assert!(ran.stderr.contains("c.lua"), "{}", ran.stderr);
    assert!(!ran.stderr.contains("panicked"), "{}", ran.stderr);
}

#[test]
fn a_luau_file_with_goto_as_a_name_and_a_backtick_string_reads() {
    let scratch = Scratch::new("goto-backtick");

    scratch.file(
        "a.luau",
        "local function goto(x: number) return x end\ngoto(3)\nx.goto += 1\nlocal s = `a`\n",
    );

    let ran = run_in(scratch.path(), &["check", "a.luau"]);

    assert!(ran.code < 2, "{}", ran.stderr);
    assert!(!ran.stderr.contains("panicked"), "{}", ran.stderr);
}
