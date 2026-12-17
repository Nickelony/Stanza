//! A file can mix LF and CRLF endings, but a bare CR makes it unsafe to edit.

mod common;

use common::{Scratch, run_in};
use stanza_lua::{ALL_RULES, MAX_PASSES, check_text, fix_text, reset_text};

#[test]
fn a_long_string_with_crlf_endings_keeps_its_text() {
    let text = "local a = [[\r\none\r\n\r\ntwo\r\n]]\r\nlocal b = 1\r\ndone(a, b)\r\n";

    let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).expect("the file parses");

    assert_eq!(
        fixed.text,
        "local a = [[\r\none\r\n\r\ntwo\r\n]]\r\n\r\nlocal b = 1\r\ndone(a, b)\r\n"
    );
}

#[test]
fn new_lines_take_the_ending_of_the_file() {
    let text = "local a = 1\r\nlocal b = 2\r\nprint(a, b)\r\n";

    let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).expect("the file parses");

    assert_eq!(
        fixed.text,
        "local a = 1\r\nlocal b = 2\r\n\r\nprint(a, b)\r\n"
    );
}

#[test]
fn removed_padding_leaves_the_other_endings_alone() {
    let text = "function main()\r\n\r\n  work()\r\n\r\nend\r\n";

    let fixed = fix_text(text, &ALL_RULES, MAX_PASSES).expect("the file parses");

    assert_eq!(fixed.text, "function main()\r\n  work()\r\nend\r\n");
}

#[test]
fn the_file_header_ends_after_the_whole_comment() {
    for (header, item) in [
        (
            "--[[ a ]] --[[ b\n--- docs\nc ]]",
            "local a = require(\"lib\")",
        ),
        (
            "--[[ a\n---@cast x string\nb ]]",
            "local a = require(\"lib\")",
        ),
    ] {
        for ending in ["\n", "\r\n"] {
            let header = header.replace('\n', ending);
            let text = format!("{header}{ending}{item}{ending}");
            let fixed = fix_text(&text, &ALL_RULES, MAX_PASSES).unwrap();

            assert_eq!(
                fixed.text,
                format!("{header}{ending}{ending}{item}{ending}")
            );
            assert_eq!(fixed.passes, 1);
            assert!(fixed.settled);
        }
    }
}

#[test]
fn only_a_doc_comment_token_documents_the_next_sibling() {
    let documented = "separate-documented-siblings";
    let plain = "separate-commented-siblings";

    for (comment, owner) in [
        ("--[[ a ]] --- b", documented),
        ("--[[ a\n]] --- b", documented),
        ("--[[ a ]] --[[ b\n--- docs\nc ]]", plain),
    ] {
        let text = format!("a()\n{comment}\nlocal function b() end\n").replace('\n', "\r\n");

        for name in [documented, plain] {
            let rule = ALL_RULES.iter().find(|rule| rule.name == name).unwrap();
            let fixed = fix_text(&text, &[*rule], MAX_PASSES).unwrap();

            assert_eq!(
                fixed.passes,
                usize::from(name == owner),
                "{name} on {comment}"
            );
            assert!(fixed.settled);
        }
    }
}

#[test]
fn a_bare_cr_after_a_comment_cannot_hide_code_from_a_fix() {
    let scratch = Scratch::new("comment-cr");

    for (args, text) in [
        (
            &["fix"][..],
            "f()\n-- note\rlocal x = [[\n\n\nfoo()\n--]]\n",
        ),
        (
            &["fix", "--enable", "remove-empty-regions"],
            "f()\n--#region A\rg()\n--#endregion\n",
        ),
        (
            &["fix", "--enable", "name-closing-region-marker"],
            "--#region A\nf()\n--#endregion B\rg()\n",
        ),
    ] {
        scratch.file("a.lua", text);
        let ran = run_in(scratch.path(), args);

        assert_eq!(scratch.read("a.lua"), text, "{args:?}");
        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(ran.stderr.contains("bare CR"), "{}", ran.stderr);

        for ending in ["\n", "\r\n"] {
            let control = text.replace('\r', ending);
            scratch.file("a.lua", &control);
            let ran = run_in(scratch.path(), args);

            assert_eq!(ran.code, 0, "{}", ran.stderr);
            assert_eq!(
                scratch.read("a.lua"),
                control.replace("#endregion B", "#endregion A")
            );
        }
    }
}

#[test]
fn a_bare_cr_is_refused_even_without_rules() {
    for text in [
        "\rf()",
        "f()\r",
        "f()\n\rg()",
        "f()\r\r\ng()",
        "\u{feff}f()\r\ng()\n-- note\rh()\n",
        "local s = [[a\rb]]\n",
    ] {
        let error = check_text(text, &[]).unwrap_err();

        assert!(error.to_string().contains("bare CR"), "{text:?}: {error}");
        assert_eq!(fix_text(text, &[], 0).unwrap_err(), error);
        assert_eq!(reset_text(text).unwrap_err(), error);
    }
}

#[test]
fn a_bare_cr_is_an_error_for_check_and_format_without_stylua() {
    let scratch = Scratch::new("bare-cr");
    let text = "f()\r\ng()\n-- note\rh()\n";
    scratch.file("a.lua", text);

    for args in [
        &["check"][..],
        &["format", "--formatter", "none"],
        &["format", "--formatter", "none", "--check"],
    ] {
        let ran = run_in(scratch.path(), args);

        assert_eq!(ran.code, 2, "{}", ran.stderr);
        assert!(ran.stderr.contains("bare CR on line 3"), "{}", ran.stderr);
        assert_eq!(scratch.read("a.lua"), text);
    }
}

#[test]
fn lf_and_crlf_can_mix_after_a_byte_order_mark() {
    let text = "\u{feff}f()\n\r\ng()\r\n";

    assert!(check_text(text, &[]).unwrap().is_empty());
    assert_eq!(fix_text(text, &[], MAX_PASSES).unwrap().text, text);
    assert_eq!(reset_text(text).unwrap(), "\u{feff}f()\ng()\r\n");
}
