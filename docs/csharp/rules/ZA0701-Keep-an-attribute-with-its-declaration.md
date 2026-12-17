# ZA0701 - Keep an attribute with its declaration

**Suggestion, on by default.**
Keeps an attribute list directly above the declaration it applies to by removing the blank lines between two lists,
and between the last list and the declaration.

```csharp
// Before
[Obsolete("Use Bind.")]

[MethodImpl(MethodImplOptions.NoInlining)]

internal int Bind() => 1;

// After
[Obsolete("Use Bind.")]
[MethodImpl(MethodImplOptions.NoInlining)]
internal int Bind() => 1;
```

- The rule judges the lists of a type, a member, an enum member, an accessor, a local function, a lambda, a parameter and a type parameter.
- An `[assembly:]` or `[module:]` list applies to the file and not to a declaration, so the rule leaves the lines around it alone.
- If a comment or a directive sits in the [gap](../../Terms.md), the rule reports nothing, and the gap stays as written;
  a comment that trails the `]` on its line is not in the gap.
- A list with no declaration below it, as in code being typed, is left alone.
- [`ZA0905`](ZA0905-Keep-a-documentation-comment-with-its-declaration.md) owns the blank line between a documentation comment and the first list,
  so no gap has both as its owner.
