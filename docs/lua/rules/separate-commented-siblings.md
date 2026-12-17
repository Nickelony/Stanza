# separate-commented-siblings

**Level: stanza.**
Adds a blank line above a plain comment that leads a single-line statement, so a comment introduces a group.

```lua
-- Before
local a = 1
-- The sizes.
local width = 2
local height = 3

-- After
local a = 1

-- The sizes.
local width = 2
local height = 3
```

- The rule asks for the gap only when both neighbors span one line, because [`separate-multi-line-constructs`](separate-multi-line-constructs.md) owns the others.
- A plain comment is a `--` or `--[[ ]]` comment. A `---` doc comment documents its statement and leads no group.
- Several plain comments can share a line, as in `--[[ a ]] --[[ b ]]`. The blank line goes above them.
- A run of comments that holds a doc comment belongs to [`separate-documented-siblings`](separate-documented-siblings.md),
  so this rule leaves it alone, whether or not that rule is on.
- A comment that speaks to a tool, one of those [`separate-file-header`](separate-file-header.md) lists, leads no group.
- A paired `--#region` or `--#endregion` marker is a unit of its own, which [`separate-region-markers`](separate-region-markers.md) judges.
- A comment separated from the statement below by a blank line is not leading it.
- A plain comment can lead a group even between two [guards](separate-guard-clauses.md) that open a block.
- The rule judges the statements of a block and of the file. The fields of a table keep their comments tight.
- StyLua keeps the blank line and adds none, so it keeps the fix.

## C# counterpart

[ZA0016 - Separate a commented sibling](../../csharp/rules/ZA0016-Separate-a-commented-sibling.md).

## Python counterpart

[ZA3016 - separate-commented-siblings](../../python/rules/ZA3016-separate-commented-siblings.md).

## JS counterpart

[`separate-commented-siblings`](../../js/rules/separate-commented-siblings.md).

## Rust counterpart

[`separate-commented-siblings`](../../rust/rules/separate-commented-siblings.md).
