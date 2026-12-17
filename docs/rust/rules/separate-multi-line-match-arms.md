# separate-multi-line-match-arms

**Level: stanza.**
Separates an arm of a `match` that spans several lines from the arms beside it.

```rust
// Before
match code {
    0 => "zero",
    _ => {
        log(code);
        "many"
    }
}

// After
match code {
    0 => "zero",

    _ => {
        log(code);
        "many"
    }
}
```

- An arm spans several lines when its pattern, its guard or its value does. Its attributes count as part of it.
- A comment directly above an arm moves with it, so the blank line goes above the comment.
  A closing region marker stays with the arm above it, so the blank line goes below the marker.
  An unmatched marker is a plain comment, so it moves with the arm below.
- The attributes of an arm move with it, with a blank line among them or not, so the blank line goes above the first of them.
- The gap between two single-line arms belongs to [`keep-single-line-match-arms-together`](keep-single-line-match-arms-together.md).
- [`keep-multi-line-match-arms-together`](keep-multi-line-match-arms-together.md) is the tight half of this rule, and owns the gaps it judges while it is on.
- The arms of a `match` inside a macro body are a token tree, so the rule leaves them alone.
- `rustfmt` keeps a blank line between two arms and adds none, so it keeps the fix.

## C# counterpart

[ZA0121 - Separate multi-line switch expression arms](../../csharp/rules/ZA0121-Separate-multi-line-switch-expression-arms.md).

## Python counterpart

None. A Python `match` is a statement whose cases hold blocks, and the nearest rule is [ZA3111 - separate-multi-line-cases](../../python/rules/ZA3111-separate-multi-line-cases.md).

## JS counterpart

None. JS has no switch expression, and the nearest rule is [`separate-multi-line-switch-cases`](../../js/rules/separate-multi-line-switch-cases.md), which judges the cases of a `switch` statement.
