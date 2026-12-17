# ZA3404 - remove-suppression-block-padding

**Level: stanza.**
Removes the blank lines directly inside a suppression block whose `suppression-block-padding` is `"tight"`,
below the opening comment and above the closing one.

```python
# Before
options = load()

# pylint: disable=protected-access

legacy = options._old_setting

# pylint: enable=protected-access

apply(legacy)

# After
options = load()

# pylint: disable=protected-access
legacy = options._old_setting
# pylint: enable=protected-access

apply(legacy)
```

- A block is a pair that [`ZA3403`](ZA3403-separate-suppression-blocks.md) reads, and an unpaired comment keeps its gaps.
- The rule reads only the setting, so it removes the blank lines whether or not `ZA3403` is on.
  With `"padded"` it removes nothing, and `ZA3403` writes those blank lines instead.
- A gap that holds another comment stays as written, a region marker included, as `ZA0404` leaves a gap beside another directive.
  An empty block stays as written too.
- While [`ZA3401`](ZA3401-separate-region-markers.md) is off, a blank line beside a region marker inside the block stays as written,
  beside the code or beside the opening or closing comment.
  Neither suppression rule writes it, but a fix run while they were off can.
- A gap beside a function or a class is left to the formatter.
  A closing comment below an import keeps its blank line too, because Black writes a blank line below the last import,
  and `ruff format` keeps it.
- Black and `ruff format` write back none of the blank lines this rule removes.
- Only the outer formatter block can lose padding. A nested `# fmt: off` keeps the blank lines below it.
- The blank lines outside the block stay, because `ZA3403` owns them.
- The other rules read a gap as this rule leaves it, so a blank line one of them writes above the block lands in the same fix run.
- While [`ZA3407`](ZA3407-remove-empty-regions.md) is on, an empty region directly inside a pylint block goes with no blank line in its place.

## C# counterpart

[ZA0404 - Remove directive block padding](../../csharp/rules/ZA0404-Remove-directive-block-padding.md),
which also removes the blank lines inside a `tight` region or conditional block. Python Stanza removes none inside a region.

## JS counterpart

[`remove-suppression-block-padding`](../../js/rules/remove-suppression-block-padding.md).

## Lua counterpart

[`remove-suppression-block-padding`](../../lua/rules/remove-suppression-block-padding.md).
