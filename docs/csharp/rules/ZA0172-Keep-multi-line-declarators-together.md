# ZA0172 - Keep multi-line declarators together

**Suggestion, off by default.**
Removes the blank line between two declarators when either of them spans more than one line.

```csharp
// Before
string sectionName = options.SectionName
		?? DefaultSectionName,

	displayName = options.DisplayName;

// After
string sectionName = options.SectionName
		?? DefaultSectionName,
	displayName = options.DisplayName;
```

- A comment or directive in the [gap](../../Terms.md) follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
- The [separating rule](../../Terms.md) is [`ZA0171`](ZA0171-Separate-multi-line-declarators.md);
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
