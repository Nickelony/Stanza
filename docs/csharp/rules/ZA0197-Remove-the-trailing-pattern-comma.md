# ZA0197 - Remove the trailing pattern comma

**Suggestion, off by default.**
Removes the comma after the last element of a property or list pattern whose closing token stands on a later line.

```csharp
// Before
private bool Matches(int[] values) =>
	values is
	[
		1,
		2, // two
	];

// After
private bool Matches(int[] values) =>
	values is
	[
		1,
		2 // two
	];
```

- The rule judges the same patterns as [`ZA0196`](ZA0196-Add-a-trailing-pattern-comma.md),
  which owns the pattern when the same source enables both halves of the [pair](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves).
- A comma on a line of its own stays. Comments stay where they are,
  and the blanks before the comma follow the same rule as in [`ZA0199`](ZA0199-Remove-the-trailing-comma.md).
- [CSharpier](../Working-with-formatters.md#layout-that-csharpier-undoes) keeps the removal in a property pattern
  but writes the comma back in a list pattern it breaks across lines.
