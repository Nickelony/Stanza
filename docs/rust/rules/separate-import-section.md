# separate-import-section

**Level: stanza.**
Adds a blank line between the imports that open a body and the first unit below them.

```rust
// Before
use std::fmt;
use crate::total::Total;
mod total;

// After
use std::fmt;
use crate::total::Total;

mod total;
```

- The section is the row of `use` and `extern crate` declarations that opens a file, a `mod`, a block or another body.
  The inner attributes and inner doc comments above it are no part of the row.
- A `use` below another unit opens no section, so the rule leaves it where it stands.
- The rule fires whether or not a neighbor spans several lines.
- A comment directly above the first unit moves with it, so the blank line goes above the comment.
  Its doc comments and attributes move with it too, with a blank line among them or not, so the blank line goes above the first of them.
- `rustfmt` keeps a blank line between items and adds none, so it keeps the fix.

## C# counterpart

[ZA0019 - Separate the import section](../../csharp/rules/ZA0019-Separate-the-import-section.md).

## Python counterpart

[ZA3019 - separate-import-section](../../python/rules/ZA3019-separate-import-section.md).

## JS counterpart

[`separate-import-section`](../../js/rules/separate-import-section.md).

## Lua counterpart

[`separate-import-section`](../../lua/rules/separate-import-section.md).
