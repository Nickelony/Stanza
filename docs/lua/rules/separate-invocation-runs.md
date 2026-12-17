# separate-invocation-runs

**Level: stanza.**
Separates a run of two or more calls to one function from the statements beside it.

```lua
-- Before
local limit = 3
log("start")
log("limit", limit)
run(limit)

-- After
local limit = 3

log("start")
log("limit", limit)

run(limit)
```

- A call is a statement that calls a function, `f{...}` and `f"..."` included.
- Two calls are of one run when they call the same path, read without arguments: `log`, `vim.keymap.set`, `M:emit` or `items[]:close`.
  `M.emit` and `M:emit` are different paths.
- An `assert` call belongs to [`separate-assertion-runs`](separate-assertion-runs.md), and a bare `require` at the top of a file to
  [`separate-import-section`](separate-import-section.md).
- A lone call stays tight against the statement below it, unless that statement starts a run of another rule.
- A `local` on its own directly above a run, and a gap a multi-line statement asks for, are read as
  [How a run ends](../../../rust/docs/Rule-map.md#how-a-run-ends) says.
- A comment directly above a call moves with it, so the blank line goes above the comment.
- `-- stylua: ignore` keeps the lines inside the marked statement as written, and the gap above it is still judged.
- StyLua keeps one blank line between statements and adds none, so this rule never fights it.

## C# counterpart

[ZA0004 - Separate invocation runs](../../csharp/rules/ZA0004-Separate-invocation-runs.md).

## Python counterpart

[ZA3004 - separate-invocation-runs](../../python/rules/ZA3004-separate-invocation-runs.md).

## JS counterpart

[`separate-invocation-runs`](../../js/rules/separate-invocation-runs.md).

## Rust counterpart

[`separate-invocation-runs`](../../rust/rules/separate-invocation-runs.md).
