# separate-region-markers

**Level: stanza.**
Writes a blank line on each side of a `// #region` or a `// #endregion` comment,
except beside a brace or another marker.

```rust
// Before
fn total(items: &[u32]) -> u32 {
    let mut sum = 0;
    // #region Loop
    for item in items {
        sum += item;
    }
    // #endregion
    sum
}

// After
fn total(items: &[u32]) -> u32 {
    let mut sum = 0;

    // #region Loop

    for item in items {
        sum += item;
    }

    // #endregion

    sum
}
```

- A marker is a `//` comment that stands alone on its line and starts with `region` or `endregion`, with or without the `#`.
  VS Code and RustRover fold the same comments.
- A doc comment, a `/* #region */` comment, a marker that trails code and a marker in a macro body are not markers.
- The rule judges the markers that pair: each `#endregion` closes the innermost open `#region`,
  so an opening marker with no closing one is left alone.
- A marker stands in the body of a file, a `mod`, an `impl`, a `trait`, an `extern` block or a block,
  as a sibling of the items or statements around it.
- A marker between the arms of a `match`, the fields of a `struct` or the elements of a list is left alone.
- So is a marker between the doc comments or attributes of an item and the item.
  Its partner is left alone too, so no rule pads, removes or renames that region.
- A marker beside another marker gets no blank line, so the two markers of an empty region stay tight.
- A marker directly below an opening brace gets no blank line above it, and one directly above a closing brace gets none below it.
- A comment directly above a marker moves with it, so the blank line goes above the comment.
- The rule is first in the owner order of the rules that add a blank line, so it owns every gap beside a paired marker.
- While [`remove-empty-regions`](remove-empty-regions.md) is on, a marker of an empty region is judged after the region is gone.
- Rust has no suppression block, because `#[allow]` and `#[rustfmt::skip]` are attributes, so no rule pads one.
- `rustfmt` keeps the blank lines and adds none, so it keeps the fix.

## Options

| Key | Default | Effect |
| --- | --- | --- |
| `region-padding` | `"padded"` | `"padded"` writes a blank line inside a region, below `// #region` and above `// #endregion`. `"tight"` writes only the ones outside it, and no other rule writes or gathers a blank line in those two places. |

With `"tight"`, the example writes no blank line below `// #region Loop` or above `// #endregion`,
and no other rule writes one there either, such as the blank line above a multi-line statement or below a run.
A blank line in those places stays as written under either value, though a keeping rule still removes one,
and `collapse-extra-blank-lines` still cuts a run of two or more to one.
[`--region-padding`](../Configuration.md#command-line) sets the key for one run.

## C# counterpart

[ZA0401 - Separate a region marker](../../csharp/rules/ZA0401-Separate-a-region-marker.md),
whose padding setting is [`stanza_region_padding`](../../csharp/options/stanza_region_padding.md).
C# also has [ZA0404](../../csharp/rules/ZA0404-Remove-directive-block-padding.md), which removes the blank lines inside a `tight` region.
No Rust rule does.

## Python counterpart

[ZA3401 - separate-region-markers](../../python/rules/ZA3401-separate-region-markers.md),
whose padding setting is its `region-padding` key, with the same two values.

## JS counterpart

[`separate-region-markers`](../../js/rules/separate-region-markers.md),
whose padding setting is its `regionPadding` option, with the same two values.

## Lua counterpart

[`separate-region-markers`](../../lua/rules/separate-region-markers.md),
whose padding setting is its `region-padding` key, with the same two values.
