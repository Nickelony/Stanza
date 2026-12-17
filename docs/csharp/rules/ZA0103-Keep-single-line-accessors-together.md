# ZA0103 - Keep single-line accessors together

**Suggestion, off by default.**
Removes the blank line when both accessors span one line.

```csharp
// Before
public int Value
{
	get { return _value; }

	set { _value = value; }
}

// After
public int Value
{
	get { return _value; }
	set { _value = value; }
}
```

- The rule judges only a [gap](../../Terms.md) where both accessors span one line,
  so it never shares a gap with the pair [`ZA0101`](ZA0101-Separate-multi-line-accessors.md) and [`ZA0102`](ZA0102-Keep-multi-line-accessors-together.md).
- A comment or directive in the gap follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
