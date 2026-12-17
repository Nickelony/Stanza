# keep-guard-clauses-together

**Level: opt-in.**
Removes the blank lines between two neighboring guard clauses.

```lua
-- Before
local function load(path)
  if not path then
    return nil
  end

  if path == "" then
    error("empty path")
  end

  return read(path)
end

-- After
local function load(path)
  if not path then
    return nil
  end
  if path == "" then
    error("empty path")
  end

  return read(path)
end
```

- A guard is what [`separate-guard-clauses`](separate-guard-clauses.md) reads as one:
  an `if` with no `elseif` or `else` whose body is one `return`, `break`, `goto`, `continue` or `error(...)` call.
- An `if` with an `elseif` or an `else`, or with two statements in its body, is no guard, so the blank line beside it stays.
- Two guards anywhere in a block are a chain, not only the guards that open it.
- A comment between the two, a trailing comment included, keeps the blank line.
- The rule wins the gap it judges, so the rules that add a blank line ask for none there.
  A blank line another rule asks for inside the group goes above the group instead, as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- StyLua adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0057 - Keep guard clauses together](../../csharp/rules/ZA0057-Keep-guard-clauses-together.md).

## Python counterpart

[ZA3057 - keep-guard-clauses-together](../../python/rules/ZA3057-keep-guard-clauses-together.md).

## JS counterpart

[`keep-guard-clauses-together`](../../js/rules/keep-guard-clauses-together.md).

## Rust counterpart

[`keep-guard-clauses-together`](../../rust/rules/keep-guard-clauses-together.md).
