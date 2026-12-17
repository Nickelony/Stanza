# separate-file-header

**Level: stanza.**
Adds a blank line below the header of a file: its inner doc comments, its inner attributes,
and the comments that open the file above a first `use`, `extern crate` or `mod`.

```rust
// Before
//! Totals of an order.
#![allow(dead_code)]
fn total() {}

// After
//! Totals of an order.
#![allow(dead_code)]

fn total() {}
```

```rust
// Before
// Copyright (c) Acme.
// Licensed under the MIT license.
use std::fmt;

// After
// Copyright (c) Acme.
// Licensed under the MIT license.

use std::fmt;
```

- The inner doc comments, `//!` and `/*! */`, and the inner attributes, `#![...]`, are part of the header above any first item.
- The plain comments that open the file, or that stand below the inner doc comments and attributes, are part of the header
  when the first item is a `use`, an `extern crate` or a `mod`.
- Those comments are the first run of comment lines, which a blank line ends.
  A comment that a blank line sets apart from the run leads the item below it.
- A comment above any other first item moves with that item, so the rule reports nothing for it.
  Such a comment may describe the item.
- A run that holds a paired `// #region` or `// #endregion` marker is no header, so the rule leaves its gap as written,
  and the region rules judge the lines beside the marker.
  The inner doc comments and attributes above such a run are still a header.
- A doc comment of the first item moves with that item, so the blank line goes above the doc comment.
- The blank line below the imports belongs to [`separate-import-section`](separate-import-section.md).
- A file with a header and no item has nothing to separate.
- `rustfmt` keeps the blank line and adds none, so it keeps the fix.

## C# counterpart

[ZA0022 - Separate the file header](../../csharp/rules/ZA0022-Separate-the-file-header.md).

## Python counterpart

[ZA3022 - separate-file-header](../../python/rules/ZA3022-separate-file-header.md).

## JS counterpart

[`separate-file-header`](../../js/rules/separate-file-header.md).

## Lua counterpart

[`separate-file-header`](../../lua/rules/separate-file-header.md).
