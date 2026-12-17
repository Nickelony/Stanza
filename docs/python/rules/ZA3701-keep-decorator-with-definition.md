# ZA3701 - keep-decorator-with-definition

**Level: minimal.**
Removes the blank lines between two decorators, and between the last decorator and the function or class it decorates.

```python
# Before
@dataclass(frozen=True)

@total_ordering

class Version:
    major: int

# After
@dataclass(frozen=True)
@total_ordering
class Version:
    major: int
```

- The rule judges the decorators of a function, an `async` function and a class, at any depth.
- If a comment sits between two decorators or below the last one, the rule reports nothing, and the gap stays as written.
  A comment that trails a decorator on its line is not in the gap.
- A `# fmt: off` region keeps its blank lines.
- Black and `ruff format` remove the same blank lines, and pycodestyle `E304` reports a blank line below a decorator,
  so the rule matters for a project that runs no formatter.

## C# counterpart

[ZA0701 - Keep an attribute with its declaration](../../csharp/rules/ZA0701-Keep-an-attribute-with-its-declaration.md).

## JS counterpart

[`keep-decorator-with-declaration`](../../js/rules/keep-decorator-with-declaration.md).

## Rust counterpart

[`keep-attribute-with-item`](../../rust/rules/keep-attribute-with-item.md).
