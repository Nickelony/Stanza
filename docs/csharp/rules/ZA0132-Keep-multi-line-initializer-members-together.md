# ZA0132 - Keep multi-line initializer members together

**Suggestion, off by default.**
Removes the blank line between two members when either of them spans more than one line.

```csharp
// Before
var item = new Item
{
	Name = "a",

	Tags = new List<string>
	{
		"x",
	},

	Count = 3,
};

// After
var item = new Item
{
	Name = "a",
	Tags = new List<string>
	{
		"x",
	},
	Count = 3,
};
```

- A comment or directive in the [gap](../../Terms.md) follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
- The [separating rule](../../Terms.md) is [`ZA0131`](ZA0131-Separate-multi-line-initializer-members.md);
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
