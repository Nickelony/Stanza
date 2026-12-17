# ZA0102 - Keep multi-line accessors together

**Suggestion, off by default.**
Removes the blank line between two accessors when either of them spans more than one line.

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

- A comment or directive in the [gap](../../Terms.md) follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
- The [separating rule](../../Terms.md) is [`ZA0101`](ZA0101-Separate-multi-line-accessors.md);
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
