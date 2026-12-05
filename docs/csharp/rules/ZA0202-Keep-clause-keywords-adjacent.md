# ZA0202 - Keep clause keywords adjacent

**Suggestion, on by default.**
Removes the blank line between a closing brace and the clause keyword that continues the statement.

```csharp
// Before
try
{
	options = Bind();
}

catch (ConfigurationException exception)
{
	logger.LogError(exception, "Binding failed.");
}

// After
try
{
	options = Bind();
}
catch (ConfigurationException exception)
{
	logger.LogError(exception, "Binding failed.");
}
```

- The rule covers the clause keywords that [`ZA0201`](ZA0201-Separate-clause-keywords.md) lists.
- A blank line between a clause header and its opening brace belongs to `ZA0203`.
- A branch without braces has no closing brace, so it is left alone.
- With a comment in the [gap](../../Terms.md), the blank lines before the comment go,
  and a directive in the gap keeps it.
- The [separating rule](../../Terms.md) is [`ZA0201`](ZA0201-Separate-clause-keywords.md);
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
