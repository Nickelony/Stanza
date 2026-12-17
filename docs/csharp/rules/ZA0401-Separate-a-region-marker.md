# ZA0401 - Separate a region marker

**Suggestion, off by default.**
Writes a blank line on each side of a `#region` or an `#endregion` directive,
except beside a brace of the block that holds it, or another directive.

```csharp
// Before
class C
{
	private int _total;
	#region Fields
	private int _count;
	#endregion
	private int _sum;
}

// After
class C
{
	private int _total;

	#region Fields

	private int _count;

	#endregion

	private int _sum;
}
```

- The region rules check markers with all conditional branches visible together.
  A line such as `#region Info` inside a string or block comment stays intact.
- If a string or comment hides a conditional directive such as `#else`, the rules skip subsequent markers
  until they can confirm the outermost `#endif`, even when the current [view](../../Terms.md) treats the markers as active.
- A marker beside another directive gets no blank line, so adjacent region directives, such as the two markers of an empty region, stay tight.
- A marker directly below a `case` or `default` label gets no blank line above it, because the label opens the section.
  In disabled text the label is read line by line, so a label wrapped over lines counts only when its `when` clause starts the last line.
- A comment directly above a marker moves with it, so the blank line goes above the comment.
- A marker at the very start of a file gets no blank line above it, and one at the very end gets none below it, because no unit stands there.
- [`stanza_region_padding`](../options/stanza_region_padding.md) set to `tight` writes only the blank lines outside the region, above `#region` and below `#endregion`.
  [`ZA0404`](ZA0404-Remove-directive-block-padding.md) then removes the ones inside.
  Disable this rule to leave region markers as written.
- An `#if` and its `#endif` are separated by [ZA0402](ZA0402-Separate-a-conditional-block.md), not by this rule.
