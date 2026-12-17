# ZA0173 - Keep single-line declarators together

**Suggestion, off by default.**
Removes the blank line when both declarators span one line.

```csharp
// Before
int first = 1,

	second = 2;

// After
int first = 1,
	second = 2;
```

- The rule judges only a [gap](../../Terms.md) where both declarators span one line,
  so it never shares a gap with the pair [`ZA0171`](ZA0171-Separate-multi-line-declarators.md) and [`ZA0172`](ZA0172-Keep-multi-line-declarators-together.md).
- A comment or directive in the gap follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
