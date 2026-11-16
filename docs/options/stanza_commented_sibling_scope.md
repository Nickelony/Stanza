# stanza_commented_sibling_scope

Controls whether [`ZA0016`](https://github.com/Nickelony/Stanza/wiki/ZA0016-Separate-a-commented-sibling) also separates a commented element of a delimited list.
Default: `all`.
Read by [`ZA0016`](https://github.com/Nickelony/Stanza/wiki/ZA0016-Separate-a-commented-sibling),
and by the [single-line tight rules](https://github.com/Nickelony/Stanza/wiki/Terms) of the delimited lists,
such as [`ZA0133`](https://github.com/Nickelony/Stanza/wiki/ZA0133-Keep-single-line-initializer-members-together), which leave ZA0016 the gaps it takes.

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

- With `all`, the tight rule of a list leaves the blank line above a comment that leads an element to `ZA0016`
  where `ZA0016` is on, and still removes the blank lines of the other single-line gaps of the list.
- With `blocks`, the tight rule owns every single-line gap of its list,
  so it removes the blank line above a comment where it is on.
- A pragma that silences `ZA0016` over a gap hands the gap back to the tight rule.
- The value leaves a container of exactly two units alone: `ZA0016` writes the blank line above its comment under either value,
  because [`ZA0054`](https://github.com/Nickelony/Stanza/wiki/ZA0054-Keep-the-two-units-of-a-container-together) keeps a gap that holds a comment.
- CSharpier drops the blank line above a comment in some lists,
  as [Working with formatters](https://github.com/Nickelony/Stanza/wiki/Working-with-formatters#layout-that-csharpier-undoes) says,
  and `blocks` keeps `ZA0016` out of every list.
- [The gap rules](https://github.com/Nickelony/Stanza/wiki/Which-rule-owns-which-gap#a-comment-or-a-directive-in-a-gap) say which rule owns a gap that holds a comment.
