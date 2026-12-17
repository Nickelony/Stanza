# ZA3020 - separate-import-groups

**Level: stanza.**
Adds a blank line between two neighboring imports of different kinds.

```python
# Before
from __future__ import annotations
import os
from pathlib import Path
from .models import Order

# After
from __future__ import annotations

import os

from pathlib import Path

from .models import Order
```

- The kinds come from the syntax, not from the module an import names:
  `from __future__ import`, `import`, an absolute `from ... import` and a relative `from . import`.
- Two imports of one kind stay as written, and the rule removes no blank line.
- A group of one import gets a blank line between it and each neighbor of another kind, as a longer group does.
- A comment directly above an import moves with it, so the blank line goes above the comment.
- The rule judges the imports of a module and of a body, such as a function that imports lazily,
  and only the gap between two imports. [`ZA3019`](ZA3019-separate-import-section.md) owns the gap below the last one.

## Formatters

Black and `ruff format` keep the blank lines between imports.
`isort` and Ruff `I001` write the blank lines between the sections of imports, such as the standard library and the third-party packages.

Inside a section they put the `import` lines above the `from` lines and remove the blank line between the two,
so they undo the line this rule writes there, unless `lines_between_types = 1` in isort or `lines-between-types = 1` in Ruff keeps it.
A `from __future__` import and a relative import each take a section of their own, so the sorters write those blank lines too.

- `last-word = "stanza"`, the default, keeps the rule at the `stanza` level, and `stanza-py` runs after the import sorter.
- `last-word = "formatter"` turns the rule off, for a project that runs the sorter on its own,
  as [Working with formatters](../Working-with-formatters.md#who-has-the-last-word) says.

## C# counterpart

[ZA0020 - Separate the import groups](../../csharp/rules/ZA0020-Separate-the-import-groups.md).

## JS counterpart

[`separate-import-groups`](../../js/rules/separate-import-groups.md).

## Rust counterpart

[`separate-import-groups`](../../rust/rules/separate-import-groups.md).
