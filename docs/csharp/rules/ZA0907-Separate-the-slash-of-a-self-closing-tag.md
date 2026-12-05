# ZA0907 - Separate the slash of a self-closing tag

**Suggestion, off by default.**
Puts exactly one space before the slash of a tag that closes itself.

```csharp
// Before
/// <returns><see langword="null"/> when the section is missing.</returns>

// After
/// <returns><see langword="null" /> when the section is missing.</returns>
```

- [`ZA0908`](ZA0908-Keep-the-slash-of-a-self-closing-tag-tight.md) writes the tight form instead;
  [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md).
- The tag that another rule writes, such as the empty element of [`ZA0909`](ZA0909-Write-an-empty-element-as-a-self-closing-tag.md) and the keywords of [`ZA0912`](ZA0912-Mark-the-language-keywords.md),
  follows the owner of the slash gap at that comment.
  It takes the spaced form where this rule owns the gap, as [the pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) says, and the tight form elsewhere.
- The [gap](../../Terms.md) is judged only when it stays on one line.
  A tag whose attributes wrap onto its slash is left to [`ZA0901`](ZA0901-Lay-out-a-documentation-comment.md).
- A slash inside a `<list>`, a `<table>`, a `<code>` sample or content marked `xml:space="preserve"` is left as written.
