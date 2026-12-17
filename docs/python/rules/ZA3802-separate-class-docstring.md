# ZA3802 - separate-class-docstring

**Level: minimal.**
Adds a blank line below a class docstring, as [PEP 257](https://peps.python.org/pep-0257/#multi-line-docstrings) recommends.

```python
# Before
class Order:
    """A customer order."""
    id: int
    total: float

# After
class Order:
    """A customer order."""

    id: int
    total: float
```

- A string literal counts as the docstring only when it opens the class body.
- A comment that leads the next statement stays with it, so the blank line goes above the comment.
  A blank line on either side of the comment satisfies the rule.
- A method or nested class directly below the docstring takes its spacing from Black or `ruff format`.
- A docstring alone in the body or on the same line as the next statement leaves no gap to judge.
- A `# noqa: ZA3802` on the next statement or its first leading comment keeps the gap as written.
- [`ZA3017`](ZA3017-separate-member-groups.md) separates runs of fields and attributes independently.

## C# counterpart

None. A C# documentation comment stands above the class.

## JS counterpart

None. A JSDoc block stands above the class.
