# ZA0304 - Use an expression body for a single-line value member

**Suggestion, off by default.**
Gives a property, indexer or accessor an expression body when its signature and single statement fit within the line width.

```csharp
// Before
public int Count
{
	get { return _items.Count; }
}

// After
public int Count => _items.Count;
```

- A property or indexer whose only accessor is a getter becomes one expression-bodied member,
  unless the property has an initializer, which an expression-bodied member cannot take.
- Otherwise, each accessor whose body is one statement becomes an expression body,
  such as `get => _items.Count;`.
- [`stanza_max_line_length`](../options/stanza_max_line_length.md) decides whether the member fits,
  as it does for [`ZA0302`](ZA0302-Use-an-expression-body-for-a-single-line-member.md).
- A member that fits only with the expression on its own line gets that shape,
  and [`stanza_multi_line_member_part`](../options/stanza_multi_line_member_part.md) decides whether the arrow counts, the same as for `ZA0302`.
- A `with` expression or a query keeps its block where only that shape fits and `stanza_multi_line_member_part` counts the body, as for `ZA0302`.
- A getter or other accessor keeps its block when a `throw` needs parentheses, as for `ZA0302`.
- `ZA0303` judges only expression bodies, so both can be [enabled](../../Terms.md).
- A project below C# 6.0 gets no report. An accessor needs C# 7.0, and so does a body that throws.
