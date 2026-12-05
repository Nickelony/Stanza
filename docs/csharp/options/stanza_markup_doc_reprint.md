# stanza_markup_doc_reprint

Controls whether the `<member>` bodies in documentation XML are rewritten.
Default: `off`.
Read by stanza-markup alone; the analyzer ignores it.

| Value         | Effect                                                                                                                                                                              |
| ------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `off`         | every member body is left as it is                                                                                                                                                  |
| `members`     | the body of every member is rewritten, except the [bodies a reprint leaves as written](../../markup/Markup-behavior.md#bodies-a-reprint-leaves-as-written) |
| anything else | `off`, and the tool reports a warning                                                                                                                                               |

With `stanza_max_line_length = 12`, `members` rewrites this body:

```xml
<!-- Before -->
<member name="X">
  <summary>alpha beta gamma</summary>
</member>

<!-- After -->
<member name="X">
  <summary>
  alpha beta
  gamma
  </summary>
</member>
```

- `members` lays out each body with the `stanza_doc_*` keys, `stanza_max_line_length`,
  and the standard `max_line_length`, `tab_width` and `indent_size` keys.
- [`ZA2902`](../../markup/tool/ZA2902-Reprint-the-body-of-a-documentation-member.md) is the diagnostic `check --format msbuild` reports for each rewritten body.
- A rewritten body starts each list item on its own line, and writes a blank line between two paragraphs as `<para>` elements,
  whether or not [`ZA0904`](../rules/ZA0904-Lay-out-the-items-of-a-documentation-list.md) and [`ZA0902`](../rules/ZA0902-Mark-documentation-paragraphs.md) are [enabled](../../Terms.md).
- The [reprint](../../Terms.md) changes only the member bodies.
  The blank-line rules, the markup slash pair and the empty-element rule never act inside a member while it is on,
  so a body it leaves as written stays whole; they still act between members.
- The analyzer does not reprint, so it still reports inside a member.
- The `--reprint` option rewrites member bodies whatever this key says,
  and a [`stanza_doc_max_line_length`](stanza_doc_max_line_length.md) of `0` turns the reprint off whatever either says.
- A file the reprint rewrites belongs in `.csharpierignore`, as [Working with formatters](../Working-with-formatters.md#documentation-xml) says.
- [Markup behavior](../../markup/Markup-behavior.md#what-it-changes) says which clean-ups a reprint applies, and what the tool leaves alone.
