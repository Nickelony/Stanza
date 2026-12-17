# keep-single-line-match-arms-together

**Level: stanza.**
Removes the blank lines between two arms of a `match` that each fit on one line.

```rust
// Before
match code {
    0 => "zero",

    1 => "one",
    _ => "many",
}

// After
match code {
    0 => "zero",
    1 => "one",
    _ => "many",
}
```

- An arm spans one line when its pattern, its guard and its value do. Its attributes count as part of it.
- A gap beside an arm that spans several lines is left alone.
- If a comment sits in the gap, the rule reports nothing, and the gap stays as written.
- A trailing comment on the arm above, as in `4 => w(), // note`, is not in the gap, so the rule removes the blank line below it,
  where the rules that keep statements together leave such a gap alone.
- The arms of a `match` inside a macro body are a token tree, so the rule leaves them alone.
- `rustfmt` keeps a blank line between two arms, so the rule has work after it.

## C# counterpart

[ZA0123 - Keep single-line switch expression arms together](../../csharp/rules/ZA0123-Keep-single-line-switch-expression-arms-together.md).

## Python counterpart

None. A Python `match` is a statement whose cases hold blocks, and the nearest rule is [ZA3113 - keep-single-line-cases-together](../../python/rules/ZA3113-keep-single-line-cases-together.md).

## JS counterpart

None. JS has no switch expression, and the nearest rule is [`keep-single-line-switch-cases-together`](../../js/rules/keep-single-line-switch-cases-together.md), which judges the cases of a `switch` statement.
