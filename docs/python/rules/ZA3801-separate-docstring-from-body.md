# ZA3801 - separate-docstring-from-body

**Level: opt-in.**
Adds a blank line between a function docstring and the first statement of its body, in every body.

```python
# Before
def describe(data):
    """Describes the data."""
    result = give_result(data)

    return result

# After
def describe(data):
    """Describes the data."""

    result = give_result(data)

    return result
```

The rule judges the gaps that [`ZA3905`](ZA3905-keep-docstring-with-body.md) judges,
and writes the blank line that rule removes:

- A comment directly below the docstring leads the statement below it, so the blank line goes above the comment.
- A blank line that already stands in the gap, above or below a comment, satisfies the rule.
- A nested function or class below the docstring is left to Black and `ruff format`,
  which write the blank line there, as they do beside every nested definition.
- A module docstring and a class docstring are the gaps of [`ZA3022`](ZA3022-separate-file-header.md)
  and [`ZA3802`](ZA3802-separate-class-docstring.md).
- A statement on the line of the docstring, after a `;`, keeps the gap as written.
- Black and `ruff format` keep the blank line, but pydocstyle `D202` forbids it,
  so a project that enables `D202` leaves this rule off.
- A `# noqa: ZA3801` on the first line of the statement below the docstring, or on the first comment that leads it,
  keeps the gap as written.
  With both rules enabled, a `# noqa: ZA3905` on the first line of that statement hands the gap to this rule.
- The tight rule is `ZA3905`, and no level enables this rule because the `recommended` level holds that one.
  [The pair table](../../../py/docs/Rule-map.md#pairs-and-their-default-halves) says what naming this rule does to the level
  and who owns the gap when both are enabled.

```python
# Before
def run():
    """Runs."""
    # Wait for the queue.
    drain()

# After
def run():
    """Runs."""

    # Wait for the queue.
    drain()

# Unchanged - a nested function below the docstring
def run():
    """Runs."""
    def helper(): ...

    return helper
```

## C# counterpart

None. A C# documentation comment stands above its member, outside the body.

## JS counterpart

None. A JSDoc block stands above its declaration, outside the body.
