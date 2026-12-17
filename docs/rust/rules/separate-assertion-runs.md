# separate-assertion-runs

**Level: stanza.**
Separates a run of two or more neighboring assertions from the statements beside it.

```rust
// Before
let sum = add(1, 2);
assert_eq!(sum, 3);
assert!(sum > 0);
log(sum);

// After
let sum = add(1, 2);

assert_eq!(sum, 3);
assert!(sum > 0);

log(sum);
```

- An assertion is a macro statement whose name starts with `assert` or `debug_assert`,
  such as `assert!`, `assert_eq!`, `assert_ne!`, `debug_assert!` and `assert_matches!`.
- Assertions form one run whatever their names, so `assert_eq!` and `assert!` stand together.
- A `let _ = assert_…!(…);` counts as an assertion too.
- A lone assertion stays tight.
- A `let` on its own directly above a run, and a gap a multi-line statement asks for, are read as
  [How a run ends](../../../rust/docs/Rule-map.md#how-a-run-ends) says.
- A comment directly above an assertion moves with it, so the blank line goes above the comment.
- `rustfmt` keeps one blank line between statements and adds none, so it keeps the fix.

## C# counterpart

[ZA0005 - Separate assertion runs](../../csharp/rules/ZA0005-Separate-assertion-runs.md).

## Python counterpart

[ZA3005 - separate-assertion-runs](../../python/rules/ZA3005-separate-assertion-runs.md).

## JS counterpart

[`separate-assertion-runs`](../../js/rules/separate-assertion-runs.md).

## Lua counterpart

[`separate-assertion-runs`](../../lua/rules/separate-assertion-runs.md).
