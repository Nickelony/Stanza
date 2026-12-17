# ZA0163 - Keep single-line parameters together

**Suggestion, off by default.**
Removes the blank line when both parameters span one line.

```csharp
// Before
public void Register(
	int capacity,

	int retries)
{
	Connect(capacity, retries);
}

// After
public void Register(
	int capacity,
	int retries)
{
	Connect(capacity, retries);
}
```

- The rule judges only a [gap](../../Terms.md) where both parameters span one line,
  so it never shares a gap with the pair [`ZA0161`](ZA0161-Separate-multi-line-parameters.md) and [`ZA0162`](ZA0162-Keep-multi-line-parameters-together.md).
- The rule judges the same lists as [`ZA0161`](ZA0161-Separate-multi-line-parameters.md), the elements of a tuple type among them.
- A comment or directive in the gap follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
