# ZA3151 - separate-multi-line-arguments

**Level: stanza.**
Adds a blank line between two arguments when either of them spans more than one line.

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
- A keyword argument, a `*args` and a `**kwargs` are arguments too, in the order the call writes them.
- Two single-line arguments stay as written, and [`ZA3153`](ZA3153-keep-single-line-arguments-together.md) judges them.
- A comment directly above an element moves with it, so the blank line goes above the comment.
- A gap that holds a tool directive, a region marker or a suppression comment stays as written, and so does a `# fmt: off` region.
- The rule is the separating half of the pair with [`ZA3152`](ZA3152-keep-multi-line-arguments-together.md);
  [the pair table](../../../py/docs/Rule-map.md#pairs-and-their-default-halves) names the default half and the owner when both are enabled.

## Formatters

Black and `ruff format` remove every blank line inside brackets, so they undo the line this rule writes.

- `last-word = "stanza"`, the default, keeps the rule at the `stanza` level, and `stanza-py format` runs the rules after the formatter,
  so the blank lines stay. Gate CI with `stanza-py format --check` instead of `black --check` or `ruff format --check`, which fail on them.
- `last-word = "formatter"` turns the rule off at the `stanza` level and turns on `ZA3152` in its place,
  as [Working with formatters](../Working-with-formatters.md#who-has-the-last-word) says.

## C# counterpart

[ZA0151 - Separate multi-line arguments](../../csharp/rules/ZA0151-Separate-multi-line-arguments.md).

## JS counterpart

[`separate-multi-line-arguments`](../../js/rules/separate-multi-line-arguments.md).

## Rust counterpart

[`separate-multi-line-elements`](../../rust/rules/separate-multi-line-elements.md).

## Lua counterpart

[`separate-multi-line-arguments`](../../lua/rules/separate-multi-line-arguments.md).
