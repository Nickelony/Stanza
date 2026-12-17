# separate-suppression-blocks

**Level: stanza.**
Writes a blank line above the comment that opens a suppression block and below the comment that closes it,
except beside a bracket, or beside another suppression comment or region marker.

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

- A block opens at an `/* eslint-disable */` block comment and closes at the `/* eslint-enable */` of the same rules,
  whatever the order they are listed in. An `eslint-enable` that names no rule closes an `eslint-disable` that names none.
  A `-- description` after the rules is allowed.
- Both comments stand alone on their lines, between the statements or the members of one body.
  A pair inside an argument list, an array or an object is no block.
- An unpaired comment is no block and stays as written.
  Such a comment is a `disable` that nothing enables, such as one at the top of a file,
  an `enable` of other rules, or one comment of a pair split across two bodies.
- A `//` comment opens no block, because ESLint reads `eslint-disable` and `eslint-enable` from block comments only.
  An `eslint-disable-next-line` or `eslint-disable-line` comment opens no block either.
- A comment directly above the opening comment moves with it, so the blank line goes above that comment.
- No blank line goes between the comment of a block and a paired region marker or the comment of another block,
  so a `// #region` beside a block stays next to it whether or not [`separate-region-markers`](separate-region-markers.md) is on.
- A blank line already between the two stays as written, because the region rule writes none beside a suppression comment either.
- While [`separate-region-markers`](separate-region-markers.md) is off, a `// #region` directly above the opening comment moves with it.
- A block directly below an opening bracket gets no blank line above it, and one directly above a closing bracket gets none below it.
- The start and the end of the file take no blank line.
- The opening comment of a paired block in the comments that open the file ends the file header above it,
  so [`separate-file-header`](separate-file-header.md) writes its blank line above that comment.
- The gap below the file header stays with the rules that judge it.
- While this rule or [`remove-suppression-block-padding`](remove-suppression-block-padding.md) is on, a rule that writes a blank line above a comment
  below the closing comment writes it below the closing comment, outside the block.
  A paired `// #endregion` directly below the closing comment stays with it, so the line goes below the marker.
- A line another rule wrote while `separate-region-markers` was off stays once it is on,
  below a closing comment, or below the `// #endregion` held with it, as the region rule leaves a gap beside a suppression comment as written.
- A blank line this rule writes counts as written for its gap, so [`separate-commented-siblings`](separate-commented-siblings.md)
  and the other rules that write a line above a comment ask for none there.
  Below a closing comment, only a line this rule writes there counts.
- Prettier keeps the blank lines this rule writes.
- An `/* eslint-disable */` that names no rule silences a report at its own line, this rule's included,
  so the report for the opening comment goes to the closing comment, and the fix still writes the line at the opening one.

## Settings

```js
export default [{ settings: { stanza: { suppressionBlockPadding: 'tight' } } }];
```

`suppressionBlockPadding` accepts `tight` or `padded`, with `tight` as its default.
`padded` also writes a blank line inside the block, below the opening comment and above the closing one, and `tight` writes only the ones outside it.
[`remove-suppression-block-padding`](remove-suppression-block-padding.md) reads the key too, and removes the blank lines inside a block only while it is `tight`.

## C# counterpart

[ZA0403 - Separate a suppression block](../../csharp/rules/ZA0403-Separate-a-suppression-block.md),
whose padding setting is [`stanza_suppression_block_padding`](../../csharp/options/stanza_suppression_block_padding.md).

## Python counterpart

[ZA3403 - separate-suppression-blocks](../../python/rules/ZA3403-separate-suppression-blocks.md),
whose padding setting is its `suppression-block-padding` key, with the same two values.

## Lua counterpart

[`separate-suppression-blocks`](../../lua/rules/separate-suppression-blocks.md).
