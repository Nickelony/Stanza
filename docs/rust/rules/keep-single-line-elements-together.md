# keep-single-line-elements-together

**Level: stanza.**
Removes the blank lines between two elements of a list that each fit on one line.

```rust
// Before
let origin = Point {
    x: 0,

    y: 0,
};

// After
let origin = Point {
    x: 0,
    y: 0,
};
```

- The lists are the fields of a struct literal, the elements of an array, the arguments of a call and the parameters of a function or closure.
  A tuple struct is built with a call, so its fields are arguments.
- A gap beside an element that spans several lines is left alone.
- If a comment sits in the gap, the rule reports nothing, and the gap stays as written.
- A repeat array, `[value; count]`, holds no list, and the arguments of a macro such as `vec!` are a token tree, so the rule leaves both alone.
- `rustfmt` keeps a blank line between the fields of a struct literal and between parameters on several lines, so the rule has work after it.
  It removes the blank lines between arguments and array elements itself.

## C# counterpart

The rule folds four C# rules:
[ZA0133 - Keep single-line initializer members together](../../csharp/rules/ZA0133-Keep-single-line-initializer-members-together.md),
[ZA0143 - Keep single-line collection elements together](../../csharp/rules/ZA0143-Keep-single-line-collection-elements-together.md),
[ZA0153 - Keep single-line arguments together](../../csharp/rules/ZA0153-Keep-single-line-arguments-together.md) and
[ZA0163 - Keep single-line parameters together](../../csharp/rules/ZA0163-Keep-single-line-parameters-together.md).

## Python counterpart

[ZA3143 - keep-single-line-collection-elements-together](../../python/rules/ZA3143-keep-single-line-collection-elements-together.md),
[ZA3153 - keep-single-line-arguments-together](../../python/rules/ZA3153-keep-single-line-arguments-together.md)
and [ZA3163 - keep-single-line-parameters-together](../../python/rules/ZA3163-keep-single-line-parameters-together.md), which this one rule covers.

## JS counterpart

[`keep-single-line-object-members-together`](../../js/rules/keep-single-line-object-members-together.md),
[`keep-single-line-array-elements-together`](../../js/rules/keep-single-line-array-elements-together.md),
[`keep-single-line-arguments-together`](../../js/rules/keep-single-line-arguments-together.md)
and [`keep-single-line-parameters-together`](../../js/rules/keep-single-line-parameters-together.md).

## Lua counterpart

[`keep-single-line-elements-together`](../../lua/rules/keep-single-line-elements-together.md).
