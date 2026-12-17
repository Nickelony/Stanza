//! Bounds the time a check of a long block takes, which a read that walks the block once for each gap would break.

use std::time::{Duration, Instant};

use stanza_lua::{ALL_RULES, check_text};

// A linear read of 8,000 statements takes a second or two in a debug build, and a quadratic one takes minutes in a release build.
const BOUND: Duration = Duration::from_secs(60);

fn checks_within_the_bound(statements: impl Fn(usize) -> String) {
    let mut text = String::from("local function f(x)\n");

    for index in 0..8000 {
        text.push_str(&statements(index));
    }

    text.push_str("  use(x)\nend\n");

    let start = Instant::now();
    check_text(&text, &ALL_RULES).expect("the text parses");
    let elapsed = start.elapsed();

    assert!(elapsed < BOUND, "the check took {elapsed:?}");
}

#[test]
fn a_long_chain_of_narrowing_assertions_checks_in_linear_time() {
    checks_within_the_bound(|index| format!("  assert(x{index})\n"));
}

#[test]
fn a_long_row_of_bindings_each_with_its_assertion_checks_in_linear_time() {
    checks_within_the_bound(|index| format!("  local x{index} = g()\n  assert(x{index})\n"));
}
