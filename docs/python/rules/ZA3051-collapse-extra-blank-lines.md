# ZA3051 - collapse-extra-blank-lines

**Level: minimal.**
Removes the blank lines of a run past one, or past two in a gap of the module beside a definition.

```python
# Before
total = 0



count = 0

# After
total = 0

count = 0

# Unchanged - two blank lines beside a top-level definition
import os


def main():
    pass
```

- A gap of the module beside a definition is one above or below a top-level function or class, decorators included,
  or below a top-level statement that ends in one. Black and `ruff format` write two blank lines there, so the run keeps two.
- Every other run keeps one: in a body, between the methods of a class, inside brackets and at the ends of the file.
- The fix removes the first lines of a run and keeps the last ones, so the kept lines stay beside the text below.
- A comment ends a run, so the blank lines on each side of it are two runs and each keeps its cap.
  A comment inside a top-level gap beside a definition keeps the cap of two on both of its sides.
- A blank line inside a string is text, so the rule leaves it, and so does a `# fmt: off` region.
- A rule that removes every blank line of a gap, such as [`ZA3054`](ZA3054-keep-two-units-together.md),
  takes the run where it is on, and the rule judges what is left on the next pass.
- The cap never removes the last blank line of a run, so no rule that asks for a blank line writes it back.
- Black and `ruff format` cap a run at two at the top level and one in a body, and pycodestyle `E303` reports a run past those caps.
- Between two plain top-level statements the formatters keep two lines where the rule allows one.
  The rule is stricter there, but it never writes a line the formatter removes, so the two never fight.
- The rule has no key for the cap, because a cap above the formatters' would fight them.

## C# counterpart

[ZA0051 - Collapse extra blank lines](../../csharp/rules/ZA0051-Collapse-extra-blank-lines.md).

## JS counterpart

[`collapse-extra-blank-lines`](../../js/rules/collapse-extra-blank-lines.md).

## Rust counterpart

[`collapse-extra-blank-lines`](../../rust/rules/collapse-extra-blank-lines.md).

## Lua counterpart

[`collapse-extra-blank-lines`](../../lua/rules/collapse-extra-blank-lines.md).
