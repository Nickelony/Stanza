# remove-suppression-block-padding

**Level: stanza.**
Removes the blank lines directly inside a suppression block while `suppressionBlockPadding` is `tight`,
below the opening comment and above the closing one.

The example enables `no-underscore-dangle` so ESLint keeps the suppression comments.

```ts
// Before
const options = load();

/* eslint-disable no-underscore-dangle */

const legacy = options._oldSetting;

/* eslint-enable no-underscore-dangle */

apply(legacy);

// After
const options = load();

/* eslint-disable no-underscore-dangle */
const legacy = options._oldSetting;
/* eslint-enable no-underscore-dangle */

apply(legacy);
```

- A block is a pair that [`separate-suppression-blocks`](separate-suppression-blocks.md) reads, and an unpaired comment keeps its gaps.
- The rule reads only the [`suppressionBlockPadding`](separate-suppression-blocks.md#settings) setting, so it removes the blank lines whether or not `separate-suppression-blocks` is on.
  With `padded` it removes nothing, and `separate-suppression-blocks` writes those blank lines instead.
- A gap that holds another comment stays as written, a region marker included, as `ZA0404` leaves a gap beside another directive.
  An empty block stays as written too.
- While [`separate-region-markers`](separate-region-markers.md) is off, a blank line beside a region marker inside the block stays as written,
  beside the code or beside the opening or closing comment.
  Neither suppression rule writes it, but a fix run while they were off can.
- The blank lines outside the block stay, because `separate-suppression-blocks` owns them.
- The other rules read a gap as this rule leaves it, so a blank line one of them writes above the block lands in the same fix run.
- Prettier writes back none of the blank lines this rule removes.
- While [`remove-empty-regions`](remove-empty-regions.md) is on, an empty region directly inside a block goes with no blank line in its place.
- An `/* eslint-disable */` that names no rule silences a report at its own line,
  so the report for the gap below it goes to the closing comment.

## C# counterpart

[ZA0404 - Remove directive block padding](../../csharp/rules/ZA0404-Remove-directive-block-padding.md),
which also removes the blank lines inside a `tight` region or conditional block. No JS rule removes them inside a region.

## Python counterpart

[ZA3404 - remove-suppression-block-padding](../../python/rules/ZA3404-remove-suppression-block-padding.md).

## Lua counterpart

[`remove-suppression-block-padding`](../../lua/rules/remove-suppression-block-padding.md).
