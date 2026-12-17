# ZA3163 - keep-single-line-parameters-together

**Level: minimal.**
Removes the blank line between two parameters when each of them spans one line.

```python
# Before
def move(
    x: int,

    y: int,
) -> None:
    pass

# After
def move(
    x: int,
    y: int,
) -> None:
    pass
```

- The rule judges the parameters of a function, an `async` function and a lambda.
- The rule is in no pair: it never shares a gap with [`ZA3161`](ZA3161-separate-multi-line-parameters.md) and [`ZA3162`](ZA3162-keep-multi-line-parameters-together.md),
  which judge a gap beside a multi-line element.
- A comment between the elements keeps the blank line, and so does a `# fmt: off` region.
- A `*` or a `/` on a line of its own stands in the gap, so the rule leaves that gap as written.
- Black and `ruff format` remove the same blank lines, so the rule matters for a project that runs neither.

## C# counterpart

[ZA0163 - Keep single-line parameters together](../../csharp/rules/ZA0163-Keep-single-line-parameters-together.md).

## JS counterpart

[`keep-single-line-parameters-together`](../../js/rules/keep-single-line-parameters-together.md).

## Rust counterpart

[`keep-single-line-elements-together`](../../rust/rules/keep-single-line-elements-together.md).
