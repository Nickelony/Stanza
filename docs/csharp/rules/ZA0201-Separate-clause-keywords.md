# ZA0201 - Separate clause keywords

**Suggestion, off by default.**
Adds a blank line between the closing brace of a branch and the clause keyword that continues the statement,
when that keyword already stands on its own line.

```csharp
// Before
if (options.ValidateOnLoad)
{
	Validate(options);
}
else
{
	options.ValidateOnLoad = true;
}

// After
if (options.ValidateOnLoad)
{
	Validate(options);
}

else
{
	options.ValidateOnLoad = true;
}
```

- The clause keywords are `else`, `catch` and `finally` after a braced branch, and the `while` that closes a `do` loop with a braced body.
- A keyword on the brace's line, as in `} else {`, has no [gap](../../Terms.md) to separate,
  so the rule reports nothing.
- A comment or directive in the gap follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
- The [tight rule](../../Terms.md) is [`ZA0202`](ZA0202-Keep-clause-keywords-adjacent.md);
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
- No level enables the rule, because the `minimal` level holds its tight half,
  and [CSharpier undoes](../Working-with-formatters.md#layout-that-csharpier-undoes) the blank line it writes.
