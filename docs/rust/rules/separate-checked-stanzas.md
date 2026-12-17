# separate-checked-stanzas

**Level: opt-in.**
Sets a chain of guards and the bindings directly above it that the chain checks apart from the statements around them.

```rust
// Before
audit(id);
let order = find(id);
if order.is_none() { return false; }
if closed(&order) { return false; }
send(order);

// After
audit(id);

let order = find(id);
if order.is_none() { return false; }
if closed(&order) { return false; }

send(order);
```

- A checked stanza is a chain of guards anywhere in a block and the neighboring bindings directly above it whose names the chain reads.
  A binding the chain does not read stays above the stanza.
- A guard, a binding and a read name are what [`keep-guard-with-binding`](keep-guard-with-binding.md) reads,
  and the guards below the first one with no comment between them are its chain.
- A stanza that opens or ends its block gets no blank line at that edge.
  A comment above the stanza goes with it, so the blank line goes above the comment, as it does above a comment between two chains.
- An assertion is never part of a stanza, as the [rule map](../../../rust/docs/Rule-map.md#differences) says.
- [`separate-guard-clauses`](separate-guard-clauses.md) owns the gap below a chain that opens its block,
  and [`separate-jump-statements`](separate-jump-statements.md) the gap above a jump below the chain, while they are on.
  This rule owns a gap that [`separate-receiver-groups`](separate-receiver-groups.md) asks for too.
- The rules that set runs apart read each edge of a stanza as the end of a run, as in C#.
  A `let` beside the stanza is then no run with the `let` inside it.
- The keeping rules win the gaps inside the stanza. Turn on `keep-guard-with-binding`
  and [`keep-guard-clauses-together`](keep-guard-clauses-together.md) to remove its blank lines.
- Where a keeping rule holds the binding above the stanza with the bindings it reads, the upper blank line goes above that whole group,
  as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- `rustfmt` keeps the blank line and adds none, so it keeps the fix.

## C# counterpart

[ZA0023 - Separate a checked stanza](../../csharp/rules/ZA0023-Separate-a-checked-stanza.md).

## Python counterpart

[ZA3023 - separate-checked-stanzas](../../python/rules/ZA3023-separate-checked-stanzas.md).

## JS counterpart

[`separate-checked-stanzas`](../../js/rules/separate-checked-stanzas.md).

## Lua counterpart

[`separate-checked-stanzas`](../../lua/rules/separate-checked-stanzas.md).
