# separate-import-groups

**Level: stanza.**
Adds a blank line between two neighboring imports of different origins,
so the standard library, the other crates and the crate itself read as three groups.

```rust
// Before
use std::fmt;
use serde::Serialize;
use crate::total::Total;

// After
use std::fmt;

use serde::Serialize;

use crate::total::Total;
```

- The origins are `std`, `core` and `alloc`; every other crate; and `crate`, `self` and `super`.
  The first segment of the path decides, so `use ::serde` is another crate.
- An `extern crate` counts as an import of its crate.
- Two imports of one origin stay as written, and the rule removes no blank line.
- A comment directly above an import moves with it, so the blank line goes above the comment.
- The order of the groups belongs to `rustfmt`'s `group_imports = "StdExternalCrate"`, which writes the same three groups
  and is unstable. Stable `rustfmt` keeps the blank lines and adds none, so it keeps the fix.

## C# counterpart

[ZA0020 - Separate the import groups](../../csharp/rules/ZA0020-Separate-the-import-groups.md).

## Python counterpart

[ZA3020 - separate-import-groups](../../python/rules/ZA3020-separate-import-groups.md).

## JS counterpart

[`separate-import-groups`](../../js/rules/separate-import-groups.md).
