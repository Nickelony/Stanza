# stanza_markup_doc_reprint

Controls whether the `<member>` bodies in documentation XML are rewritten, and which documentation clean-ups the rewrite applies.
Default: `off`.
Read by stanza-markup alone.

| Value         | Effect                                                                                                                                                            |
| ------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `off`         | the tool skips the reprint, but markup rules can still change a member body                                                                                        |
| `members`     | the body of every member is rewritten, except the [bodies a reprint leaves as written](../../markup/Markup-behavior.md#bodies-a-reprint-leaves-as-written)        |
| `cleanup`     | as `members`, and the clean-ups of the `stanza` level apply too, each unless its own line sets it to `none` or `default`               |
| anything else | `off`, and the tool reports a warning                                                                                                                             |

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

- `members` and `cleanup` lay out each body with the `stanza_doc_*` keys, `stanza_max_line_length`,
  and the standard `max_line_length`, `tab_width` and `indent_size` keys.
- Under `members`, a documentation clean-up applies only where a `dotnet_diagnostic` line enables its rule.
- Under `cleanup`, the clean-ups of [`ZA0903`](../rules/ZA0903-Remove-documentation-padding.md), [`ZA0908`](../rules/ZA0908-Keep-the-slash-of-a-self-closing-tag-tight.md),
  [`ZA0909`](../rules/ZA0909-Write-an-empty-element-as-a-self-closing-tag.md) and [`ZA0910`](../rules/ZA0910-Capitalize-the-documentation-text.md) to [`ZA0914`](../rules/ZA0914-Order-the-elements-of-a-documentation-list.md) apply,
  the ones the `stanza` level enables in a C# comment.
  A line that enables [`ZA0907`](../rules/ZA0907-Separate-the-slash-of-a-self-closing-tag.md) spaces the slash instead.
- `cleanup` decides each clean-up as the build decides it at the `stanza` level, which names every one,
  so `dotnet_analyzer_diagnostic.severity` and `dotnet_analyzer_diagnostic.category-Stanza.Layout.severity` reach none of them.
- A clean-up's own severity line wins.
  Set it to `none` or `default` to turn the clean-up off, or to `suggestion` to enable it.
- The clean-ups are a value of this key, not a level the tool reads, because the levels ship as `.globalconfig` files the tool never reads,
  and the tool takes every other setting from `.editorconfig`.
- A project at the `stanza` level sets `cleanup`, and a project at another level sets `members` and the severity lines of the rules it wants.
- [`ZA2902`](../../markup/tool/ZA2902-Reprint-the-body-of-a-documentation-member.md) is the diagnostic `check --format msbuild` reports for each rewritten body.
- A rewritten body starts each list item on its own line, and writes a blank line between two paragraphs as `<para>` elements,
  whether or not [`ZA0904`](../rules/ZA0904-Lay-out-the-items-of-a-documentation-list.md) and [`ZA0902`](../rules/ZA0902-Mark-documentation-paragraphs.md) are [enabled](../../Terms.md).
- The [reprint](../../Terms.md) changes only the member bodies.
  The blank-line rules, the markup slash pair and the empty-element rule never act inside a member while it is on,
  so a body it leaves as written stays whole; they still act between members.
- The analyzer does not reprint, so it still reports inside a member.
- A [`stanza_doc_max_line_length`](stanza_doc_max_line_length.md) of `0` turns the reprint off whatever this key says.
- A file the reprint rewrites belongs in `.csharpierignore`, as [Working with formatters](../Working-with-formatters.md#documentation-xml) says.
- [Markup behavior](../../markup/Markup-behavior.md#what-it-changes) says which clean-ups a reprint applies, and what the tool leaves alone.
