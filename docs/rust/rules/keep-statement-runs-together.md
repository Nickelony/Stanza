# keep-statement-runs-together

**Level: opt-in.**
Removes the blank lines inside a run of single-line statements that the enabled run rules read as one.

```rust
// Before
log("first");

log("second");

log("third");

// After
log("first");
log("second");
log("third");

// Unchanged - two sections of two statements each
log("first");
log("second");

log("third");
log("fourth");
```

- The rule has no list of kinds. It reads the runs of [`separate-declaration-runs`](separate-declaration-runs.md),
  [`separate-invocation-runs`](separate-invocation-runs.md), [`separate-assertion-runs`](separate-assertion-runs.md),
  [`separate-await-runs`](separate-await-runs.md), [`separate-assignment-runs`](separate-assignment-runs.md)
  and [`separate-local-function-runs`](separate-local-function-runs.md) that are on, so a project picks the kinds by turning them on.
- A `let` and a `let mut` are two runs, as `separate-declaration-runs` reads them.
- The rule removes a blank line only between two single-line statements with no comment between them.
  A comment, a trailing comment or a multi-line statement ends the run.
- A blank line between two sections stays as written, a section being two statements or more of one run with no blank line between them.
  A lone statement beside a section joins it, and so do two lone statements.
  A lone statement between two sections keeps both its blank lines.
- The rule never removes a blank line another enabled rule asks for, so the blank lines around a run stay or are written.
- The rule judges the statements of a block. The items of a file, a `mod` or an `impl` belong to [`keep-member-runs-together`](keep-member-runs-together.md).
- A body of two statements belongs to [`keep-two-units-together`](keep-two-units-together.md) while that rule is on.
- `rustfmt` adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0055 - Keep a run of statements together](../../csharp/rules/ZA0055-Keep-a-run-of-statements-together.md).

## Python counterpart

[ZA3055 - keep-statement-runs-together](../../python/rules/ZA3055-keep-statement-runs-together.md).

## JS counterpart

[`keep-statement-runs-together`](../../js/rules/keep-statement-runs-together.md).

## Lua counterpart

[`keep-statement-runs-together`](../../lua/rules/keep-statement-runs-together.md).
