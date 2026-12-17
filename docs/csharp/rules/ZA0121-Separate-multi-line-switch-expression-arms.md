# ZA0121 - Separate multi-line switch expression arms

**Suggestion, off by default.**
Separates two arms of a `switch` expression when either spans more than one line.

```csharp
// Before
string status = state switch
{
	OrderState.Pending => Describe(
		state),
	OrderState.Shipped => "shipped",
};

// After
string status = state switch
{
	OrderState.Pending => Describe(
		state),

	OrderState.Shipped => "shipped",
};
```

- The rule leaves two single-line arms as written.
- A comment or directive in the [gap](../../Terms.md) follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
- The [tight rule](../../Terms.md) is [`ZA0122`](ZA0122-Keep-multi-line-switch-expression-arms-together.md);
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
