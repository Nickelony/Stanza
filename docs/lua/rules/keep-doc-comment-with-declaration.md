# keep-doc-comment-with-declaration

**Level: minimal.**
Removes the blank lines between a doc comment and the statement or field it documents.

```lua
-- Before
--- Adds two numbers.
---@param a number
---@param b number

function M.add(a, b)
  return a + b
end

-- After
--- Adds two numbers.
---@param a number
---@param b number
function M.add(a, b)
  return a + b
end
```

- A doc comment opens with exactly `---`, with `---@` tags or without them.
  A `----` banner is a plain comment.
- A doc comment can follow a long comment on a line with no code, as in `--[[ note ]] --- docs`.
  The rule ignores `---` inside a long comment.
- A `---@meta` line marks the file and belongs to [`separate-file-header`](separate-file-header.md).
  A `---@cast` or a `---@diagnostic` line directs the checker at its own place, so it documents nothing.
- A run that defines a type with `---@class`, `---@alias` or `---@enum` and that a blank line parts from the statement below
  stands on its own, because LuaLS binds it to nothing. The rule leaves that gap as written,
  and the runs above such a run document nothing either.
- The rule judges the gap between the last run and the statement. A blank line between two runs stays.
- The doc comment of a file, which a blank line parts from the first statement, is part of the file header, so the rule leaves it.
- The fields of a table constructor are read too.
- `-- stylua: ignore` keeps the lines inside the marked statement as written, and the gap below its doc comment is still judged.
  The gap stays as written between statements or fields in a [StyLua ignore range](../Working-with-StyLua.md#what-stylua-keeps-and-the-rules-honor).
- StyLua keeps the gap as the rule leaves it, so it never writes the blank line back.

## C# counterpart

[ZA0905 - Keep a documentation comment with its declaration](../../csharp/rules/ZA0905-Keep-a-documentation-comment-with-its-declaration.md).

## Python counterpart

None. A docstring stands below its header, so [ZA3905 - keep-docstring-with-body](../../python/rules/ZA3905-keep-docstring-with-body.md) judges another gap.

## JS counterpart

[`keep-jsdoc-block-with-declaration`](../../js/rules/keep-jsdoc-block-with-declaration.md).

## Rust counterpart

[`keep-doc-comment-with-item`](../../rust/rules/keep-doc-comment-with-item.md).
