# ZA3141 - separate-multi-line-collection-elements

**Level: stanza.**
Adds a blank line between two collection elements when either of them spans more than one line.

```python
# Before
handlers = [
    ConfigurationHandler(
        kind="application",
    ),
    ValidationHandler(
        kind="application",
    ),
]

# After
handlers = [
    ConfigurationHandler(
        kind="application",
    ),

    ValidationHandler(
        kind="application",
    ),
]
```

- The rule judges the elements of a list, a tuple in parentheses, a set and a dict.
- A dict entry is the key with its value, and a `**mapping` entry is its value.
- A tuple without parentheses, such as `a, b = b, a` or the subscript `x[a, b]`, is no list the rule judges.
- Two single-line collection elements stay as written, and [`ZA3143`](ZA3143-keep-single-line-collection-elements-together.md) judges them.
- A comment directly above an element moves with it, so the blank line goes above the comment.
- A gap that holds a tool directive, a region marker or a suppression comment stays as written, and so does a `# fmt: off` region.
- The rule is the separating half of the pair with [`ZA3142`](ZA3142-keep-multi-line-collection-elements-together.md);
  [the pair table](../../../py/docs/Rule-map.md#pairs-and-their-default-halves) names the default half and the owner when both are enabled.

## Formatters

Black and `ruff format` remove every blank line inside brackets, so they undo the line this rule writes.

- `last-word = "stanza"`, the default, keeps the rule at the `stanza` level, and `stanza-py format` runs the rules after the formatter,
  so the blank lines stay. Gate CI with `stanza-py format --check` instead of `black --check` or `ruff format --check`, which fail on them.
- `last-word = "formatter"` turns the rule off at the `stanza` level and turns on `ZA3142` in its place,
  as [Working with formatters](../Working-with-formatters.md#who-has-the-last-word) says.

## C# counterpart

[ZA0141 - Separate multi-line collection elements](../../csharp/rules/ZA0141-Separate-multi-line-collection-elements.md).

## JS counterpart

[`separate-multi-line-object-members`](../../js/rules/separate-multi-line-object-members.md)
and [`separate-multi-line-array-elements`](../../js/rules/separate-multi-line-array-elements.md).

## Rust counterpart

[`separate-multi-line-elements`](../../rust/rules/separate-multi-line-elements.md).

## Lua counterpart

[`separate-multi-line-table-fields`](../../lua/rules/separate-multi-line-table-fields.md).
