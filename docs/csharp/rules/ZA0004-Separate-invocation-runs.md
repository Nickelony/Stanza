# ZA0004 - Separate invocation runs

**Suggestion, off by default.**
Separates a [run](../../Terms.md) of two or more neighboring calls of one method from its neighbors.

```csharp
// Before
var options = BuildOptions();
logger.LogInformation("Bound {Count} options.", options.Count);
logger.LogInformation("Starting the host.");
return options;

// After
var options = BuildOptions();

logger.LogInformation("Bound {Count} options.", options.Count);
logger.LogInformation("Starting the host.");

return options;
```

- Invocations group by the name of the method they call, and a call guarded by `?.` counts as an invocation.
  A discard such as `_ = Read();` is a call to `Read`.
- A chain is named by the call it starts from, so `Load().ConfigureAwait(false)` is a `Load` call and `First().ToArray()` a `First` call.
- A call whose chain holds a root that [`stanza_assertion_roots`](../options/stanza_assertion_roots.md) names is an assertion, so [`ZA0005`](ZA0005-Separate-assertion-runs.md) judges it.
- Where [`ZA0006`](ZA0006-Separate-await-runs.md) is on, a statement that awaits a call, such as `await Load();` or `_ = await Load();`,
  is an await statement whatever method it calls, as [One run of statements, several owners](../Which-rule-owns-which-gap.md#one-run-of-statements-several-owners) says.
  Where `ZA0006` is [off](../../Terms.md), it is a call to the method it awaits.
- A call on a receiver that [`stanza_receiver_roots`](../options/stanza_receiver_roots.md) selects groups by that receiver instead, awaited or not.
- A declaration on its own, directly above a run of calls, takes its blank line from this rule,
  and stays tight against the run while this rule is [off](../../Terms.md).
- A gap where two runs meet goes to the owner that [One run of statements, several owners](../Which-rule-owns-which-gap.md#one-run-of-statements-several-owners) names.
- [`ZA0055`](ZA0055-Keep-a-run-of-statements-together.md) removes the blank lines inside a run of calls where it is on.
