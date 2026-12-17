# ZA3152 - keep-multi-line-arguments-together

**Level: opt-in.**
Removes the blank line between two arguments when either of them spans more than one line.

```python
# Before
schedule(
    "nightly",
    retries=3,

    action=lambda job: (
        job.run()
    ),
)

# After
schedule(
    "nightly",
    retries=3,
    action=lambda job: (
        job.run()
    ),
)
```

- The rule judges the arguments of a call and the bases and keywords of a class.
- The rule is the tight half of the pair with [`ZA3151`](ZA3151-separate-multi-line-arguments.md).
  Where both are enabled, this rule owns the gaps it judges and `ZA3151` writes none of them,
  as [the pair table](../../../py/docs/Rule-map.md#pairs-and-their-default-halves) says.
- A comment between the elements keeps the blank line, and so does a `# fmt: off` region.
- A pair of single-line arguments belongs to [`ZA3153`](ZA3153-keep-single-line-arguments-together.md).
- Black and `ruff format` remove the same blank lines, so the rule agrees with them.
  No level enables it, but `last-word = "formatter"` turns it on at the `stanza` level in place of `ZA3151`.

## C# counterpart

[ZA0152 - Keep multi-line arguments together](../../csharp/rules/ZA0152-Keep-multi-line-arguments-together.md).

## JS counterpart

None. To leave these gaps as written in JS, disable
[`separate-multi-line-arguments`](../../js/rules/separate-multi-line-arguments.md).
