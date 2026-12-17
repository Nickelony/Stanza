# ZA3054 - keep-two-units-together

**Level: stanza.**
Removes the blank line between the only two units of a container when each spans one line.

```python
# Before
def describe(data):
    result = give_result(data)

    return result

# After
def describe(data):
    result = give_result(data)
    return result
```

A function docstring is documentation and no unit, as the `///` comment of a C# member lies outside its body:

```python
# Before
def indent_width(self, number: int) -> int:
    """Reads the width of the whitespace that opens a line."""
    line = self.lines[number - 1]

    return len(line)

# After
def indent_width(self, number: int) -> int:
    """Reads the width of the whitespace that opens a line."""
    line = self.lines[number - 1]
    return len(line)
```

- A container is a module, a class body, a function body, or the body of a compound statement.
- A comment between the two units, a trailing comment included, keeps the blank line.
- A unit that spans several lines keeps the blank line, and [`ZA3001`](ZA3001-separate-multi-line-constructs.md) asks for it.
- The rule skips a container that holds a function, a class, an import, a shebang, or a module or class docstring,
  because a formatter forces the gap there.
- A function docstring does not count as a unit, so a docstring above exactly two single-line statements leaves a pair.
  The blank line below the docstring is the gap of [`ZA3905`](ZA3905-keep-docstring-with-body.md) and [`ZA3801`](ZA3801-separate-docstring-from-body.md), never of this rule.
- This rule takes priority over every other rule at the gap.
  When it is disabled or silenced, only the keep rules `ZA3057` to `ZA3064` can remove the blank line.
  Only [`ZA3013`](ZA3013-separate-jump-statements.md#options) can add one, before an unrelated value return.

## C# counterpart

[ZA0054 - Keep the two units of a container together](../../csharp/rules/ZA0054-Keep-the-two-units-of-a-container-together.md).

## JS counterpart

[`keep-two-units-together`](../../js/rules/keep-two-units-together.md).

## Rust counterpart

[`keep-two-units-together`](../../rust/rules/keep-two-units-together.md).

## Lua counterpart

[`keep-two-units-together`](../../lua/rules/keep-two-units-together.md).
