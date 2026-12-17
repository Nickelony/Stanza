# ZA3142 - keep-multi-line-collection-elements-together

**Level: opt-in.**
Removes the blank line between two collection elements when either of them spans more than one line.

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
- The rule is the tight half of the pair with [`ZA3141`](ZA3141-separate-multi-line-collection-elements.md).
  Where both are enabled, this rule owns the gaps it judges and `ZA3141` writes none of them,
  as [the pair table](../../../py/docs/Rule-map.md#pairs-and-their-default-halves) says.
- A comment between the elements keeps the blank line, and so does a `# fmt: off` region.
- A pair of single-line collection elements belongs to [`ZA3143`](ZA3143-keep-single-line-collection-elements-together.md).
- Black and `ruff format` remove the same blank lines, so the rule agrees with them.
  No level enables it, but `last-word = "formatter"` turns it on at the `stanza` level in place of `ZA3141`.

## C# counterpart

[ZA0142 - Keep multi-line collection elements together](../../csharp/rules/ZA0142-Keep-multi-line-collection-elements-together.md).

## JS counterpart

None. To leave these gaps as written in JS, disable
[`separate-multi-line-object-members`](../../js/rules/separate-multi-line-object-members.md)
and [`separate-multi-line-array-elements`](../../js/rules/separate-multi-line-array-elements.md).
