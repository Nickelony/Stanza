# separate-clause-keywords

**Level: opt-in.**
Adds a blank line between the last statement of a branch and the `elseif` or `else` that continues the `if` statement.

```lua
-- Before
local function sign(x)
  if x > 0 then
    return 1
  elseif x < 0 then
    return -1
  else
    return 0
  end
end

-- After
local function sign(x)
  if x > 0 then
    return 1

  elseif x < 0 then
    return -1

  else
    return 0
  end
end
```

- The clause keywords are `elseif` and `else`. The `end` that closes the statement stays tight.
- A keyword on the line of the statement above, as in `if ready then go() else wait() end`, has no gap to separate,
  so the rule reports nothing. Neither does a branch that holds only comments.
- A comment that ends the branch stays with it, so the blank line goes between the comment and the keyword.
- A comment that trails the keyword, as in `else -- stanza: ignore separate-clause-keywords`, silences the gap above it,
  as [Silencing](../Configuration.md#silencing) says.
  The same comment on its own line above `else` ends the branch and silences nothing, so the blank line still goes above `else`.
- [`remove-block-padding`](remove-block-padding.md) judges the same gap and outranks this rule, so while it is on the gap stays tight.
  Turn it off to use this rule.
- StyLua removes the blank line unless `block_newline_gaps = "Preserve"`,
  as [Working with StyLua](../Working-with-StyLua.md) says.

## C# counterpart

[ZA0201 - Separate clause keywords](../../csharp/rules/ZA0201-Separate-clause-keywords.md).

## Python counterpart

[ZA3201 - separate-clause-keywords](../../python/rules/ZA3201-separate-clause-keywords.md).

## JS counterpart

None. JS Stanza leaves clause keywords to Prettier.

## Rust counterpart

None. `rustfmt` writes `else` on the line of the closing brace, so the keyword has no gap.
