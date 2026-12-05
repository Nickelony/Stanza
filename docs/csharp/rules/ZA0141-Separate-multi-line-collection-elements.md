# ZA0141 - Separate multi-line collection elements

**Suggestion, off by default.**
Separates neighboring elements of an array, a collection expression, or a collection or complex element initializer
when either spans more than one line.

```csharp
// Before
var handlers = new IHandler[]
{
	new ConfigurationHandler(
		ConfigurationSectionKind.Application),
	new ValidationHandler(
		ConfigurationSectionKind.Application),
};

// After
var handlers = new IHandler[]
{
	new ConfigurationHandler(
		ConfigurationSectionKind.Application),

	new ValidationHandler(
		ConfigurationSectionKind.Application),
};
```

- The members of object, `with` and anonymous object initializers belong to `ZA0131`.
- The rule leaves two single-line elements as written.
- A comment or directive in the [gap](../../Terms.md) follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
- The [tight rule](../../Terms.md) is [`ZA0142`](ZA0142-Keep-multi-line-collection-elements-together.md);
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
- The `strong` level enables the rule, and the `csharpier` formatter value turns it off, because
  [CSharpier undoes](../Working-with-formatters.md#layout-that-csharpier-undoes) the blank line it writes.
