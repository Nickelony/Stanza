# gather-loose-members

**Level: stanza.**
Removes the blank lines between the members of a loose run that holds more than three members,
so a type does not read as a column of lines that each stand alone.

```rust
// Before
struct Totals {
    sum: u32,

    count: u32,

    max: u32,

    min: u32,
}

// After
struct Totals {
    sum: u32,
    count: u32,
    max: u32,
    min: u32,
}
```

- A member is a single-line item of a file, a `mod`, an `impl`, a `trait` or an `extern` block,
  a field of a `struct`, tuple struct or `union` declaration or of a variant, or a variant of an `enum`.
- A loose run, what ends it, and how a member that sits tight or that another rule asks to set apart counts
  are those of [`gather-loose-statements`](gather-loose-statements.md), with the same limit of three.
- A doc comment and an attribute on its own line end a run, as the comment makes the gap commented and the attribute makes the member multi-line.
- A comment that trails the comma of a field or variant ends a run.
- The rule never removes a blank line that another enabled rule would write back,
  so a run that [`separate-item-groups`](separate-item-groups.md) or [`separate-visibility-groups`](separate-visibility-groups.md) ends is counted up to that gap.
- A `use` declaration belongs to the import rules, and the blank line [`separate-import-section`](separate-import-section.md) asks for below the imports stays.
- The statements of a block belong to [`gather-loose-statements`](gather-loose-statements.md).
- `rustfmt` adds no blank line between items, fields or variants, so it keeps the fix.

## C# counterpart

[ZA0053 - Gather a run of loose members](../../csharp/rules/ZA0053-Gather-a-run-of-loose-members.md),
whose limit is [`stanza_max_loose_run_size`](../../csharp/options/stanza_max_loose_run_size.md).

## Python counterpart

[ZA3053 - gather-loose-members](../../python/rules/ZA3053-gather-loose-members.md).

## JS counterpart

[`gather-loose-members`](../../js/rules/gather-loose-members.md).
