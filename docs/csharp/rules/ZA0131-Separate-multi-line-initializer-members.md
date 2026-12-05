# ZA0131 - Separate multi-line initializer members

**Suggestion, off by default.**
Separates two members of an object initializer, a `with` initializer or an anonymous object initializer when either spans more than one line.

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

- [`ZA0141`](ZA0141-Separate-multi-line-collection-elements.md) covers the elements of arrays, collection expressions, and collection and complex element initializers.
- The rule leaves two single-line members as written.
- A comment or directive in the [gap](../../Terms.md) follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
- The [tight rule](../../Terms.md) is [`ZA0132`](ZA0132-Keep-multi-line-initializer-members-together.md);
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
