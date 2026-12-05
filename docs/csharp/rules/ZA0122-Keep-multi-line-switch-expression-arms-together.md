# ZA0122 - Keep multi-line switch expression arms together

**Suggestion, off by default.**
Removes the blank line between two arms when either of them spans more than one line.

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

- A comment or directive in the [gap](../../Terms.md) follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
- The [separating rule](../../Terms.md) is [`ZA0121`](ZA0121-Separate-multi-line-switch-expression-arms.md);
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
