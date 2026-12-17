# separate-narrowing-assertion-stanzas

**Level: opt-in.**
Separates a chain of narrowing assertions and the bindings it checks from the statement above.

```lua
-- Before
audit(id)
local order = find(id)
assert(order)
send(order)

-- After
audit(id)

local order = find(id)
assert(order)
send(order)
```

- Each check must be a single-line `assert` that [`keep-assertion-with-binding`](keep-assertion-with-binding.md) reads as narrowing.
  A run that includes a plain result check stays in the assert phase of a test.
- [`separate-checked-stanzas`](separate-checked-stanzas.md) judges a chain that includes a guard, even if an assertion comes first.
  It owns a gap shared by the end of a guard chain and the start of an assertion stanza.
- The stanza includes the contiguous bindings above the assertions that they read.
  A comment ends the chain and stays with the statement below it.
- The rule asks for no blank line below the chain or at the start of a block.
  The upper edge ends a run and moves above a [kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group).
- StyLua keeps the blank line, so it keeps the fix.

## C# counterpart

[ZA0024 - Separate a narrowing assertion stanza](../../csharp/rules/ZA0024-Separate-a-narrowing-assertion-stanza.md).

## Python counterpart

[ZA3024 - separate-narrowing-assertion-stanzas](../../python/rules/ZA3024-separate-narrowing-assertion-stanzas.md).

## JS counterpart

[`separate-narrowing-assertion-stanzas`](../../js/rules/separate-narrowing-assertion-stanzas.md).

## Rust counterpart

None, as the [rule map](../../../rust/docs/Rule-map.md#differences) says.
