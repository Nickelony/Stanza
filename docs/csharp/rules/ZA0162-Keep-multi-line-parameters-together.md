# ZA0162 - Keep multi-line parameters together

**Suggestion, off by default.**
Removes the blank line between two parameters when either of them spans more than one line.

```csharp
// Before
public static void Bind(
	string sectionName,

	IReadOnlyDictionary<
		string,
		ConfigurationSectionOptions> options)
{
	Configure(sectionName, options);
}

// After
public static void Bind(
	string sectionName,
	IReadOnlyDictionary<
		string,
		ConfigurationSectionOptions> options)
{
	Configure(sectionName, options);
}
```

- The rule judges the same lists as [`ZA0161`](ZA0161-Separate-multi-line-parameters.md), the elements of a tuple type among them.
- A comment or directive in the [gap](../../Terms.md) follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
- The [separating rule](../../Terms.md) is [`ZA0161`](ZA0161-Separate-multi-line-parameters.md);
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
