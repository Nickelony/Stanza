# separate-guard-clauses

**Level: stanza.**
Adds a blank line below the guard clauses that open a block, so the checks read apart from the work.

```lua
-- Before
local function load(path)
  if not path then return nil end
  if path == "" then error("empty path") end
  local file = io.open(path)
  return file
end

-- After
local function load(path)
  if not path then return nil end
  if path == "" then error("empty path") end

  local file = io.open(path)
  return file
end
```

- A guard is an `if` with no `elseif` or `else` whose body is one statement that leaves:
  a `return`, a `break`, a `goto`, a Luau `continue`, or an `error(...)` call.
- Only the guards that open the block count, so a guard below another statement gets no blank line from this rule.
- This rule adds a blank line only below the last guard.
  [`separate-commented-siblings`](separate-commented-siblings.md) can add one above a heading between single-line guards.
- A comment directly above the statement below moves with it, so the blank line goes above the comment.
- `-- stylua: ignore` keeps the lines inside the marked guard as written, and the gap below it is still judged.
- StyLua writes a guard over three lines, so two guards in a row become multi-line constructs,
  and [`separate-multi-line-constructs`](separate-multi-line-constructs.md) sets them apart.
  StyLua keeps the blank line this rule adds.

## C# counterpart

[ZA0012 - Separate the guard clauses](../../csharp/rules/ZA0012-Separate-the-guard-clauses.md).

## Python counterpart

[ZA3012 - separate-guard-clauses](../../python/rules/ZA3012-separate-guard-clauses.md).

## JS counterpart

[`separate-guard-clauses`](../../js/rules/separate-guard-clauses.md).

## Rust counterpart

[`separate-guard-clauses`](../../rust/rules/separate-guard-clauses.md).
