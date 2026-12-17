# keep-single-line-elements-together

**Level: stanza.**
Removes the blank lines between two single-line fields of a table constructor, or two single-line arguments of a call.

```lua
-- Before
local point = {
  x = 1,

  y = 2,
}

-- After
local point = {
  x = 1,
  y = 2,
}
```

- A field may be `name = value`, `[key] = value` or a bare value. The arguments are those inside the parentheses of a call.
- A blank line beside a field or an argument that spans lines stays.
- A gap that holds a comment stays as written.
- A table or a call inside a statement marked `-- stylua: ignore` or inside a `stylua: ignore` block is left alone.
- StyLua keeps a single blank line between fields and adds none, so it keeps the fix.

## C# counterpart

The rule folds three C# rules:
[ZA0133 - Keep single-line initializer members together](../../csharp/rules/ZA0133-Keep-single-line-initializer-members-together.md),
[ZA0143 - Keep single-line collection elements together](../../csharp/rules/ZA0143-Keep-single-line-collection-elements-together.md) and
[ZA0153 - Keep single-line arguments together](../../csharp/rules/ZA0153-Keep-single-line-arguments-together.md).

## Python counterpart

[ZA3143 - keep-single-line-collection-elements-together](../../python/rules/ZA3143-keep-single-line-collection-elements-together.md)
and [ZA3153 - keep-single-line-arguments-together](../../python/rules/ZA3153-keep-single-line-arguments-together.md), which this one rule covers.

## JS counterpart

[`keep-single-line-object-members-together`](../../js/rules/keep-single-line-object-members-together.md),
[`keep-single-line-array-elements-together`](../../js/rules/keep-single-line-array-elements-together.md)
and [`keep-single-line-arguments-together`](../../js/rules/keep-single-line-arguments-together.md).

## Rust counterpart

[`keep-single-line-elements-together`](../../rust/rules/keep-single-line-elements-together.md).
