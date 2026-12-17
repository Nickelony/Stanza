# ZA0903 - Remove documentation padding

**Suggestion, off by default.**
Removes the blank `///` line that separates nothing.

```csharp
// Before
/// <summary>
/// Binds the options from the configuration section.
/// </summary>
///
/// <returns>
/// The bound options.
/// </returns>

// After
/// <summary>
/// Binds the options from the configuration section.
/// </summary>
/// <returns>
/// The bound options.
/// </returns>
```

The blank line after a start tag goes too:

```csharp
// Before
/// <summary>
///
/// Binds the options from the configuration section.
/// </summary>

// After
/// <summary>
/// Binds the options from the configuration section.
/// </summary>
```

- A blank line stays only where prose stands on both sides of it.
  A blank line between two elements, after a start tag, or beside a block element at the top level separates nothing.
- An empty first line, above everything the comment holds, is left to
  [`ZA0901`](ZA0901-Lay-out-a-documentation-comment.md), which writes the comment from its first line.
- A comment that holds a `<code>`, `<list>`, `<table>`, `<include>` or `<inheritdoc>` element keeps every blank line.
- A top-level element with [Markdown whose lines carry meaning](../Limitations.md), such as a list, keeps the blank lines inside it.
- An inline element such as `<c>` or `<see>` always counts as prose,
  and inside an element every nested element does.
- A blank line before an end tag has no prose after it,
  so [`ZA0902`](ZA0902-Mark-documentation-paragraphs.md) reads no paragraph break there and this rule removes the line.
- When the comment holds a paragraph break and [`ZA0902`](ZA0902-Mark-documentation-paragraphs.md) is not [off](../../Terms.md) at that break,
  this rule reports nothing for that comment;
  when `ZA0902` is off there, this rule removes the padding of the comment.
- When [`stanza_markup_doc_reprint`](../options/stanza_markup_doc_reprint.md) writes a `<member>` and this rule is enabled for the file,
  a blank line that separates nothing between the elements of its body goes too.
  Under `cleanup` the rule applies unless the file sets it to `none` or `default`.
- [Limitations](../Limitations.md) lists the documentation comments this rule leaves alone.
