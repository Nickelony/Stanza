# ZA0908 - Keep the slash of a self-closing tag tight

**Suggestion, off by default.**
Removes the space before the slash of a self-closing tag.

```csharp
// Before
/// <returns><see langword="null" /> when the section is missing.</returns>

// After
/// <returns><see langword="null"/> when the section is missing.</returns>
```

- [`ZA0907`](ZA0907-Separate-the-slash-of-a-self-closing-tag.md) writes the spaced form instead and states which form another rule's tag takes;
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
- A slash [gap](../../Terms.md) that spans a line is left to [`ZA0901`](ZA0901-Lay-out-a-documentation-comment.md).
- Markup that [`ZA0907`](ZA0907-Separate-the-slash-of-a-self-closing-tag.md) leaves as written stays as written here.
