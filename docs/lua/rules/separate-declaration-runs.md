# separate-declaration-runs

**Level: stanza.**
Separates a run of two or more neighboring `local` statements from the statements beside it.

```lua
-- Before
local limit = 3
local retries = 5
log(limit)

-- After
local limit = 3
local retries = 5

log(limit)
```

- A run is two or more `local` statements in a row in one block.
- A `local` that holds only `require(...)` calls at the top level of the file is an import,
  which [`separate-import-section`](separate-import-section.md) judges, so it ends a run.
- `local function f` and `local f = function` declare a function, so neither is part of a run.
- A `local` with a `<close>` attribute is a kind of its own, the counterpart of a C# `using` declaration,
  so a run of them is set apart from a run of other `local` statements. A `<const>` attribute changes nothing.
- `local x = assert(f())` is a declaration, not an assertion.
- A lone `local` stays tight against the statement below it, unless that statement starts a run of another rule.
- A `local` on its own directly above a run, and a gap a multi-line statement asks for, are read as
  [How a run ends](../../../rust/docs/Rule-map.md#how-a-run-ends) says.
- A comment directly above a `local` moves with it, so the blank line goes above the comment.
- `-- stylua: ignore` keeps the marked statement as written, and the gap above it is still judged.
- StyLua keeps one blank line between statements and adds none, so this rule never fights it.

## C# counterpart

[ZA0002 - Separate declaration runs](../../csharp/rules/ZA0002-Separate-declaration-runs.md).

## Python counterpart

[ZA3002 - separate-declaration-runs](../../python/rules/ZA3002-separate-declaration-runs.md).

## JS counterpart

[`separate-declaration-runs`](../../js/rules/separate-declaration-runs.md).

## Rust counterpart

[`separate-declaration-runs`](../../rust/rules/separate-declaration-runs.md).
