# remove-empty-regions

**Level: stanza.**
Removes a pair of region markers with nothing but blank lines between them.

```rust
// Before
fn total() -> u32 {
    let sum = 0;

    // #region Empty

    // #endregion

    sum
}

// After
fn total() -> u32 {
    let sum = 0;

    sum
}
```

- A marker is read as [`separate-region-markers`](separate-region-markers.md) reads it.
- A region that holds a comment or code is left alone.
- A region that holds only empty regions goes with them in one pass, and so do neighboring empty regions with no blank line between them.
- When a blank line stands directly above the opening marker, the blank lines below the closing marker go too,
  so one blank line stays where the region stood.
  They also go when the marker stands directly below the opening brace or on the first line of the file.
- Those blank lines go when a comment stands below them as well, so a `// stanza: ignore` that leads the statement below never keeps two blank lines.
- A region that ends the file or a body takes the blank lines above it and below it,
  so the file ends, or the body closes, directly below the code above.
  So does a region with only removed regions and blank lines below it.
- A region with a comment below it ends neither the file nor the body, so it takes the blank lines below it as a region above a statement does.
  With blank lines on both sides, it takes all of them but one, as [`collapse-extra-blank-lines`](collapse-extra-blank-lines.md) would leave a hand's text.
- The file keeps or lacks a final line ending as it did.
  No rule judges the blank lines that end a file, so a hand that deletes such a region may leave some that this rule takes.
- An unmatched marker is not a region and stays.
- A comment directly above a removed region stays on its lines, and so do the blank lines below the closing marker,
  so the comment stands where it stood, as in Stanza for JS and Python.
- A region whose marker stands between fields, arms or elements, or between the doc comments or attributes of an item and the item, stays,
  as [`separate-region-markers`](separate-region-markers.md) says.
- A `// stanza: ignore` comment on the opening marker, or among the comments directly above it, keeps the region,
  whether it names this rule or names none, so the comment never ends up silencing the statement below.
- A paired marker ends the run of comments, so a comment above one opening marker keeps neither a nested region nor the next region.
  An unmatched closing marker counts as a plain comment and leaves the run intact.
- A bare `// stanza: ignore` above the opening marker still lets [`name-closing-region-marker`](name-closing-region-marker.md) name the closing marker,
  as a bare `eslint-disable-next-line` does in Stanza for JS.
- The other findings of the body that loses a region wait for the next pass, which judges the code without the region.
  A body with an empty region then settles as it does with the region deleted by hand, a comment above it included.
- `rustfmt` keeps comments as written, so the rule matters with it and without it.

## C# counterpart

[ZA0407 - Remove empty regions](../../csharp/rules/ZA0407-Remove-empty-regions.md).

## Python counterpart

[ZA3407 - remove-empty-regions](../../python/rules/ZA3407-remove-empty-regions.md).

## JS counterpart

[`remove-empty-regions`](../../js/rules/remove-empty-regions.md).

## Lua counterpart

[`remove-empty-regions`](../../lua/rules/remove-empty-regions.md).
