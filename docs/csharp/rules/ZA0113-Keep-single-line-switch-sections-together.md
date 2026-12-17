# ZA0113 - Keep single-line switch sections together

**Suggestion, off by default.**
Removes the blank line when both sections span one line.

```csharp
// Before
switch (state)
{
	case OrderState.Pending: return "waiting";

	case OrderState.Shipped: return "shipped";
}

// After
switch (state)
{
	case OrderState.Pending: return "waiting";
	case OrderState.Shipped: return "shipped";
}
```

- The rule judges only a [gap](../../Terms.md) where both switch sections span one line,
  so it never shares a gap with the pair [`ZA0111`](ZA0111-Separate-multi-line-switch-sections.md) and [`ZA0112`](ZA0112-Keep-multi-line-switch-sections-together.md).
- A comment or directive in the gap follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
