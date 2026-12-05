# ZA0101 - Separate multi-line accessors

**Suggestion, off by default.**
Separates two accessors when either of them spans more than one line.

```csharp
// Before
public int Value
{
	get
	{
		return _value;
	}
	set
	{
		_value = value;
	}
}

// After
public int Value
{
	get
	{
		return _value;
	}

	set
	{
		_value = value;
	}
}
```

- The rule leaves two single-line accessors as written, so `{ get; set; }` is never touched.
- A comment or directive in the [gap](../../Terms.md) follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
- The [tight rule](../../Terms.md) is [`ZA0102`](ZA0102-Keep-multi-line-accessors-together.md);
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
- No level enables the rule, because the `minimal` level holds its tight half,
  and [CSharpier undoes](../Working-with-formatters.md#layout-that-csharpier-undoes) the blank line it writes.
