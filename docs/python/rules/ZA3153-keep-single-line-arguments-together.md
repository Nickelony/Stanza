# ZA3153 - keep-single-line-arguments-together

**Level: minimal.**
Removes the blank line between two arguments when each of them spans one line.

```python
# Before
connect(
    host,

    port,
)

# After
connect(
    host,
    port,
)
```

- The rule judges the arguments of a call and the bases and keywords of a class.
- The rule is in no pair: it never shares a gap with [`ZA3151`](ZA3151-separate-multi-line-arguments.md) and [`ZA3152`](ZA3152-keep-multi-line-arguments-together.md),
  which judge a gap beside a multi-line element.
- A comment between the elements keeps the blank line, and so does a `# fmt: off` region.
- Black and `ruff format` remove the same blank lines, so the rule matters for a project that runs neither.

## C# counterpart

[ZA0153 - Keep single-line arguments together](../../csharp/rules/ZA0153-Keep-single-line-arguments-together.md).

## JS counterpart

[`keep-single-line-arguments-together`](../../js/rules/keep-single-line-arguments-together.md).

## Rust counterpart

[`keep-single-line-elements-together`](../../rust/rules/keep-single-line-elements-together.md).

## Lua counterpart

[`keep-single-line-elements-together`](../../lua/rules/keep-single-line-elements-together.md).
