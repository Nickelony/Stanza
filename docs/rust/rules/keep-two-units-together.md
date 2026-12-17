# keep-two-units-together

**Level: stanza.**
Removes the blank line between the only two units of a body when each spans one line.

```rust
// Before
fn describe(data: &Data) -> String {
    let result = give_result(data);

    result.to_string()
}

// After
fn describe(data: &Data) -> String {
    let result = give_result(data);
    result.to_string()
}
```

- With only two units, neither has a neighbor outside the pair to be separated from, so the blank line present is padding.
- While this rule is on at the gap, no rule that adds a blank line takes it,
  so [`separate-guard-clauses`](separate-guard-clauses.md) leaves a guard and the one statement below it together.
  While a comment silences this rule there, the other rules judge the gap as usual.
- A body is a block, a file, a `mod`, an `impl`, a `trait`, an `extern` block,
  a `struct`, a tuple struct, a `union`, the fields of a variant, or an `enum`.
- A comment between the two units, a trailing comment included, keeps the blank line.
- A unit that spans several lines keeps the blank line, and an attribute on its own line makes its unit span several.
- The rule skips a body that holds a `use` declaration, a region marker, or, in a block, a nested `fn`,
  because it judges only two statements or members.
- `rustfmt` adds no blank line between statements or items, so it keeps the fix.

## C# counterpart

[ZA0054 - Keep the two units of a container together](../../csharp/rules/ZA0054-Keep-the-two-units-of-a-container-together.md).

## Python counterpart

[ZA3054 - keep-two-units-together](../../python/rules/ZA3054-keep-two-units-together.md).

## JS counterpart

[`keep-two-units-together`](../../js/rules/keep-two-units-together.md).

## Lua counterpart

[`keep-two-units-together`](../../lua/rules/keep-two-units-together.md).
