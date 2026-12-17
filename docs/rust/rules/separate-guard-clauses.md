# separate-guard-clauses

**Level: stanza.**
Adds a blank line below the guard clauses that open a block, so the checks read apart from the work.

```rust
// Before
fn total(items: &[u32]) -> Option<u32> {
    if items.is_empty() {
        return None;
    }
    let Some(first) = items.first() else {
        return None;
    };
    let sum: u32 = items.iter().sum();
    Some(sum + first)
}

// After
fn total(items: &[u32]) -> Option<u32> {
    if items.is_empty() {
        return None;
    }
    let Some(first) = items.first() else {
        return None;
    };

    let sum: u32 = items.iter().sum();
    Some(sum + first)
}
```

- A guard is a `let … else`, or an `if` with no `else` whose block holds one statement that leaves it:
  a `return`, a `break`, a `continue`, or a `panic!`, `unreachable!`, `todo!` or `unimplemented!`.
- Only the guards that open the block count, so a guard below another statement gets no blank line from this rule.
- This rule adds a blank line only below the last guard.
  [`separate-commented-siblings`](separate-commented-siblings.md) can add one above a heading between single-line guards.
- A comment directly above the statement below moves with it, so the blank line goes above the comment.
- `rustfmt` keeps one blank line between statements and adds none, so it keeps the fix.

## C# counterpart

[ZA0012 - Separate the guard clauses](../../csharp/rules/ZA0012-Separate-the-guard-clauses.md).

## Python counterpart

[ZA3012 - separate-guard-clauses](../../python/rules/ZA3012-separate-guard-clauses.md).

## JS counterpart

[`separate-guard-clauses`](../../js/rules/separate-guard-clauses.md).

## Lua counterpart

[`separate-guard-clauses`](../../lua/rules/separate-guard-clauses.md).
