# separate-multi-line-constructs

**Level: stanza.**
Adds a blank line between a statement that spans more than one line and its neighbors.

```lua
-- Before
local order = load(id)
if order.closed then
  notify(order)
end
log(order)

-- After
local order = load(id)

if order.closed then
  notify(order)
end

log(order)
```

- A statement spans several lines when it is a block, a call, a table constructor or a chain that breaks across lines,
  or a long string that spans lines.
  An `if`, a `while`, a `for`, a `repeat`, a `do` and a function declaration are blocks.
- A comment directly above the statement moves with it, so the blank line goes above the comment.
- Statements that share a line stay joined.
- Every block with a statement is read, whatever opens it: a chunk, `do`, `then`, `else`, `repeat`, a function body or a loop.
- `-- stylua: ignore` keeps the marked statement as written, and the gap above it is still judged.
- StyLua keeps one blank line between statements and adds none, so this rule never fights it.

## C# counterpart

[ZA0001 - Separate multi-line constructs](../../csharp/rules/ZA0001-Separate-multi-line-constructs.md).

## Python counterpart

[ZA3001 - separate-multi-line-constructs](../../python/rules/ZA3001-separate-multi-line-constructs.md).

## JS counterpart

[`separate-multi-line-constructs`](../../js/rules/separate-multi-line-constructs.md).

## Rust counterpart

[`separate-multi-line-constructs`](../../rust/rules/separate-multi-line-constructs.md).
