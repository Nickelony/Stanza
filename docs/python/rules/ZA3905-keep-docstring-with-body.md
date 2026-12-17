# ZA3905 - keep-docstring-with-body

**Level: recommended.**
Removes the blank lines between a function docstring and the first statement of its body, in every body.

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

The rule judges a `def`, an `async def`, a method and a function nested in another,
  with a single-line or a multi-line docstring:

```python
# Before
class Reader:
    async def read(self):
        """Reads the next line.

        Returns None at the end of the file.
        """


        return await self.stream.readline()

# After
class Reader:
    async def read(self):
        """Reads the next line.

        Returns None at the end of the file.
        """
        return await self.stream.readline()
```

- The docstring is the first statement of the body, and it is a string literal. A string below another statement,
  or below the docstring, is no docstring and leaves its gap to the other rules.
- [`ZA3022`](ZA3022-separate-file-header.md) judges the gap below a module docstring
  and [`ZA3802`](ZA3802-separate-class-docstring.md) the gap below a class docstring.
- A comment in the gap keeps it as written, as [`ZA0905`](../../csharp/rules/ZA0905-Keep-a-documentation-comment-with-its-declaration.md) does.
- A nested function or class below the docstring keeps its blank line, because Black and `ruff format` write one there
  and pydocstyle `D202` allows it.
- Apart from a nested function or class, the rule removes the gap whatever statement follows it,
  such as a `with`, a loop or an import.
- Only whitespace is removed, and the blank line above the docstring is the gap of [`ZA3203`](ZA3203-remove-block-padding.md).
- The separating rule is [`ZA3801`](ZA3801-separate-docstring-from-body.md);
  [the pair table](../../../py/docs/Rule-map.md#pairs-and-their-default-halves) names the default half and the owner when both are enabled.
  No other rule asks for the gap, and [`ZA3054`](ZA3054-keep-two-units-together.md) leaves it, whatever the body holds.
- [PEP 257](https://peps.python.org/pep-0257/#one-line-docstrings) leaves no blank line after a single-line function docstring.
  [Ruff D202](https://docs.astral.sh/ruff/rules/blank-line-after-function-docstring/) also covers multi-line docstrings.
  Black and `ruff format` preserve the tight layout but can leave a blank line in place.

```python
# Before
def run():
    """Runs."""

    drain()

# After
def run():
    """Runs."""
    drain()

# Unchanged - a comment in the gap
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

[ZA0905 - Keep a documentation comment with its declaration](../../csharp/rules/ZA0905-Keep-a-documentation-comment-with-its-declaration.md).

## JS counterpart

[`keep-jsdoc-block-with-declaration`](../../js/rules/keep-jsdoc-block-with-declaration.md), the gap between a JSDoc block and the declaration below it.
