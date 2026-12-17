# remove-empty-regions

**Level: stanza.**
Removes a pair of region markers with nothing but blank lines between them, and the blank lines with them.

```lua
-- Before
local limit = 3

--#region Helpers

--#endregion

return limit

-- After
local limit = 3

return limit
```

- A region holds something when a statement or a comment stands between its markers, so such a region stays.
- Nested empty regions go in one fix, because a closing marker pairs with the innermost open one.
- Only paired markers between the statements of a block count, as [`separate-region-markers`](separate-region-markers.md) reads them.
  A region inside a `stylua: ignore` block or a table is left alone.
- A `-- stanza: ignore remove-empty-regions` or `-- stanza: ignore` on the opening marker or in the comments directly above it keeps that region.
  A paired marker ends the run of comments. An unmatched closing marker leaves it intact.
- The rule removes lines, so it is first in the owner order.
- StyLua leaves comments where they stand, so it never writes the region back.

## C# counterpart

[ZA0407 - Remove empty regions](../../csharp/rules/ZA0407-Remove-empty-regions.md).

## Python counterpart

[ZA3407 - remove-empty-regions](../../python/rules/ZA3407-remove-empty-regions.md).

## JS counterpart

[`remove-empty-regions`](../../js/rules/remove-empty-regions.md).

## Rust counterpart

[`remove-empty-regions`](../../rust/rules/remove-empty-regions.md).
