# ZA0196 - Add a trailing pattern comma

**Suggestion, off by default.**
Writes a comma after the last element of a property or list pattern whose closing token stands on a later line.

```csharp
// Before
private bool Matches(Item item) =>
	item is
	{
		Name: "a",
		Count: 2 // two
	};

// After
private bool Matches(Item item) =>
	item is
	{
		Name: "a",
		Count: 2, // two
	};
```

- A nested pattern takes its own comma. A slice such as `.. var rest` can be the last element of a list pattern.
- The rule skips empty and incomplete patterns, positional patterns and a pattern that closes on the line of its last element.
  [`ZA0198`](ZA0198-Add-a-trailing-comma.md) judges collection expressions, switch expressions and initializers separately.
- The comma goes before any comment that follows the element.
  A conditional directive between the element and the closing token leaves the pattern as written because the last element can differ by [view](../../Terms.md).
- [`ZA0197`](ZA0197-Remove-the-trailing-pattern-comma.md) removes the comma instead.
  This rule is the [default half](../../Terms.md) of the [pair](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves)
  and owns the pattern when the same source enables both halves.
- [CSharpier](../Working-with-formatters.md#layout-that-agrees-with-csharpier) adds the comma in a list pattern it breaks across lines
  and keeps the added comma in a property pattern that stays on several lines.
  It drops the comma when it joins either kind of pattern.
