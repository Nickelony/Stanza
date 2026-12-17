# separate-checked-stanzas

**Level: opt-in.**
Separates a guard chain and the bindings it checks from neighboring statements.

```lua
-- Before
audit(id)
local order = find(id)
if not order then return false end
if closed(order) then return false end
send(order)

-- After
audit(id)

local order = find(id)
if not order then return false end
if closed(order) then return false end

send(order)
```

- A checked stanza is a chain of checks anywhere in a block and the neighboring bindings directly above it whose names the chain reads.
  A binding the chain does not read stays above the stanza.
- A guard, a binding and a read name are what [`keep-guard-with-binding`](keep-guard-with-binding.md) reads,
  and the checks below the first one with no comment between them are its chain.
- A stanza that opens or ends its block gets no blank line at that edge.
  A comment above the stanza goes with it, so the blank line goes above the comment, as it does above a comment between two chains.
- A narrowing `assert` is a check too, as in C#: one that [`keep-assertion-with-binding`](keep-assertion-with-binding.md) reads,
  as `assert(x)`, `assert(x ~= nil)` or `assert(type(x) == "string")`, after which LuaLS and Luau narrow `x`.
  A run of single-line assertions that holds any other assertion is an assert phase, and none of it is a check.
- A narrowing assertion can lead a guard chain. [`separate-narrowing-assertion-stanzas`](separate-narrowing-assertion-stanzas.md) judges a chain with no guard.
- [`separate-guard-clauses`](separate-guard-clauses.md) owns the gap below a chain that opens its block,
  and [`separate-jump-statements`](separate-jump-statements.md) the gap above a jump below the chain, while they are on.
  This rule owns a gap that [`separate-receiver-groups`](separate-receiver-groups.md) asks for too.
- The rules that set runs apart read each edge of a stanza as the end of a run, as in C#.
  A `local` other than a local function beside the stanza is then no run with the `local` inside it.
- The keeping rules win the gaps inside the stanza. Turn on `keep-guard-with-binding`, or `keep-assertion-with-binding` for a chain
  that an assertion leads, and [`keep-guard-clauses-together`](keep-guard-clauses-together.md) to remove its blank lines.
- Where a keeping rule holds the binding above the stanza with the bindings it reads, the upper blank line goes above that whole group,
  as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- StyLua keeps the blank line and adds none, so it keeps the fix.

## C# counterpart

[ZA0023 - Separate a checked stanza](../../csharp/rules/ZA0023-Separate-a-checked-stanza.md).

## Python counterpart

[ZA3023 - separate-checked-stanzas](../../python/rules/ZA3023-separate-checked-stanzas.md).

## JS counterpart

[`separate-checked-stanzas`](../../js/rules/separate-checked-stanzas.md).

## Rust counterpart

[`separate-checked-stanzas`](../../rust/rules/separate-checked-stanzas.md).
