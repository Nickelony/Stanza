# ZA3401 - separate-region-markers

**Level: stanza.**
Writes a blank line on each side of a `# region` or a `# endregion` comment,
except below the header of a block, or beside another marker.

```python
# Before
import os
# region Names
A = 1
B = 2
# endregion
C = 3

# After
import os

# region Names

A = 1
B = 2

# endregion

C = 3
```

```python
# Before - a marker that opens a body gets no blank line above it
def f():
    # region Names
    a = 1
    # endregion
    return a

# After
def f():
    # region Names

    a = 1

    # endregion

    return a

# Unchanged - two markers beside each other stay tight
import os

# region Names
# endregion Names

C = 3
```

- A marker is a comment on a line of its own that starts with `region` or `endregion` after the `#`, with or without a space.
  VS Code folds the same comments.
  A comment that trails code and text in a string are not markers.
- The rule judges the markers that pair: each `# endregion` closes the innermost open `# region`,
  so an opening marker with no closing one is left alone.
- A marker that pairs with none is an ordinary comment, so it moves with a paired marker below it and the blank line goes above it.
- A marker beside another marker gets no blank line, so the two markers of an empty region stay tight.
- A marker beside the opening or closing comment of a [suppression block](ZA3403-separate-suppression-blocks.md) gets none either,
  and a blank line already there stays as written, as `ZA0401` leaves a gap beside another directive.
  A suppression comment that pairs with none is an ordinary comment, so it moves with the marker.
- A marker directly below the header of a block gets no blank line above it, because no unit stands there.
  [`ZA3203`](ZA3203-remove-block-padding.md) removes one.
  A marker between the `case` clauses of a `match` is judged as one between statements.
- A marker at the end of a block gets a blank line above it and none below it, because the blank line below belongs to the code after the block.
  Before a clause keyword such as `else:` or `except`, the gap below belongs to [`ZA3201`](ZA3201-separate-clause-keywords.md) and [`ZA3202`](ZA3202-keep-clause-keywords-adjacent.md).
- A comment directly above a marker moves with it, so the blank line goes above the comment.
- A marker at the start of a file gets no blank line above it, and one at the end gets none below it.
- A gap beside a function or a class is left to the formatter, so only a marker inside the body above it is padded.
- If either marker falls inside a [formatter region](../../../py/docs/Quirks.md#comments) or opens one,
  the marker rules leave the pair alone.
  The `# fmt: off` and `# fmt: on` of a block only mark its edges, so a marker in a gap beside them is padded as in any other gap.
- A marker right below the docstring of a function gets no blank line above it, because pydocstyle `D202` forbids one there.
  It still gets the one below, and [`ZA3801`](ZA3801-separate-docstring-from-body.md) writes the one above while it owns the gap.
- The rule writes only the lines named here.
  [`ZA3016`](ZA3016-separate-commented-siblings.md) asks for no blank line in a gap that holds a paired marker while this rule is on.
  Turn this rule off to give those gaps back.
- Another rule still writes its own blank line elsewhere in such a gap, and where two rules want one line this rule's stands.
- While [`ZA3407`](ZA3407-remove-empty-regions.md) is on, a marker beside an empty region is judged as if the region were gone.
- An empty region that a `# noqa: ZA3407` comment keeps from [`ZA3407`](ZA3407-remove-empty-regions.md) is padded like any other:
  a blank line goes above its `# region` and below its `# endregion`, and none between the two markers.

## Options

| Key | Default | Effect |
| --- | --- | --- |
| `region-padding` | `"padded"` | `"padded"` writes a blank line inside a region, below `# region` and above `# endregion`. `"tight"` writes only the ones outside it. |

With `"tight"`, the first example writes no blank line below `# region Names` or above `# endregion`,
and a blank line inside a region stays as written under either value.

## C# counterpart

[ZA0401 - Separate a region marker](../../csharp/rules/ZA0401-Separate-a-region-marker.md),
whose padding setting is [`stanza_region_padding`](../../csharp/options/stanza_region_padding.md).
C# also has [ZA0404](../../csharp/rules/ZA0404-Remove-directive-block-padding.md), which removes the blank lines inside a `tight` region.
No Python rule does: [`ZA3404`](ZA3404-remove-suppression-block-padding.md) removes them inside a suppression block only.

## JS counterpart

[`separate-region-markers`](../../js/rules/separate-region-markers.md),
whose padding setting is its `regionPadding` option, with the same two values.

## Rust counterpart

[`separate-region-markers`](../../rust/rules/separate-region-markers.md),
whose padding setting is its `region-padding` key, with the same two values.

## Lua counterpart

[`separate-region-markers`](../../lua/rules/separate-region-markers.md),
whose padding setting is its `region-padding` key, with the same two values.
