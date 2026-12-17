# ZA0198 - Add a trailing comma

**Suggestion, on by default.**
Writes a comma after the last element of a list whose closing token stands on a line of its own.

```csharp
// Before
public enum Level
{
	Low,
	High
}

// After
public enum Level
{
	Low,
	High,
}
```

- The rule judges enums, array, collection and object initializers, anonymous objects, `with` initializers,
  collection expressions and switch expressions.
  [`ZA0196`](ZA0196-Add-a-trailing-pattern-comma.md) adds the comma in property and list patterns.
  The braces of a dictionary entry such as `{ 1, 2 }`, argument lists, attribute lists, tuples and positional patterns are left alone.
- A list on one line, a list whose closing token follows its last element on the same line, and an empty list are left alone.
- The comma goes right after the last element,
  so a comment after the element, a comment above the closing token and a `#region` marker stay where they are.
- A list stays as written where a conditional directive stands between its last element and its closing token,
  because the last element, and so the comma, differ by [view](../../Terms.md).
  A directive above the last element does not matter, and the rule writes the same comma in every view.
- [`ZA0199`](ZA0199-Remove-the-trailing-comma.md) removes the comma instead.
  This rule is the [default half](../../Terms.md) of the pair, and it owns the list where both halves are enabled from one source.
  [The pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) lists the pair.
- CSharpier agrees with this rule, as [Working with formatters](../Working-with-formatters.md#layout-that-agrees-with-csharpier) says.
- [StyleCop SA1413](https://github.com/DotNetAnalyzers/StyleCopAnalyzers/blob/master/documentation/SA1413.md) asks for the same comma.
  It also judges a list whose closing brace follows the last element, which this rule leaves alone,
  and version 1.2.0-beta.556 reports no collection expression.
