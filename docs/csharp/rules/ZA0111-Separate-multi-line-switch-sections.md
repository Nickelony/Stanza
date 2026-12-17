# ZA0111 - Separate multi-line switch sections

**Suggestion, off by default.**
Separates two sections of a `switch` statement when either spans more than one line.

```csharp
// Before
switch (state)
{
	case OrderState.Pending:
		logger.LogInformation("Waiting for the payment.");
		break;
	case OrderState.Shipped:
		logger.LogInformation("On its way.");
		break;
}

// After
switch (state)
{
	case OrderState.Pending:
		logger.LogInformation("Waiting for the payment.");
		break;

	case OrderState.Shipped:
		logger.LogInformation("On its way.");
		break;
}
```

- The rule leaves two single-line sections as written.
- A comment or directive in the [gap](../../Terms.md) follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
- The [tight rule](../../Terms.md) is [`ZA0112`](ZA0112-Keep-multi-line-switch-sections-together.md);
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
