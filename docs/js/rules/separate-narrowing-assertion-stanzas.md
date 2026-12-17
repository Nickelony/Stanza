# separate-narrowing-assertion-stanzas

**Level: opt-in.**
Separates a chain of narrowing assertions and the bindings it checks from the statement above.

```ts
// Before
function ship(id) {
	audit(id);
	const order = find(id);
	assert(order != null);
	send(order);
}

// After
function ship(id) {
	audit(id);

	const order = find(id);
	assert(order != null);
	send(order);
}
```

- Each check must be a single-line call of an `assertionRoots` name that [`keep-assertion-with-binding`](keep-assertion-with-binding.md) reads as narrowing.
  A run that includes a plain result assertion stays in the assert phase of a test.
- [`separate-checked-stanzas`](separate-checked-stanzas.md) judges a chain that includes a guard,
  even if an assertion comes first. A call listed in both `assertionRoots` and `guardRoots` counts as an assertion.
  It owns a gap shared by the end of a guard chain and the start of an assertion stanza.
- The stanza includes the contiguous bindings above the assertions that they read.
  A comment breaks a chain and prevents the rule from adding a blank line at that gap.
- The rule judges blocks, switch cases and the top level of a file.
  It asks for no blank line below the chain or at the start of a container.
- [`keep-two-units-together`](keep-two-units-together.md) owns a container of two single-line statements while enabled.

## C# counterpart

[ZA0024 - Separate a narrowing assertion stanza](../../csharp/rules/ZA0024-Separate-a-narrowing-assertion-stanza.md).

## Python counterpart

[ZA3024 - separate-narrowing-assertion-stanzas](../../python/rules/ZA3024-separate-narrowing-assertion-stanzas.md).

## Lua counterpart

[`separate-narrowing-assertion-stanzas`](../../lua/rules/separate-narrowing-assertion-stanzas.md).
