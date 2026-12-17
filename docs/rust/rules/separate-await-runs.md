# separate-await-runs

**Level: stanza.**
Separates a run of two or more neighboring `.await` statements from the statements beside it.

```rust
// Before
let started = now();
store.save().await;
store.flush().await;
log(started);

// After
let started = now();

store.save().await;
store.flush().await;

log(started);
```

- An `.await` statement is an expression statement that awaits, such as `store.save().await;`.
  Its callee does not matter, so awaits of different calls form one run.
- A `?` or parentheses around the await change nothing, so `store.save().await?;` is an `.await` statement too.
- `let data = load().await;` is a `let`, and `data = load().await;` an assignment, so this rule leaves both.
- An awaited call joins no run of [`separate-invocation-runs`](separate-invocation-runs.md), whether or not this rule is on.
- A lone `.await` statement stays tight.
- A `let` on its own directly above a run, and a gap a multi-line statement asks for, are read as
  [How a run ends](../../../rust/docs/Rule-map.md#how-a-run-ends) says.
- `rustfmt` keeps one blank line between statements and adds none, so it keeps the fix.

## C# counterpart

[ZA0006 - Separate await runs](../../csharp/rules/ZA0006-Separate-await-runs.md).

## Python counterpart

[ZA3006 - separate-await-runs](../../python/rules/ZA3006-separate-await-runs.md).

## JS counterpart

[`separate-await-runs`](../../js/rules/separate-await-runs.md).
