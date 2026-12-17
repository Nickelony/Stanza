# ZA0021 - Separate the file-scoped namespace

**Suggestion, on by default.**
Adds a blank line between a file-scoped namespace declaration and its first member,
because the declaration ends with a semicolon and no brace sets the member apart.

```csharp
// Before
namespace App;
class Widget
{
	internal int Count;
}

// After
namespace App;

class Widget
{
	internal int Count;
}
```

- A comment before the member belongs to the member, so the blank line lands above the comment.
- A comment after the semicolon belongs to the header, so the blank line lands below the last line of a multi-line one.
- The [gap](../../Terms.md) *before* the header belongs to `ZA0019` when an import section sits above it.
- An import section after the header moves the gap below that section to `ZA0019`,
  and this rule reports nothing.
- The rule leaves an existing blank line before the first member alone.
- A directive in the gap, such as `#region`, keeps the gap as written.
- The rule leaves a brace-bodied namespace alone.
- [StyleCop SA1516](https://github.com/DotNetAnalyzers/StyleCopAnalyzers/blob/master/documentation/SA1516.md) calls for a blank line after a file-scoped namespace.
  CSharpier inserts it before the type in the example above.
