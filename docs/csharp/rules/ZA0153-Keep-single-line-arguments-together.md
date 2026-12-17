# ZA0153 - Keep single-line arguments together

**Suggestion, off by default.**
Removes the blank line when both arguments span one line.

```csharp
// Before
var options = ConfigurationSectionOptions.Create(
	"Application",

	validateOnLoad: true);

// After
var options = ConfigurationSectionOptions.Create(
	"Application",
	validateOnLoad: true);
```

- The rule judges only a [gap](../../Terms.md) where both arguments span one line,
  so it never shares a gap with the pair [`ZA0151`](ZA0151-Separate-multi-line-arguments.md) and [`ZA0152`](ZA0152-Keep-multi-line-arguments-together.md).
- The rule judges the same lists as [`ZA0151`](ZA0151-Separate-multi-line-arguments.md), the elements of a tuple literal among them.
- A comment or directive in the gap follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
