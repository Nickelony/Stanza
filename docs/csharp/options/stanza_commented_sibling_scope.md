# stanza_commented_sibling_scope

Controls whether [`ZA0016`](../rules/ZA0016-Separate-a-commented-sibling.md) also separates a commented element of a delimited list.
Default: `all`.
Read by [`ZA0016`](../rules/ZA0016-Separate-a-commented-sibling.md),
and by the [single-line tight rules](../../Terms.md) of the delimited lists, which leave it the gaps it takes:
[`ZA0103`](../rules/ZA0103-Keep-single-line-accessors-together.md),
[`ZA0113`](../rules/ZA0113-Keep-single-line-switch-sections-together.md),
[`ZA0123`](../rules/ZA0123-Keep-single-line-switch-expression-arms-together.md),
[`ZA0133`](../rules/ZA0133-Keep-single-line-initializer-members-together.md),
[`ZA0143`](../rules/ZA0143-Keep-single-line-collection-elements-together.md),
[`ZA0153`](../rules/ZA0153-Keep-single-line-arguments-together.md),
[`ZA0163`](../rules/ZA0163-Keep-single-line-parameters-together.md) and
[`ZA0173`](../rules/ZA0173-Keep-single-line-declarators-together.md).

| Value         | Effect                                                                                     |
| ------------- | ------------------------------------------------------------------------------------------ |
| `all`         | the rule judges the statements, the members, the imports and the elements of each list     |
| `blocks`      | the rule judges the statements, the members and the imports, and leaves each list alone    |
| anything else | as `all`                                                                                   |

```csharp
// Before
var options = new Options
{
	Name = "a",
	// Count = 2,
	Size = 3,
};

// After
var options = new Options
{
	Name = "a",

	// Count = 2,
	Size = 3,
};
```

```csharp
// Unchanged with blocks
var options = new Options
{
	Name = "a",
	// Count = 2,
	Size = 3,
};
```

- With `all`, the tight rule of a list leaves the blank line above a comment that leads an element to `ZA0016`, where that rule is on.
  That takes in a documentation comment, `///` or `/** */`: C# documents only declarations, so in a list it is a plain comment.
- [`ZA0015`](../rules/ZA0015-Separate-a-documented-sibling.md) judges only declarations, never a list, so the key leaves it alone.
- The tight rule still removes the blank lines of the other single-line gaps of the list.
- With `blocks`, the tight rule owns every single-line gap of its list,
  so it removes the blank line above a comment where it is on.
- A pragma that silences `ZA0016` over a gap hands the gap back to the tight rule.
- The value reaches only lists, so it never changes a container [`ZA0054`](../rules/ZA0054-Keep-the-two-units-of-a-container-together.md) judges:
  such a container of exactly two units is judged the same under either value.
- A list of two elements follows the value like any other.
- CSharpier drops the blank line above a comment in some lists,
  as [Working with formatters](../Working-with-formatters.md#layout-that-csharpier-undoes) says,
  and `blocks` keeps `ZA0016` out of every list, though it still judges the import directives.
- [The gap rules](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap) say which rule owns a gap that holds a comment.
