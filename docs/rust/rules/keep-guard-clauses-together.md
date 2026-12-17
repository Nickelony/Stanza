# keep-guard-clauses-together

**Level: opt-in.**
Removes the blank lines between two neighboring guard clauses, so a chain of guards reads as one.

```rust
// Before
load();

let Some(order) = order else {
    return;
};

if order.shipped {
    return;
}

send(order);

// After
load();

let Some(order) = order else {
    return;
};
if order.shipped {
    return;
}

send(order);
```

- A guard is what [`separate-guard-clauses`](separate-guard-clauses.md) reads as one:
  a `let … else`, or an `if` with no `else` whose body is one `return`, `break` or `continue`,
  or one `panic!`, `unreachable!`, `todo!` or `unimplemented!`.
- An `if` with an `else`, or with two statements in its body, is no guard, so the blank line beside it stays.
- Two guards anywhere in a block are a chain, not only the guards that open it.
- A comment between the two, a trailing comment included, keeps the blank line.
- The rule wins the gaps it judges, so [`separate-multi-line-constructs`](separate-multi-line-constructs.md) asks for none of them.
  The gaps above and below the chain belong to the other rules.
  A blank line another rule asks for inside the group goes above the group instead, as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- `rustfmt` adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0057 - Keep guard clauses together](../../csharp/rules/ZA0057-Keep-guard-clauses-together.md).

## Python counterpart

[ZA3057 - keep-guard-clauses-together](../../python/rules/ZA3057-keep-guard-clauses-together.md).

## JS counterpart

[`keep-guard-clauses-together`](../../js/rules/keep-guard-clauses-together.md).

## Lua counterpart

[`keep-guard-clauses-together`](../../lua/rules/keep-guard-clauses-together.md).
