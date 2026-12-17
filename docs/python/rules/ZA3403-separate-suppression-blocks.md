# ZA3403 - separate-suppression-blocks

**Level: stanza.**
Writes a blank line above the comment that opens a suppression block and below the comment that closes it,
except below the header of a block, or beside another marker or suppression comment.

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

```python
# Before - a fmt block that opens a body gets no blank line above it
def table():
    # fmt: off
    rows = [
        1, 0,
        0, 1,
    ]
    # fmt: on
    return rows

# After
def table():
    # fmt: off
    rows = [
        1, 0,
        0, 1,
    ]
    # fmt: on

    return rows
```

- A block opens and closes with a [formatter region](../../../py/docs/Quirks.md#comments),
  such as `# fmt: off` through the first `# fmt: on`.
- A block also opens at `# pylint: disable=...` and closes at the `# pylint: enable=...` of the same messages,
  whatever the order they are listed in. A note after the messages, such as `# pylint: disable=x  # legacy`, is allowed.
- Both comments stand alone on their lines, at the indent of the statements of one body.
  A line between them that continues a statement or sits inside a string that spans lines may stand at any indent.
- An unpaired comment is no block and stays as written.
  Such a comment is a `disable` that nothing enables, such as one at the top of a file, a `# fmt: off` with no `# fmt: on`,
  an `enable` of other messages, or one comment of a pair split across two bodies.
- A directive for the next line, such as `# pylint: disable-next=...`, opens no block.
- A comment directly above the opening comment moves with it, so the blank line goes above that comment.
- No blank line goes between the comment of a block and a paired region marker or the comment of another block,
  so a `# region` beside a block stays next to it whether or not [`ZA3401`](ZA3401-separate-region-markers.md) is on.
- While [`ZA3401`](ZA3401-separate-region-markers.md) is off, a `# region` directly above the opening comment moves with it.
- A block that opens a body gets no blank line above it, and a block that ends a body gets none below it.
- A gap beside a function or a class is left to the formatter.
- A pylint block keeps its gaps if either comment falls inside a formatter region.
  A marker inside the region stays next to the opening or closing comment even under `"padded"`.
- Black and `ruff format` keep the blank lines this rule writes.
- The start and the end of the file take no blank line.
- The opening comment of a paired block in the comments that open the file ends the file header above it,
  so [`ZA3022`](ZA3022-separate-file-header.md) writes its blank line above that comment.
- While this rule or [`ZA3404`](ZA3404-remove-suppression-block-padding.md) is on, a rule that writes a blank line above a comment
  below the closing comment writes it below the closing comment, outside the block.
  A paired `# endregion` directly below the closing comment stays with it, so the line goes below the marker.
- A line another rule wrote while `ZA3401` was off stays once it is on,
  below a closing comment, or below the `# endregion` held with it, as `ZA3401` leaves a gap beside a suppression comment as written.
- The rule writes only the lines named here, and where it and another rule want one line, this rule's stands.

## Options

| Key | Default | Effect |
| --- | --- | --- |
| `suppression-block-padding` | `"tight"` | `"padded"` also writes a blank line inside the block, below the opening comment and above the closing one. `"tight"` writes only the ones outside it. |

## C# counterpart

[ZA0403 - Separate a suppression block](../../csharp/rules/ZA0403-Separate-a-suppression-block.md),
whose padding setting is [`stanza_suppression_block_padding`](../../csharp/options/stanza_suppression_block_padding.md).

## JS counterpart

[`separate-suppression-blocks`](../../js/rules/separate-suppression-blocks.md).

## Lua counterpart

[`separate-suppression-blocks`](../../lua/rules/separate-suppression-blocks.md).
