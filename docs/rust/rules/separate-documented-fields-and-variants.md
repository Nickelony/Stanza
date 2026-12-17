# separate-documented-fields-and-variants

**Level: stanza.**
Adds a blank line above a doc comment that documents a single-line field or variant, so the documented member stands apart from the one above it.

```rust
// Before
struct Buffer {
    first: u8,
    /// The size of the buffer.
    size: usize,
}

// After
struct Buffer {
    first: u8,

    /// The size of the buffer.
    size: usize,
}
```

- The rule judges the fields of a `struct`, a tuple struct, a `union` and a variant, and the variants of an `enum`.
  [`separate-documented-siblings`](separate-documented-siblings.md) judges items.
- A doc comment is what `separate-documented-siblings` reads as one, and a run of comments that holds one goes with its field,
  so the blank line goes above the first comment of the run.
- The rule asks for the gap only when both neighbors span one line,
  because [`separate-multi-line-fields-and-variants`](separate-multi-line-fields-and-variants.md) owns the others.
  A doc comment alone never makes a field span several lines.
- A gap that holds a comment links no run, so [`keep-member-runs-together`](keep-member-runs-together.md)
  and [`gather-loose-members`](gather-loose-members.md) leave it to this rule, in any table order.
- `rustfmt` keeps the blank line and adds none, so it keeps the fix.

## C# counterpart

[ZA0015 - Separate a documented sibling](../../csharp/rules/ZA0015-Separate-a-documented-sibling.md), which judges the members of a type.
Rust gives the fields and variants a rule of their own, at Stanza, so a team that keeps them tight turns it off alone.

## Python counterpart

None. A Python docstring sits in the body of its unit and not above it.

## JS counterpart

[`separate-documented-siblings`](../../js/rules/separate-documented-siblings.md), which judges the members of a class.
