# ZA0005 - Separate assertion runs

**Suggestion, off by default.**
Separates a [run](../../Terms.md) of two or more neighboring assertions that share a root from its neighbors,
so the arrange, act and assert steps of a test read as three stanzas.

```csharp
// Before
var result = Parse(text);
Assert.That(result.Count, Is.EqualTo(2));
Assert.That(result.First(), Is.Not.Null);
Cleanup();

// After
var result = Parse(text);

Assert.That(result.Count, Is.EqualTo(2));
Assert.That(result.First(), Is.Not.Null);

Cleanup();
```

- A call is an assertion when its callee holds a name that [`stanza_assertion_roots`](../options/stanza_assertion_roots.md) lists, such as `Assert` in `Assert.That(...)`.
- Assertions group by that root, not by method, so `Assert.That(...)` and `Assert.AreEqual(...)` are one run.
- A declaration on its own, directly above a run of assertions, takes its blank line from this rule,
  and stays tight against the run while this rule is [off](../../Terms.md).
- A gap where two runs meet goes to the owner that [One run of statements, several owners](../Which-rule-owns-which-gap.md#one-run-of-statements-several-owners) names.
- With this rule off, a run of assertions stays tight, and [`ZA0004`](ZA0004-Separate-invocation-runs.md) does not take it over.
- An awaited assertion, such as `await Assert.ThrowsAsync<T>(Act);`, stays an assertion
  where [`ZA0006`](ZA0006-Separate-await-runs.md) is on.
- [`ZA0055`](ZA0055-Keep-a-run-of-statements-together.md) removes the blank lines inside a run of assertions where it is on.
