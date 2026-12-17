# keep-multi-line-match-arms-together

**Level: opt-in.**
Removes the blank lines between two arms of a `match` when either spans several lines.

```rust
// Before
match state {
    State::Pending => describe(
        state,
    ),

    State::Shipped => "shipped".to_string(),
}

// After
match state {
    State::Pending => describe(
        state,
    ),
    State::Shipped => "shipped".to_string(),
}
```

- The rule is the tight half of [`separate-multi-line-match-arms`](separate-multi-line-match-arms.md).
  Turn it on over a level and it owns the gaps it judges, so the separating half writes none of them.
- A comment between two arms keeps the blank line.
- A trailing comment on the arm above, as in `4 => w(), // note`, is not between them, so the rule removes the blank line below it,
  where the rules that keep statements together leave such a gap alone.
- The gap between two single-line arms belongs to [`keep-single-line-match-arms-together`](keep-single-line-match-arms-together.md).
- The arms of a `match` inside a macro body are a token tree, so the rule leaves them alone.
- `rustfmt` adds no blank line between arms, so it keeps the fix.

## C# counterpart

[ZA0122 - Keep multi-line switch expression arms together](../../csharp/rules/ZA0122-Keep-multi-line-switch-expression-arms-together.md).

## Python counterpart

None. A Python `match` is a statement whose cases hold blocks, and the nearest rule is [ZA3112 - keep-multi-line-cases-together](../../python/rules/ZA3112-keep-multi-line-cases-together.md).

## JS counterpart

None. JS has no switch expression, and the nearest rule is [`keep-multi-line-switch-cases-together`](../../js/rules/keep-multi-line-switch-cases-together.md), which judges the cases of a `switch` statement.
