# separate-item-groups

**Level: stanza.**
Separates a run of two or more neighboring items of one kind from the items beside it, in a file, a `mod`, an `impl`, a `trait` or an `extern` block.

```rust
// Before
const MIN: u32 = 0;
const MAX: u32 = 9;
static NAME: &str = "a";
fn new() {}
fn add() {}

// After
const MIN: u32 = 0;
const MAX: u32 = 9;

static NAME: &str = "a";

fn new() {}
fn add() {}
```

- The kinds are those of the syntax: `const`, `static`, `type`, `struct`, `enum`, `union`, `trait`, `impl`,
  `fn`, `mod`, `use`, `extern crate`, `macro_rules!` and a macro call.
- A region marker ends a group. [`separate-region-markers`](separate-region-markers.md) judges the gaps beside it.
- A lone item stays tight against its neighbor, unless another rule asks for the gap.
- The blank line below the imports that open a body belongs to [`separate-import-section`](separate-import-section.md).
- A multi-line item is set apart by [`separate-multi-line-constructs`](separate-multi-line-constructs.md) too,
  so an item below a multi-line `fn` takes a blank line where both rules are on, even in a run of its kind.
- A comment directly above an item moves with it, so the blank line goes above the comment.
  Its doc comments and attributes move with it too, with a blank line among them or not, so the blank line goes above the first of them.
- `rustfmt` keeps a blank line between items and adds none, so it keeps the fix.

## C# counterpart

[ZA0017 - Separate member groups](../../csharp/rules/ZA0017-Separate-member-groups.md).

## Python counterpart

[ZA3017 - separate-member-groups](../../python/rules/ZA3017-separate-member-groups.md).

## JS counterpart

[`separate-member-groups`](../../js/rules/separate-member-groups.md).
