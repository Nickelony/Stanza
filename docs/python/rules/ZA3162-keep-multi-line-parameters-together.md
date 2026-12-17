# ZA3162 - keep-multi-line-parameters-together

**Level: opt-in.**
Removes the blank line between two parameters when either of them spans more than one line.

```python
# Before
def connect(
    host: str,

    retry: Retry = Retry(
        attempts=3,
    ),

    timeout: float = 10.0,
) -> None:
    pass

# After
def connect(
    host: str,
    retry: Retry = Retry(
        attempts=3,
    ),
    timeout: float = 10.0,
) -> None:
    pass
```

- The rule judges the parameters of a function, an `async` function and a lambda.
- The rule is the tight half of the pair with [`ZA3161`](ZA3161-separate-multi-line-parameters.md).
  Where both are enabled, this rule owns the gaps it judges and `ZA3161` writes none of them,
  as [the pair table](../../../py/docs/Rule-map.md#pairs-and-their-default-halves) says.
- A comment between the elements keeps the blank line, and so does a `# fmt: off` region.
- A `*` or a `/` on a line of its own stands in the gap, so the rule leaves that gap as written.
- A pair of single-line parameters belongs to [`ZA3163`](ZA3163-keep-single-line-parameters-together.md).
- Black and `ruff format` remove the same blank lines, so the rule agrees with them.
  No level enables it, but `last-word = "formatter"` turns it on at the `stanza` level in place of `ZA3161`.

## C# counterpart

[ZA0162 - Keep multi-line parameters together](../../csharp/rules/ZA0162-Keep-multi-line-parameters-together.md).

## JS counterpart

None. To leave these gaps as written in JS, disable
[`separate-multi-line-parameters`](../../js/rules/separate-multi-line-parameters.md).
