# ZA0143 - Keep single-line collection elements together

**Suggestion, off by default.**
Removes the blank line when both elements span one line.

```csharp
// Before
var kinds = new[]
{
	ConfigurationSectionKind.Application,

	ConfigurationSectionKind.User,
};

// After
var kinds = new[]
{
	ConfigurationSectionKind.Application,
	ConfigurationSectionKind.User,
};
```

- The rule judges only a [gap](../../Terms.md) where both collection elements span one line,
  so it never shares a gap with the pair [`ZA0141`](ZA0141-Separate-multi-line-collection-elements.md) and [`ZA0142`](ZA0142-Keep-multi-line-collection-elements-together.md).
- A comment or directive in the gap follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
