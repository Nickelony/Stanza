# ZA3017 - separate-member-groups

**Level: stanza.**
Separates runs of two or more fields or attributes of one kind from their neighbors in a class.

```python
# Before
class Order:
    id: int
    total: float
    LIMIT = 10
    STEP = 2

# After
class Order:
    id: int
    total: float

    LIMIT = 10
    STEP = 2
```

- A field is an annotated assignment, as in a dataclass, and an attribute is an assignment without an annotation.
- Members group by kind, so a run of fields stands apart from a run of attributes.
- [`ZA3802`](ZA3802-separate-class-docstring.md) separates the class docstring from the first statement below it.
- The gaps beside a method or a nested class belong to the formatters, so this rule leaves them as written.
- A lone attribute stays tight against the member beside it.

## C# counterpart

[ZA0017 - Separate member groups](../../csharp/rules/ZA0017-Separate-member-groups.md).

## JS counterpart

[`separate-member-groups`](../../js/rules/separate-member-groups.md).

## Rust counterpart

[`separate-item-groups`](../../rust/rules/separate-item-groups.md).
