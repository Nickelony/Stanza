# ZA0702 - Join neighboring attribute lists

**Suggestion, off by default.**
Joins neighboring attribute lists of one target into one list, with the attributes in the order they stand.

```csharp
// Before
[Obsolete("Use Bind.")]
[MethodImpl(MethodImplOptions.NoInlining)]
internal int Bind() => 1;

// After
[Obsolete("Use Bind."), MethodImpl(MethodImplOptions.NoInlining)]
internal int Bind() => 1;
```

- The rule judges the lists that [`ZA0703`](ZA0703-Split-an-attribute-list.md) judges,
  and leaves the lists of a parameter and of a type parameter alone for the reason that page gives.
- Lists join only when their written targets match, so `[return: A]` never joins `[B]`, `[assembly: A]` never joins `[module: B]`,
  and `[method: A]` and `[B]` on a method stay apart.
- The joined list stands where the first list stood, so an `[assembly:]` list keeps its place in the file.
- A comment or a directive between two lists keeps them apart in every [view](../../Terms.md) of the file,
  and so does a comment between a list's brackets and its attributes, or between two of its attributes.
  A list on more than one line stays apart too.
- A list with no declaration below it, as in code being typed, is left alone.
- A blank line between two lists of a declaration goes with the join,
  as [`ZA0701`](ZA0701-Keep-an-attribute-with-its-declaration.md) would remove it.
  A blank line between two `[assembly:]` or `[module:]` lists keeps them apart, because no rule removes it there.
- Lists on one line always join, since the join never widens the line.
  A list on a later line joins only while the joined line fits [`stanza_max_line_length`](../options/stanza_max_line_length.md),
  so a long run of lists fills each line from the first list.
- Where the declaration shares the line of its last list and spans no more lines, only lists on one line join.
  A join from a later line would make that declaration single-line, which changes the blank lines other rules ask for beside it.
- [`ZA0703`](ZA0703-Split-an-attribute-list.md) splits the lists instead.
  [The pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) names the [default half](../../Terms.md),
  and `ZA0703` owns the lists where both halves are enabled from one source.
- CSharpier keeps a joined list that fits its print width, as [Working with formatters](../Working-with-formatters.md#layout-that-agrees-with-csharpier) says.
