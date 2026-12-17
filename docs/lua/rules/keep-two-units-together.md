# keep-two-units-together

**Level: stanza.**
Removes the blank line between the only two statements of a block when each spans one line.

```lua
-- Before
local function area(w, h)
  local size = w * h

  return size
end

-- After
local function area(w, h)
  local size = w * h
  return size
end
```

- With only two statements, neither has a neighbor outside the pair to be separated from, so the blank line present is padding.
- While this rule is on at the gap, no rule that adds a blank line takes it,
  so [`separate-guard-clauses`](separate-guard-clauses.md) leaves a guard and the one statement below it together.
  While a comment silences this rule there, the other rules judge the gap as usual.
- A block is the body of a function, a loop, an `if` branch or a `do`, or the whole file.
- A comment between the two statements keeps the blank line.
- A statement that spans several lines keeps the blank line.
- The rule skips a block that holds an import, a region marker, a `-- stylua: ignore start` or `end` comment, or a local function.
- StyLua adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0054 - Keep the two units of a container together](../../csharp/rules/ZA0054-Keep-the-two-units-of-a-container-together.md).

## Python counterpart

[ZA3054 - keep-two-units-together](../../python/rules/ZA3054-keep-two-units-together.md).

## JS counterpart

[`keep-two-units-together`](../../js/rules/keep-two-units-together.md).

## Rust counterpart

[`keep-two-units-together`](../../rust/rules/keep-two-units-together.md).
