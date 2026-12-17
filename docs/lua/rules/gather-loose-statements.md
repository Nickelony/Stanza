# gather-loose-statements

**Level: stanza.**
Removes the blank lines between the statements of a loose run that holds more than three statements,
so a block does not read as a column of lines that each stand alone.

```lua
-- Before
local function reset(totals)
  totals.sum = 0

  totals.count = 0

  totals.max = 0

  totals.min = 0
end

-- After
local function reset(totals)
  totals.sum = 0
  totals.count = 0
  totals.max = 0
  totals.min = 0
end
```

- A loose run is a chain of single-line statements that only blank lines part.
  The rule reports every blank line of a run of more than three, and one pass removes them all.
- The limit is three, the default of the C# option, and no key changes it.
- A multi-line statement, a comment or a gap with no blank line ends a run.
- A statement that sits tight against its other neighbor stays out of the run, so the blank line that sets that group apart stays.
- The rule never removes a blank line that another enabled rule would write back,
  so a run that [`separate-declaration-runs`](separate-declaration-runs.md) or [`separate-guard-clauses`](separate-guard-clauses.md) ends is counted up to that gap.
- A `return`, `break`, `goto` or `continue` is no part of a run, so the blank line above it stays,
  where [`separate-jump-statements`](separate-jump-statements.md) may ask for it once the stanza above is gathered.
- An import, a region marker and a `-- stylua: ignore start` or `end` comment are no statements.
- A gap where a comment silences the rule keeps its blank line and ends the run.
- StyLua adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0052 - Gather a run of loose statements](../../csharp/rules/ZA0052-Gather-a-run-of-loose-statements.md),
whose limit is [`stanza_max_loose_run_size`](../../csharp/options/stanza_max_loose_run_size.md).

## Python counterpart

[ZA3052 - gather-loose-statements](../../python/rules/ZA3052-gather-loose-statements.md).

## JS counterpart

[`gather-loose-statements`](../../js/rules/gather-loose-statements.md).

## Rust counterpart

[`gather-loose-statements`](../../rust/rules/gather-loose-statements.md).
