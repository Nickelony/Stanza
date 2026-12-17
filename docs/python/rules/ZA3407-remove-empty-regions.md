# ZA3407 - remove-empty-regions

**Level: stanza.**
Removes a region that holds nothing but whitespace or further empty regions, together with its two markers.

```python
# Before
total = 1

# region Fields
# endregion

total = 2

# After
total = 1

total = 2

# Unchanged - a region that holds a comment stays
total = 1

# region Fields
# Nothing yet.
# endregion
```

- A region that holds a comment or code is left alone.
- A region whose nested region holds code is left alone.
- A region stays if it contains a marker that a [formatter region](../../../py/docs/Quirks.md#comments) protects,
  including a marker that turns formatting off.
- Nested empty regions, and empty regions separated only by blank lines, form one run.
  One finding removes the whole run.
- The blank lines around the run go with it;
  one stays only if a blank line stood beside the run, a line remains on both sides, and the line above is not a block header.
- Before a clause keyword such as `else:` or `elif`, the removal leaves the gap to
  [`ZA3202`](ZA3202-keep-clause-keywords-adjacent.md) and [`ZA3201`](ZA3201-separate-clause-keywords.md).
- The clause rules `ZA3201` and `ZA3202` settle the gap in the same pass when the run is indented deeper than the clause keyword,
  and may wait for the next pass when it is indented no deeper.
- A `# noqa: ZA3407` comment on any line of a run, from its first marker to its last, silences the whole run, and it stays.
  [`ZA3401`](ZA3401-separate-region-markers.md) pads its markers like those of any other region.
- An unmatched marker is not a region and stays.
- While this rule is on, [`ZA3401`](ZA3401-separate-region-markers.md) judges a marker beside an empty region as if the region were gone,
  and [`ZA3403`](ZA3403-separate-suppression-blocks.md) judges a suppression comment beside one the same way.
  While [`ZA3404`](ZA3404-remove-suppression-block-padding.md) is on, no blank line stays in its place directly inside a tight suppression block.
- Beside an empty region, a rule that removes blank lines, such as `ZA3054`, `ZA3203` or `ZA3905`, settles the gap in the same pass,
  unless the run is indented less than the code around it.
- With no comment below the run, a rule that writes into the removed lines waits for the next pass.

## C# counterpart

[ZA0407 - Remove empty regions](../../csharp/rules/ZA0407-Remove-empty-regions.md).

## JS counterpart

[`remove-empty-regions`](../../js/rules/remove-empty-regions.md).

## Rust counterpart

[`remove-empty-regions`](../../rust/rules/remove-empty-regions.md).

## Lua counterpart

[`remove-empty-regions`](../../lua/rules/remove-empty-regions.md).
