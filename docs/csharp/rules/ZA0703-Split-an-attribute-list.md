# ZA0703 - Split an attribute list

**Suggestion, off by default.**
Splits an attribute list that holds several attributes into one list for each, in the order they stand.

```csharp
// Before
[Obsolete("Use Bind."), MethodImpl(MethodImplOptions.NoInlining)]
internal int Bind() => 1;

// After
[Obsolete("Use Bind.")]
[MethodImpl(MethodImplOptions.NoInlining)]
internal int Bind() => 1;
```

- The rule judges the lists of a type, a member, an enum member, an accessor, a local function and a lambda,
  and the `[assembly:]` and `[module:]` lists of a file.
- It leaves the lists of a parameter and of a type parameter alone, as [`ZA0702`](ZA0702-Join-neighboring-attribute-lists.md) does,
  because they stand inside a signature, where `[In, Optional]` and `[In] [Optional]` read as one marker alike.
- Each new list takes the target of the list it comes from, so `[return: A, B]` becomes `[return: A]` and `[return: B]`.
- A list on a line of its own becomes lines of their own at its indentation.
  A list that shares its line stays on it, so `[A, B] public string Name { get; set; }` becomes `[A] [B] public string Name { get; set; }`.
- Each new list on a shared line adds a column, so the split can push the line past [`stanza_max_line_length`](../options/stanza_max_line_length.md),
  where [`ZA1001`](ZA1001-Shorten-a-long-line.md) reports it.
- A comment after the list stays after the last new list.
- A list with a comment between its brackets and its attributes, or between two of its attributes, stays as written,
  because the split would lose the comment or copy it.
  A list on more than one line stays as written too.
- A list with no declaration below it, as in code being typed, is left alone.
- [`ZA0702`](ZA0702-Join-neighboring-attribute-lists.md) joins the lists instead.
  This rule is the [default half](../../Terms.md) of the pair, and it owns the lists where both halves are enabled from one source.
  [The pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) lists the pair.
- CSharpier keeps the new lists, as [Working with formatters](../Working-with-formatters.md#layout-that-agrees-with-csharpier) says.
- `SA1133` of StyleCop asks for the same lists.
- `RCS1052` of Roslynator asks for the same lists, and also splits the lists of a parameter and of a type parameter, which this rule leaves alone.
