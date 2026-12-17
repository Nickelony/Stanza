# remove-suppression-block-padding

**Level: stanza.**
Removes the blank lines directly inside a `stylua: ignore` block, below the opening comment and above the closing one.

```lua
-- Before
-- stylua: ignore start

local grid = { 1, 0,
               0, 1 }

-- stylua: ignore end

-- After
-- stylua: ignore start
local grid = { 1, 0,
               0, 1 }
-- stylua: ignore end
```

- A block is a pair that [`separate-suppression-blocks`](separate-suppression-blocks.md) reads, and an unpaired comment keeps its gaps.
- The rule removes the blank lines whether or not `separate-suppression-blocks` is on.
- A gap that holds another comment stays as written.
- The blank lines between the statements inside the block stay, as StyLua leaves them.
- The blank lines outside the block belong to `separate-suppression-blocks`.
- StyLua keeps the gaps inside the block as written, so it never writes the blank lines back.

## C# counterpart

[ZA0404 - Remove directive block padding](../../csharp/rules/ZA0404-Remove-directive-block-padding.md),
which also removes the blank lines inside a `tight` region or conditional block. Lua Stanza removes none inside a region.

## Python counterpart

[ZA3404 - remove-suppression-block-padding](../../python/rules/ZA3404-remove-suppression-block-padding.md).

## JS counterpart

[`remove-suppression-block-padding`](../../js/rules/remove-suppression-block-padding.md).

## Rust counterpart

None. Rust has no suppression block.
