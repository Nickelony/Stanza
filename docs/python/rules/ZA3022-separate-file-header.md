# ZA3022 - separate-file-header

**Level: stanza.**
Adds a blank line below the shebang, the encoding line, the header comments and the module docstring.
The header comments are the comments that open the file, except a trailing directive that looks forward.
Above a first statement other than the module docstring or an import, they end at the last directive that judges the whole file.

```python
# Before
#!/usr/bin/env python
# -*- coding: utf-8 -*-
"""Close orders."""
import sys

# After
#!/usr/bin/env python
# -*- coding: utf-8 -*-

"""Close orders."""

import sys
```

```python
# Before
# Copyright (c) Acme.
# Licensed under the MIT license.
import sys

# After
# Copyright (c) Acme.
# Licensed under the MIT license.

import sys
```

- The shebang and the encoding line form one unit, the preamble.
  The encoding line counts on line one, or on line two when line one is a comment or blank.
- The comments that open the file are one unit, whatever the first statement is.
  The unit is the first run of comment lines, which a blank line ends.
  A comment that a blank line sets apart from it keeps leading the statement below.
- At the end of the run, directly above the statement, a directive that looks forward stays with the statement
  and is not part of the header, such as `# pylint: disable-next=`, `# pyre-fixme`, `# fmt: off`, `# yapf: disable` or `# isort: off`.
- The header ends above the first comment of the run that opens a [suppression block](ZA3403-separate-suppression-blocks.md),
  such as a `# pylint: disable=` that a later `enable` closes, because the block keeps that comment and the comments below it.
- The blank line of such a header goes directly below it, above any comment that leads the opening comment,
  whether or not a blank line stands below the opening comment.
- Above the module docstring or an import, every other comment is part of the header, a directive too.
  `# noqa`, `# nosec`, `# pragma: no cover` and `# fmt: skip` are examples that affect only their own line.
  `# type: ignore`, `# mypy:`, `# pyright:`, `# pyre-strict`, `# pylint: disable=`, `# ruff: noqa: E501` and `# isort: skip_file`
  are examples that judge the whole file.
- A run that holds a paired `# region` or `# endregion` marker is no header, so the rule leaves its gap as written,
  whether or not a blank line stands below the marker, as `ZA0022` leaves a gap that holds a `#region`.
- A marker below the opening comment of a suppression block counts for nothing here, because the block keeps it.
- While [`ZA3407`](ZA3407-remove-empty-regions.md) is on, the run is read as if the empty regions it removes were gone.
- The comments of such a run lead the statement below, and [`ZA3401`](ZA3401-separate-region-markers.md) judges the lines beside the marker.
- A `# fmt: off` with no `# fmt: on` above the last comment of the run is part of the header.
  The region it opens runs to the end of the file, so the rule leaves the gap below the header as written.
- Above any other first statement the header ends at its last directive that judges the whole file,
  such as `# type: ignore` or `# mypy: strict`.
- A comment below that directive, or any comment when the run has none, moves with the statement,
  so the blank line goes above the comment. Such a comment may describe the statement.
- Above a function or a class the gap belongs to the formatter, which writes no blank line there,
  so the rule leaves the comments above a definition as written, whatever directive they hold.
- The module docstring is the first string statement of the file.
  A string below another statement is not a docstring and is left alone.
- The blank line below the module docstring is the one Black and `ruff format` force, so the formatters never undo it.
  Both formatters also keep the blank line this rule writes below a comment.
- `from __future__ import` statements are imports, and [`ZA3019`](ZA3019-separate-import-section.md) owns the blank line below them.
- A file with a header and no statement has nothing to separate.

## C# counterpart

[ZA0022 - Separate the file header](../../csharp/rules/ZA0022-Separate-the-file-header.md),
the plain comments that open a C# file.

## JS counterpart

[`separate-file-header`](../../js/rules/separate-file-header.md), which separates the comments that open a JS file.
[`separate-directives`](../../js/rules/separate-directives.md) separates the shebang and the directive prologue.

## Rust counterpart

[`separate-file-header`](../../rust/rules/separate-file-header.md).

## Lua counterpart

[`separate-file-header`](../../lua/rules/separate-file-header.md).
