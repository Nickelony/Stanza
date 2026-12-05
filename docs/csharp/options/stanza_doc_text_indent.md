# stanza_doc_text_indent

Controls where the text of an element stands among the levels of [`stanza_doc_indent_size`](stanza_doc_indent_size.md).
Default: `nested`.
Read by the documentation layout rules, such as [`ZA0901`](../rules/ZA0901-Lay-out-a-documentation-comment.md),
and by the stanza-markup [reprint](../../Terms.md).

| Value         | Effect                                                                 |
| ------------- | ---------------------------------------------------------------------- |
| `nested`      | one level inside the tags that wrap it                                 |
| `aligned`     | at the level of those tags                                             |
| anything else | one level inside the tags, as `nested`, and the tool reports a warning |

The example shows both styles with `stanza_doc_indent_size = 2` and `stanza_doc_block_elements` at `sections`,
so the summary takes its block form:

```csharp
// nested - the text stands one level inside the tags that wrap it
/// <summary>
///   Binds the options of the sample.
/// </summary>
/// <remarks>
///   <para>
///     The section is read once at startup.
///   </para>
/// </remarks>

// aligned - the text stands at the level of those tags
/// <summary>
/// Binds the options of the sample.
/// </summary>
/// <remarks>
///   <para>
///   The section is read once at startup.
///   </para>
/// </remarks>
```

The style decides nothing while [`stanza_doc_indent_size`](stanza_doc_indent_size.md) is `0`.
