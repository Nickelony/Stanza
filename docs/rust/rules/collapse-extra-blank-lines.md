# collapse-extra-blank-lines

**Level: minimal.**
Cuts a run of two or more blank lines to one.

```rust
// Before
struct Total(u32);



impl Total {}

// After
struct Total(u32);

impl Total {}
```

- The rule reads the runs between two statements or items, between the units of a list,
  and between a brace and the first or last line of its body.
- It also reads the runs between the last item of a file and the comments below it.
- It reads the runs between the comments of a body or a file that holds only comments.
- It reads the runs above the first item of a file, down to the doc comments and attributes of that item,
  and the runs below the inner attributes and `//!` doc comments that open the file.
- So two comments that a removed region leaves apart settle as they do when a hand deletes the region.
- A macro call or a `macro_rules!` definition counts as a first item too.
- The rule leaves the runs above the inner attributes or doc comments that open a file.
- A comment ends a run, so the blank lines on each side of it are two runs and each keeps one line.
- The fix removes the first lines of a run and keeps the last, so the kept line stays beside the text below.
- A string, a comment and a macro body stay as written, because their blank lines are text, not layout.
- The blank lines at the start of a file, and those below its last item or comment, are left to `rustfmt`.
- `#[rustfmt::skip]` keeps the lines inside the marked item as written.
- A rule that removes every blank line of a gap, such as [`remove-block-padding`](remove-block-padding.md), takes the gap first.
- `rustfmt` cuts each run to one too, so the rule matters for a project without `rustfmt` and for the files it skips.

## C# counterpart

[ZA0051 - Collapse extra blank lines](../../csharp/rules/ZA0051-Collapse-extra-blank-lines.md).
The cap is one blank line, as the C# default is, and no key changes it.

## Python counterpart

[ZA3051 - collapse-extra-blank-lines](../../python/rules/ZA3051-collapse-extra-blank-lines.md),
which allows two blank lines beside a module-level definition.

## JS counterpart

[`collapse-extra-blank-lines`](../../js/rules/collapse-extra-blank-lines.md).

## Lua counterpart

[`collapse-extra-blank-lines`](../../lua/rules/collapse-extra-blank-lines.md).
