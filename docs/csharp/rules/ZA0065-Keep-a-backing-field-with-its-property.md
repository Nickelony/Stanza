# ZA0065 - Keep a backing field with its property

**Suggestion, off by default.**
Removes the blank line between a private field and the property directly below it when only that property uses the field.

```csharp
// Before
private string _name = "";

public string Name
{
	get => _name;
	set => SetField(ref _name, value);
}

// After
private string _name = "";
public string Name
{
	get => _name;
	set => SetField(ref _name, value);
}
```

- A class, struct or record can declare the field, with explicit or implicit private access.
  The declaration must name one field. Constants and fixed buffers do not qualify.
- The property and field must both be static or both belong to the instance.
  A use in an expression body or a `get`, `set` or `init` body counts, including a use through `this` or the type.
- The rule checks the field symbol. A local with the same name does not count.
  A reference through another instance, a direct `nameof(_name)` reference or an unresolved use of the name prevents the join.
- A reference elsewhere in the type, even in a constructor, an initializer or a nested type, leaves the gap alone.
  The rule skips partial types and properties, and types with syntax errors or conditional directives.
- A comment or directive in the gap keeps it open, including a trailing comment or a documentation comment.
  An attribute belongs to the property, so the blank line above the attribute can go.
- A separating rule moves its [boundary above the field](../Which-rule-owns-which-gap.md#the-boundary-of-a-kept-group).
  The rule never moves a declaration. StyleCop SA1201 can require fields to precede all properties.
