# ZA0906 - Collapse the whitespace inside a tag

**Suggestion, on by default.**
Collapses two or more spaces or tabs between the tokens of a tag into a single space.

```csharp
// Before
/// <summary>Reads <see  langword="null"/> when it is set</summary>

// After
/// <summary>Reads <see langword="null"/> when it is set</summary>
```

- Spaces before a tag's closing bracket collapse too, so `<summary  >` becomes `<summary >`.
- The [gap](../../Terms.md) before a self-closing tag's slash is left to the slash rules,
  [`ZA0907`](ZA0907-Separate-the-slash-of-a-self-closing-tag.md) and [`ZA0908`](ZA0908-Keep-the-slash-of-a-self-closing-tag-tight.md).
- A gap that crosses a line break is left alone,
  because [`ZA0901`](ZA0901-Lay-out-a-documentation-comment.md) owns the layout of a tag written across lines.
- The inside of an attribute value is left as it is.
- A tag inside a `<list>`, a `<table>`, a `<code>` sample or content marked `xml:space="preserve"` is left as written.
- A `<c>` element is inline text, so a tag inside it is judged like a tag in prose.
