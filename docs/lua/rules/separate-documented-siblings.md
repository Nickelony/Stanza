# separate-documented-siblings

**Level: stanza.**
Adds a blank line above a doc comment that documents a single-line statement, when the statement above spans one line too.

```lua
-- Before
local retries = 5
--- The number of seconds to wait.
local timeout = 30

-- After
local retries = 5

--- The number of seconds to wait.
local timeout = 30
```

- A doc comment is what [`keep-doc-comment-with-declaration`](keep-doc-comment-with-declaration.md) reads as one:
  a run of `---` lines, not a `----` banner and not a `---@meta`, `---@cast` or `---@diagnostic` line.
- A doc comment can follow another comment on the same line, as in `--[[ a ]] --- b`.
  The rule ignores `---` inside a long comment.
- A run of comments that holds a doc comment moves with its statement, so the blank line goes above the whole run.
- A gap beside a statement that spans lines belongs to [`separate-multi-line-constructs`](separate-multi-line-constructs.md).
- The rule judges the statements of a block, not the fields of a table.
- `-- stylua: ignore` keeps the lines inside the marked statement as written, and the gap above it is still judged.
- StyLua keeps one blank line between statements and adds none, so this rule never fights it.

## C# counterpart

[ZA0015 - Separate a documented sibling](../../csharp/rules/ZA0015-Separate-a-documented-sibling.md).

## Python counterpart

None. A Python docstring sits in the body of its unit and not above it.

## JS counterpart

[`separate-documented-siblings`](../../js/rules/separate-documented-siblings.md).

## Rust counterpart

[`separate-documented-siblings`](../../rust/rules/separate-documented-siblings.md).
