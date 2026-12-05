# ZA0152 - Keep multi-line arguments together

**Suggestion, off by default.**
Removes the blank line between two arguments when either of them spans more than one line.

```csharp
// Before
var options = ConfigurationSectionOptions.Create(
	"Application",

	onInvalid: (key, value) =>
	{
		logger.LogWarning("Invalid value for {Key}: {Value}", key, value);
	});

// After
var options = ConfigurationSectionOptions.Create(
	"Application",
	onInvalid: (key, value) =>
	{
		logger.LogWarning("Invalid value for {Key}: {Value}", key, value);
	});
```

- The rule judges the same lists as [`ZA0151`](ZA0151-Separate-multi-line-arguments.md), the elements of a tuple literal among them.
- A comment or directive in the [gap](../../Terms.md) follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
- The [separating rule](../../Terms.md) is [`ZA0151`](ZA0151-Separate-multi-line-arguments.md);
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
