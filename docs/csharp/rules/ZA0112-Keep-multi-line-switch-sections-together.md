# ZA0112 - Keep multi-line switch sections together

**Suggestion, off by default.**
Removes the blank line between two sections when either of them spans more than one line.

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

- A comment or directive in the [gap](../../Terms.md) follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
- The [separating rule](../../Terms.md) is [`ZA0111`](ZA0111-Separate-multi-line-switch-sections.md);
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
