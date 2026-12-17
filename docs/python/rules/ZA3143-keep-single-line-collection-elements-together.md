# ZA3143 - keep-single-line-collection-elements-together

**Level: minimal.**
Removes the blank line between two collection elements when each of them spans one line.

```python
# Before
kinds = [
    "application",

    "user",
]

# After
kinds = [
    "application",
    "user",
]
```

- The rule judges the elements of a list, a tuple in parentheses, a set and a dict.
- The rule is in no pair: it never shares a gap with [`ZA3141`](ZA3141-separate-multi-line-collection-elements.md) and [`ZA3142`](ZA3142-keep-multi-line-collection-elements-together.md),
  which judge a gap beside a multi-line element.
- A comment between the elements keeps the blank line, and so does a `# fmt: off` region.
- Black and `ruff format` remove the same blank lines, so the rule matters for a project that runs neither.

## C# counterpart

[ZA0143 - Keep single-line collection elements together](../../csharp/rules/ZA0143-Keep-single-line-collection-elements-together.md).

## JS counterpart

[`keep-single-line-object-members-together`](../../js/rules/keep-single-line-object-members-together.md)
and [`keep-single-line-array-elements-together`](../../js/rules/keep-single-line-array-elements-together.md).

## Rust counterpart

[`keep-single-line-elements-together`](../../rust/rules/keep-single-line-elements-together.md).

## Lua counterpart

[`keep-single-line-elements-together`](../../lua/rules/keep-single-line-elements-together.md).
