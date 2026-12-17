# separate-multi-line-elements

**Level: stanza.**
Adds a blank line between two elements of a list when either spans more than one line,
so a multi-line struct literal, closure or call stands apart from its neighbor.

```rust
// Before
let shape = Shape {
    name: "square",
    corners: Corners {
        top: 1,
        bottom: 2,
    },
};

// After
let shape = Shape {
    name: "square",

    corners: Corners {
        top: 1,
        bottom: 2,
    },
};
```

- The lists are the fields of a struct literal, the elements of an array, the arguments of a call and the parameters of a function or closure.
- The rule leaves two single-line elements as written, and elements that share a line.
- A comment directly above an element moves with it, so the blank line goes above the comment.
  A closing region marker stays with the element above it, so the blank line goes below the marker.
  An unmatched marker is a plain comment, so it moves with the element below.
- The attributes of an element move with it, with a blank line among them or not, so the blank line goes above the first of them.
- A pattern, such as `let Point { x, y } = point;`, and the arguments of a macro are not judged.
- [`keep-single-line-elements-together`](keep-single-line-elements-together.md) removes the blank line between two single-line elements.
- `rustfmt` keeps the blank line between the fields of a struct literal and between parameters on several lines.
  It removes the blank lines between arguments and array elements, so it undoes the fix there.
  [`stanza-rs format`](../Working-with-rustfmt.md#the-format-command) writes the blank line back after `rustfmt`,
  and `cargo fmt --check` reports it.

## C# counterpart

The rule folds four C# rules:
[ZA0131 - Separate multi-line initializer members](../../csharp/rules/ZA0131-Separate-multi-line-initializer-members.md),
[ZA0141 - Separate multi-line collection elements](../../csharp/rules/ZA0141-Separate-multi-line-collection-elements.md),
[ZA0151 - Separate multi-line arguments](../../csharp/rules/ZA0151-Separate-multi-line-arguments.md) and
[ZA0161 - Separate multi-line parameters](../../csharp/rules/ZA0161-Separate-multi-line-parameters.md).

## Python counterpart

[ZA3141 - separate-multi-line-collection-elements](../../python/rules/ZA3141-separate-multi-line-collection-elements.md),
[ZA3151 - separate-multi-line-arguments](../../python/rules/ZA3151-separate-multi-line-arguments.md)
and [ZA3161 - separate-multi-line-parameters](../../python/rules/ZA3161-separate-multi-line-parameters.md), which this one rule covers.

## JS counterpart

[`separate-multi-line-object-members`](../../js/rules/separate-multi-line-object-members.md),
[`separate-multi-line-array-elements`](../../js/rules/separate-multi-line-array-elements.md),
[`separate-multi-line-arguments`](../../js/rules/separate-multi-line-arguments.md)
and [`separate-multi-line-parameters`](../../js/rules/separate-multi-line-parameters.md).

## Lua counterpart

[`separate-multi-line-table-fields`](../../lua/rules/separate-multi-line-table-fields.md) for the fields of a table,
and the opt-in [`separate-multi-line-arguments`](../../lua/rules/separate-multi-line-arguments.md) for the arguments of a call.
