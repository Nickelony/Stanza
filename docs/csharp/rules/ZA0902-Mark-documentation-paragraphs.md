# ZA0902 - Mark documentation paragraphs

**Suggestion, off by default.**
Writes each paragraph of an element as its own `<para>` element
when a blank `///` line marks the break between two paragraphs.

```csharp
// Before
/// <remarks>
/// Binds the options from the configuration section.
///
/// Validates them and reports every problem it found.
/// </remarks>

// After
/// <remarks>
/// <para>
/// Binds the options from the configuration section.
/// </para>
/// <para>
/// Validates them and reports every problem it found.
/// </para>
/// </remarks>
```

- A blank line between paragraphs is this rule's, one after a `</para>` included, so [`ZA0901`](ZA0901-Lay-out-a-documentation-comment.md) leaves its comment alone;
  one with no text before it, such as right after a start tag, belongs to [`ZA0903`](ZA0903-Remove-documentation-padding.md).
  So does one with no text after it, such as right before an end tag.
- A phrase element such as `<c>` is never split into paragraphs.
- The fix wraps the comment once, so enable [`ZA0901`](ZA0901-Lay-out-a-documentation-comment.md) beside this rule:
  it wraps the comment again when a later change widens a line.
- A comment with a list for [`ZA0914`](ZA0914-Order-the-elements-of-a-documentation-list.md) to order waits for that rule.
- Lists and tables are laid out as [`ZA0904`](ZA0904-Lay-out-the-items-of-a-documentation-list.md) describes.
- The fix re-wraps the text it writes at [`stanza_doc_max_line_length`](../options/stanza_doc_max_line_length.md).
- The rule reports nothing when [`stanza_doc_max_line_length`](../options/stanza_doc_max_line_length.md) is `0`, as for [`ZA0901`](ZA0901-Lay-out-a-documentation-comment.md).
- [Limitations](../Limitations.md) lists the documentation comments this rule leaves alone.
