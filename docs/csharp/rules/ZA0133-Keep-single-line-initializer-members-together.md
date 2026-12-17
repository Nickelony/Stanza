# ZA0133 - Keep single-line initializer members together

**Suggestion, off by default.**
Removes the blank line when both members span one line.

```csharp
// Before
var item = new Item
{
	Name = "a",

	Count = 3,
};

// After
var item = new Item
{
	Name = "a",
	Count = 3,
};
```

- The rule judges only a [gap](../../Terms.md) where both initializer members span one line,
  so it never shares a gap with the pair [`ZA0131`](ZA0131-Separate-multi-line-initializer-members.md) and [`ZA0132`](ZA0132-Keep-multi-line-initializer-members-together.md).
- A comment or directive in the gap follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
