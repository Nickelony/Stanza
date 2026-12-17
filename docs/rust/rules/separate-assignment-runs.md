# separate-assignment-runs

**Level: stanza.**
Separates a run of two or more neighboring assignments from the statements beside it,
so the lines that set state read apart from the calls around them.

```rust
// Before
let zero = 0;
state.count = zero;
state.total += 1;
log(state);

// After
let zero = 0;

state.count = zero;
state.total += 1;

log(state);
```

- An assignment is a statement that uses `=` or a compound operator such as `+=` or `<<=`.
- A right side that awaits or calls still reads as an assignment, so `data = load().await;` joins the run.
- A `let` is no assignment, and [`separate-declaration-runs`](separate-declaration-runs.md) judges it.
- A lone assignment stays tight.
- A `let` on its own directly above a run, and a gap a multi-line statement asks for, are read as
  [How a run ends](../../../rust/docs/Rule-map.md#how-a-run-ends) says.
- `rustfmt` keeps one blank line between statements and adds none, so it keeps the fix.

## C# counterpart

[ZA0009 - Separate assignment runs](../../csharp/rules/ZA0009-Separate-assignment-runs.md).

## Python counterpart

[ZA3009 - separate-assignment-runs](../../python/rules/ZA3009-separate-assignment-runs.md).

## JS counterpart

[`separate-assignment-runs`](../../js/rules/separate-assignment-runs.md).

## Lua counterpart

[`separate-assignment-runs`](../../lua/rules/separate-assignment-runs.md).
