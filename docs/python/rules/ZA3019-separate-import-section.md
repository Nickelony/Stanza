# ZA3019 - separate-import-section

**Level: recommended.**
Separates a run of imports from the first statement below it.

```python
# Before
import os
import sys
logger = make_logger()

# After
import os
import sys

logger = make_logger()
```

- A run is the `import` and `from ... import` statements in a row, in a module or in a body, such as a function that imports lazily.
- [Ruff's formatter](https://docs.astral.sh/ruff/settings/#lint_isort_lines-after-imports) requires at least one blank line after imports.
  Black also inserts a blank line in this example.
- A comment directly above the statement below moves with it, so the blank line goes above the comment.
- Two multi-line imports in a row stay together, and the gap above a function or class belongs to the formatter.
- The blank lines between import groups belong to [`ZA3020`](ZA3020-separate-import-groups.md).

## C# counterpart

[ZA0019 - Separate the import section](../../csharp/rules/ZA0019-Separate-the-import-section.md).

## JS counterpart

[`separate-import-section`](../../js/rules/separate-import-section.md).

## Rust counterpart

[`separate-import-section`](../../rust/rules/separate-import-section.md).

## Lua counterpart

[`separate-import-section`](../../lua/rules/separate-import-section.md).
