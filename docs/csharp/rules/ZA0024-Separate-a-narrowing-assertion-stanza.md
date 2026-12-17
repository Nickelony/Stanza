# ZA0024 - Separate a narrowing assertion stanza

**Suggestion, off by default.**
Adds a blank line above a chain of narrowing assertions and the bindings directly above it that the assertions check.

```csharp
// Before
Audit(id);
Customer? customer = repository.Find(id);
System.Diagnostics.Debug.Assert(customer is not null);
Show(customer);

// After
Audit(id);

Customer? customer = repository.Find(id);
System.Diagnostics.Debug.Assert(customer is not null);
Show(customer);
```

- Each assertion must fit on one line and narrow a name in a form [`ZA0060`](ZA0060-Keep-a-narrowing-assertion-with-its-binding.md) reads.
  An assertion run that includes a plain result check stays in the assert phase of a test.
- A chain with a guard belongs to [`ZA0023`](ZA0023-Separate-a-checked-stanza.md), even when a narrowing assertion comes first.
  Where a guard chain ends at the start of this stanza, `ZA0023` owns the shared gap while enabled.
- The stanza includes the contiguous bindings the assertions read.
  A comment or directive between statements ends the chain or binding group.
- The rule judges blocks, switch sections and top-level statements.
  It asks for no blank line at the start of a container or below the stanza.
- Turn on `ZA0060` to keep the bindings with the first assertion.
  A separating rule that asks for a blank line inside a [kept group](../Which-rule-owns-which-gap.md#the-boundary-of-a-kept-group) asks for it above the group instead.
