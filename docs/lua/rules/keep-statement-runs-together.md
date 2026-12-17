# keep-statement-runs-together

**Level: opt-in.**
Removes the blank lines inside a run of single-line statements that the enabled run rules read as one.

```lua
-- Before
local function report()
  log("first")

  log("second")

  log("third")
end

-- After
local function report()
  log("first")
  log("second")
  log("third")
end
```

- A run is what an enabled run rule reads as one: [`separate-declaration-runs`](separate-declaration-runs.md),
  [`separate-invocation-runs`](separate-invocation-runs.md), [`separate-assertion-runs`](separate-assertion-runs.md),
  [`separate-assignment-runs`](separate-assignment-runs.md) or [`separate-local-function-runs`](separate-local-function-runs.md).
  With that rule off, its statements form no run here.
- A blank line between two sections of two or more stays, so the rule never merges two stanzas that already read as groups.
- A gap that another rule asks a blank line for, and a gap with a comment, stay as written.
- A statement that spans several lines ends the run.
- StyLua adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0055 - Keep a run of statements together](../../csharp/rules/ZA0055-Keep-a-run-of-statements-together.md).

## Python counterpart

[ZA3055 - keep-statement-runs-together](../../python/rules/ZA3055-keep-statement-runs-together.md).

## JS counterpart

[`keep-statement-runs-together`](../../js/rules/keep-statement-runs-together.md).

## Rust counterpart

[`keep-statement-runs-together`](../../rust/rules/keep-statement-runs-together.md).
