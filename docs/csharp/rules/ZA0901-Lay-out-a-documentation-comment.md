# ZA0901 - Lay out a documentation comment

**Suggestion, off by default.**
Wraps the text of a documentation comment at the [configured width](../options/stanza_doc_max_line_length.md),
and writes an element that does not fit on one line as a block.

```csharp
// Before
/// <summary>Binds the options from the configuration section, validates them and lets the host fail at startup rather than at the first request.</summary>
/// <returns>The bound options.</returns>

// After
/// <summary>
/// Binds the options from the configuration section, validates them and lets the host fail at
/// startup rather than at the first request.
/// </summary>
/// <returns>The bound options.</returns>
```

- The width counts the whole line, its indentation, `/// ` marker and tags included,
  as [`stanza_doc_max_line_length`](../options/stanza_doc_max_line_length.md) says.
- The rule reports nothing when [`stanza_doc_max_line_length`](../options/stanza_doc_max_line_length.md) is `0`,
  which turns the documentation layout off.
- An element whose whole form - both tags included - fits on one line stays on one line,
  except the elements [`stanza_doc_block_elements`](../options/stanza_doc_block_elements.md) says take a block form.
- A blank `///` line inside an element is not this rule's:
  [`ZA0902`](ZA0902-Mark-documentation-paragraphs.md) owns a line that separates paragraphs,
  and [`ZA0903`](ZA0903-Remove-documentation-padding.md) owns one that separates nothing.
  A comment that holds such a line is left as written.
- An inline element such as `<c>` is never split across lines, even when its line exceeds the width, because it has no block form.
  The spaces between its words still collapse to one.
- A backtick code span is one word of the fill: it moves whole and keeps the spaces inside it, and a line break inside it becomes one space.
- Only a space, a tab and a line break separate words, so a character such as a form feed stays in its word.
- A word made of marks alone keeps the space the author wrote and stays with its neighbor.
  A closing mark, such as `?`, `,` or `)`, stays with the word before it, and an opening mark, `(`, `[` or `{`, with the word after it.
- So no line starts with a closing mark or ends on an opening one.
  `#, ?, and %`, `(* and ?)`, `[ U+0000 ]` and `( see above )` come out as written.
- No line after the first of a paragraph starts with a word that would read as Markdown there, such as `-`, `1.` or `|`.
  The word ends the line before instead, even past the width.
- A comment with a list for [`ZA0914`](ZA0914-Order-the-elements-of-a-documentation-list.md) to order waits for that rule.
- A `<list>` or a `<table>` is laid out with the comment, as [`ZA0904`](ZA0904-Lay-out-the-items-of-a-documentation-list.md) describes.
  Prose on both sides of a list gains a `<para>` pair around each run.
- [`ZA0902`](ZA0902-Mark-documentation-paragraphs.md) wraps a comment only as it writes the paragraphs,
  so enable both rules together: this one wraps the comment again whenever a later change widens a line.
- A top-level element that holds a `<code>` block, an `<include>` or an `<inheritdoc>` stays exactly as written,
  and the elements beside it are laid out.
- So does a top-level element with [Markdown whose lines carry meaning](../Limitations.md), such as a list.
- A comment that holds an element marked `xml:space="preserve"`, and one that shares its first or last line with code, is left alone whole,
  as [Limitations](../Limitations.md) lists with the others.
- A comment that holds an attribute value spanning lines is left alone whole too,
  for the reason [Limitations](../Limitations.md) gives.
- With this rule [enabled](../../Terms.md), a `/** */` comment opens its markers on their own lines,
  even when its text fits on one line.
  Each text line it writes starts with ` * `, whether or not the comment had stars.
- A block whose lines carry stars unevenly, some without one or at another column, is left alone, because the compiler reads those stars as text.
