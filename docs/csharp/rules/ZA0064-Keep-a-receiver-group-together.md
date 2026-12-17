# ZA0064 - Keep a receiver group together

**Suggestion, off by default.**
Removes blank lines inside an eligible group of operations through a selected receiver.

With [`stanza_receiver_roots`](../options/stanza_receiver_roots.md) set to `db`:

```csharp
// Before
db.Add(cart);

await db.Flush();
await db.Refresh(cart);

// After
db.Add(cart);
await db.Flush();
await db.Refresh(cart);
```

- Direct calls, awaited calls, member assignments, compound assignments and updates can share a group.
  [`stanza_receiver_comparison`](../options/stanza_receiver_comparison.md) chooses whether receivers compare by root or by full path.
- The rule works without [`ZA0004`](ZA0004-Separate-invocation-runs.md) or [`ZA0055`](ZA0055-Keep-a-run-of-statements-together.md), and a receiver that the setting does not select is left to the other rules.
- Multi-line operations, assertions, guards, unsupported paths, comments and directives end groups.
  Consecutive operations must occupy separate physical lines.
  Declarations and bare local assignments stay outside the group.
- A blank line between two [sections](../../Terms.md) of a group stays as written, even where [`ZA0052`](ZA0052-Gather-a-run-of-loose-statements.md) or [`ZA0055`](ZA0055-Keep-a-run-of-statements-together.md) would remove it.
  A lone operation beside a section joins it, and one fix removes every eligible blank line of its group.
- Inside a group the rule wins over the splits of the assignment and invocation runs.
- The rule asks for no blank line around a group; enable [`ZA0010`](ZA0010-Separate-receiver-groups.md) to separate receiver groups as well.
- [`ZA0062`](ZA0062-Keep-an-initialization-with-its-calls.md) keeps an initialization with its first call or call chain independently.
- A boundary that a separating rule asks for inside the group is displaced above it,
  as [The boundary of a kept group](../Which-rule-owns-which-gap.md#the-boundary-of-a-kept-group) says.
