# ZA3161 - separate-multi-line-parameters

**Level: stanza.**
Adds a blank line between two parameters when either of them spans more than one line.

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
- A parameter is its name with its annotation and its default.
- A `*` or a `/` on a line of its own stands in the gap, so the rule leaves that gap as written.
- Two single-line parameters stay as written, and [`ZA3163`](ZA3163-keep-single-line-parameters-together.md) judges them.
- A comment directly above an element moves with it, so the blank line goes above the comment.
- A gap that holds a tool directive, a region marker or a suppression comment stays as written, and so does a `# fmt: off` region.
- The rule is the separating half of the pair with [`ZA3162`](ZA3162-keep-multi-line-parameters-together.md);
  [the pair table](../../../py/docs/Rule-map.md#pairs-and-their-default-halves) names the default half and the owner when both are enabled.

## Formatters

Black and `ruff format` remove every blank line inside brackets, so they undo the line this rule writes.

- `last-word = "stanza"`, the default, keeps the rule at the `stanza` level, and `stanza-py format` runs the rules after the formatter,
  so the blank lines stay. Gate CI with `stanza-py format --check` instead of `black --check` or `ruff format --check`, which fail on them.
- `last-word = "formatter"` turns the rule off at the `stanza` level and turns on `ZA3162` in its place,
  as [Working with formatters](../Working-with-formatters.md#who-has-the-last-word) says.

## C# counterpart

[ZA0161 - Separate multi-line parameters](../../csharp/rules/ZA0161-Separate-multi-line-parameters.md).

## JS counterpart

[`separate-multi-line-parameters`](../../js/rules/separate-multi-line-parameters.md).

## Rust counterpart

[`separate-multi-line-elements`](../../rust/rules/separate-multi-line-elements.md).
