# separate-region-markers

**Level: stanza.**
Writes a blank line on each side of a `--#region` or a `--#endregion` comment,
except beside the keyword of a block, another marker or a suppression comment.

```lua
-- Before
local limit = 3
--#region Helpers
local function clamp(value)
  return math.min(value, limit)
end
--#endregion
return clamp

-- After
local limit = 3

--#region Helpers

local function clamp(value)
  return math.min(value, limit)
end

--#endregion

return clamp
```

- A marker is a `--` comment that stands alone on its line and reads `#region` or `#endregion`, with spaces before the `#` allowed.
  VS Code folds the same comments. A doc comment, a long comment and a marker that trails code are not markers.
- The rule judges the markers that pair: each `#endregion` closes the innermost open `#region`,
  so an opening marker with no closing one is left alone.
- A marker stands between the statements of a block, as a sibling of the statements around it.
  A marker between the fields of a table, inside a statement or between a doc comment and its statement is left alone, and so is its partner.
- A [StyLua ignore range](../Working-with-StyLua.md#what-stylua-keeps-and-the-rules-honor) that holds a statement protects each marker in it
  and its partner, even when a long comment opens the range or the range has no end comment.
- A marker directly below the keyword that opens a block gets no blank line above it,
  and one directly above `end`, `else`, `elseif` or `until` gets none below it.
- A marker beside another marker or beside a `stylua: ignore` comment gets no blank line, so the two markers of an empty region stay tight.
- A comment directly above a marker moves with it, so the blank line goes above the comment.
- The rule is first in the owner order of the rules that add a blank line, so it owns every gap beside a paired marker.
- While [`remove-empty-regions`](remove-empty-regions.md) is on, a marker of an empty region is judged after the region is gone.
- StyLua keeps the blank lines and adds none, so it keeps the fix.

## Options

| Key | Default | Effect |
| --- | --- | --- |
| `region-padding` | `"padded"` | `"padded"` writes a blank line inside a region, below `--#region` and above `--#endregion`. `"tight"` writes only the ones outside it, and no other rule writes or gathers a blank line in those two places. |

With `"tight"`, the example writes no blank line below `--#region Helpers` or above `--#endregion`,
and no other rule writes one there either, such as the blank line above a multi-line statement or below a run.
A blank line in those places stays as written under either value, though a keeping rule still removes one,
and `collapse-extra-blank-lines` still cuts a run of two or more to one.
[`--region-padding`](../Configuration.md#command-line) sets the key for one run.

## C# counterpart

[ZA0401 - Separate a region marker](../../csharp/rules/ZA0401-Separate-a-region-marker.md),
whose padding setting is [`stanza_region_padding`](../../csharp/options/stanza_region_padding.md).
C# also has [ZA0404](../../csharp/rules/ZA0404-Remove-directive-block-padding.md), which removes the blank lines inside a `tight` region.
No Lua rule does.

## Python counterpart

[ZA3401 - separate-region-markers](../../python/rules/ZA3401-separate-region-markers.md),
whose padding setting is its `region-padding` key, with the same two values.

## JS counterpart

[`separate-region-markers`](../../js/rules/separate-region-markers.md),
whose padding setting is its `regionPadding` option, with the same two values.

## Rust counterpart

[`separate-region-markers`](../../rust/rules/separate-region-markers.md),
whose padding setting is its `region-padding` key, with the same two values.
