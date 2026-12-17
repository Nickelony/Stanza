# ZA0015 - Separate a documented sibling

**Suggestion, on by default.**
Adds a blank line above the documentation comment that leads a single-line declaration, so the comment stays with the declaration it documents.

```csharp
// Before
private int _first;
/// <summary>The size of the buffer.</summary>
private int _size;

// After
private int _first;

/// <summary>The size of the buffer.</summary>
private int _size;
```

A plain comment above a unit is [`ZA0016`](ZA0016-Separate-a-commented-sibling.md)'s, which sits at a higher level,
because a plain comment inside a run of statements is a matter of taste where a documented member is not:

```csharp
// Unchanged - a plain comment, which ZA0016 judges
private int _first;
// The size of the buffer.
private int _size;
```

- The rule judges the declarations that C# documents: the types, members, enum members and delegates of a type, enum, namespace or file.
  It also judges a local function, because [`ZA0905`](ZA0905-Keep-a-documentation-comment-with-its-declaration.md) keeps a documentation comment with one,
  though the compiler warns about it there.
- A `///` or `/** */` comment above an import directive, a namespace, a statement other than a local function or a list element documents nothing,
  so it is a plain comment, which `ZA0016` judges.
- A documentation comment is a `///` or a `/** */` comment above a declaration, whether or not it holds a tag such as `<summary>`.
  It has to stand on the line directly above the declaration, with no blank line between them.
- With a blank line there, this rule stays quiet.
  Where [`ZA0905`](ZA0905-Keep-a-documentation-comment-with-its-declaration.md) is on, it removes that blank line above a member or a local function,
  and this rule asks for the blank line above on the next pass.
- A run of comments that holds a documentation comment belongs to this rule, as it travels with its unit as one.
  The blank line goes above the first line of the run, never between the comment and the unit and never below the unit.
- The rule judges only a [gap](../../Terms.md) where both units span one line.
  A member with an attribute on its own line spans two, so [`ZA0001`](ZA0001-Separate-multi-line-constructs.md) owns the gap above its documentation comment.
  An attribute on the line of the member leaves the unit single-line, and the rule judges it.
- The rule stays quiet for the first unit of a container, for a gap that already holds a blank line or a directive,
  and for a comment that trails the previous unit's line.
- The grouping and import rules leave a gap that this rule reports to it, so the blank line is reported once;
  [the gap rules](../Which-rule-owns-which-gap.md#gaps-and-owners) list them.
  Where the rule is off, they judge the gap by their own terms.
- A comment or directive in the gap follows [the gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap).
- The file header never holds a documentation comment, so [`ZA0022`](ZA0022-Separate-the-file-header.md) and this rule never meet.
- [StyleCop SA1514](https://github.com/DotNetAnalyzers/StyleCopAnalyzers/blob/master/documentation/SA1514.md) calls for a blank line above a documentation header unless it opens its scope.
  CSharpier adds the line above a documented field or enum member.
  It leaves the gap above a local function as written.
