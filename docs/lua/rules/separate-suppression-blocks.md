# separate-suppression-blocks

**Level: stanza.**
Writes a blank line above the comment that opens a `stylua: ignore` block and below the comment that closes it.

```lua
-- Before
local options = load()
-- stylua: ignore start
local legacy   = options.old
-- stylua: ignore end
apply(legacy)

-- After
local options = load()

-- stylua: ignore start
local legacy   = options.old
-- stylua: ignore end

apply(legacy)
```

- A block opens at a `-- stylua: ignore start` line comment and closes at the next `-- stylua: ignore end` in the same block of code,
  with at least one statement between them. Both comments stand alone on their lines.
- An unpaired comment is no block and stays as written, and so is a pair with no statement between them.
- An unpaired `-- stylua: ignore end` directly below the end comment of a block stays with it, so a blank line goes below both.
  A long comment such as `--[[ stylua: ignore start ]]` is honored as StyLua honors it, but opens no block.
- A comment directly above the opening comment moves with it, so the blank line goes above that comment.
- No blank line goes between the comment of a block and a paired region marker or the comment of another block.
- A block directly below the keyword that opens a block of code gets no blank line above it,
  and one directly above its closing keyword gets none below it.
- A rule that writes a blank line below the last statement of the block writes it below the closing comment, outside the block.
- The rule writes no blank line inside the block, so there is no padding setting:
  [`remove-suppression-block-padding`](remove-suppression-block-padding.md) keeps the block tight.
- StyLua keeps the blank lines around the block, so it keeps the fix.

## C# counterpart

[ZA0403 - Separate a suppression block](../../csharp/rules/ZA0403-Separate-a-suppression-block.md),
whose padding setting has no Lua counterpart.

## Python counterpart

[ZA3403 - separate-suppression-blocks](../../python/rules/ZA3403-separate-suppression-blocks.md).

## JS counterpart

[`separate-suppression-blocks`](../../js/rules/separate-suppression-blocks.md).

## Rust counterpart

None. Rust has no suppression block, because `#[allow]` and `#[rustfmt::skip]` are attributes.
