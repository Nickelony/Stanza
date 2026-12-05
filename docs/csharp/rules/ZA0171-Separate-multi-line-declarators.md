# ZA0171 - Separate multi-line declarators

**Suggestion, off by default.**
Separates two declarators of one declaration when either of them spans more than one line.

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

- The rule leaves two single-line declarators as written, so `int a = 1, b = 2;` is never touched.
- A comment or directive in the [gap](../../Terms.md) follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
- The [tight rule](../../Terms.md) is [`ZA0172`](ZA0172-Keep-multi-line-declarators-together.md);
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
- The `strong` level enables the rule, and the `csharpier` formatter value turns it off, because
  [CSharpier undoes](../Working-with-formatters.md#layout-that-csharpier-undoes) the blank line it writes.
