# remove-empty-regions

**Level: stanza.**
Removes a region that holds nothing but whitespace or further empty regions, together with its two markers.

```ts
// Before
const total = 1;

// #region Fields
// #endregion

const sum = 2;

// After
const total = 1;

const sum = 2;
```

- A region that holds a comment or code is left alone.
- A region whose nested region holds code is left alone.
- Nested empty regions, and empty regions separated only by blank lines, form one run.
  One report removes the whole run.
- The blank lines around the run go with it;
  one stays only if a blank line stood beside the run and a line remains on both sides.
  No blank line stays right below an opening of a block or right above its closing.
- An unmatched marker is not a region and stays.
- A region that an `eslint-disable` comment silences at the first marker of its run stays with that run,
  and [`separate-region-markers`](separate-region-markers.md) pads its markers like those of any other region.
- While this rule is on, [`separate-region-markers`](separate-region-markers.md) judges a marker beside an empty region as if the region were gone,
  and this fix writes the blank line that marker needs.
  A rule that keeps the two units together removes the blank line this rule would keep, in the same pass.
- While this rule is on, [`separate-suppression-blocks`](separate-suppression-blocks.md) judges a suppression comment beside an empty region as if the region were gone,
  and while [`remove-suppression-block-padding`](remove-suppression-block-padding.md) is on, no blank line stays in its place directly inside a tight suppression block.
- Between a JSDoc block and its declaration, while [`keep-jsdoc-block-with-declaration`](keep-jsdoc-block-with-declaration.md) is on,
  this fix keeps no blank line, so the block meets its declaration in one pass.
- Beside an empty region with no comment below it, a rule that writes into the removed lines,
  such as [`separate-multi-line-constructs`](separate-multi-line-constructs.md), waits for the next pass.

## C# counterpart

[ZA0407 - Remove empty regions](../../csharp/rules/ZA0407-Remove-empty-regions.md).

## Python counterpart

[ZA3407 - remove-empty-regions](../../python/rules/ZA3407-remove-empty-regions.md), which removes a `# region` comment pair that holds nothing but whitespace.

## Rust counterpart

[`remove-empty-regions`](../../rust/rules/remove-empty-regions.md).

## Lua counterpart

[`remove-empty-regions`](../../lua/rules/remove-empty-regions.md).
