# separate-declaration-runs

**Level: stanza.**
Separates a run of two or more neighboring `let` statements from the statements beside it.

```rust
// Before
let limit = 3;
let retries = 5;
log(limit);

// After
let limit = 3;
let retries = 5;

log(limit);
```

- A run is two or more `let` statements in a row in one block.
- An attribute on a `let`, such as `#[allow(unused_mut)]`, does not change its kind.
- A `let mut` is a kind apart from `let`, as `var` and `const` are in C#, so a run of each is set apart from the other.
- A `let … else` is a guard, which [`separate-guard-clauses`](separate-guard-clauses.md) judges, and no `let` of a run.
- A `let _ = f();` discards the value of a call, so it is a call of `f`, which [`separate-invocation-runs`](separate-invocation-runs.md) judges.
  A `let _ =` of any other value is a `let`.
- A lone `let` stays tight against the statement below it, unless that statement starts a run of another rule.
- A `let` on its own directly above a run, and a gap a multi-line statement asks for, are read as
  [How a run ends](../../../rust/docs/Rule-map.md#how-a-run-ends) says.
- A comment directly above a `let` moves with it, so the blank line goes above the comment.
- The statements of a macro body are no statements to the reader, so a `let` there forms no run.
- `#[rustfmt::skip]` keeps the lines inside the marked statement as written, and the gap above it is still judged.
- `rustfmt` keeps one blank line between statements and adds none, so this rule never fights it.

## C# counterpart

[ZA0002 - Separate declaration runs](../../csharp/rules/ZA0002-Separate-declaration-runs.md).

## Python counterpart

[ZA3002 - separate-declaration-runs](../../python/rules/ZA3002-separate-declaration-runs.md).

## JS counterpart

[`separate-declaration-runs`](../../js/rules/separate-declaration-runs.md).

## Lua counterpart

[`separate-declaration-runs`](../../lua/rules/separate-declaration-runs.md).
