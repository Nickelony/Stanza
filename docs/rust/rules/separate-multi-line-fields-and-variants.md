# separate-multi-line-fields-and-variants

**Level: stanza.**
Adds a blank line between two fields of a `struct` or two variants of an `enum` when either spans more than one line.

```rust
// Before
enum Shape {
    Dot,
    Square {
        side: u32,
        color: Color,
    },
    Line(u32),
}

// After
enum Shape {
    Dot,

    Square {
        side: u32,
        color: Color,
    },

    Line(u32),
}
```

- The rule judges the fields of a `struct`, a tuple struct, a `union` and a variant, and the variants of an `enum`.
- A field or variant spans several lines when its declaration does. Its attributes count as part of it, and a doc comment above it does not.
  [`separate-documented-fields-and-variants`](separate-documented-fields-and-variants.md) owns the gap above a documented single-line one.
  A comment that trails it stays on its line, so it spans one line still.
- A comment directly above a field or variant moves with it, so the blank line goes above the comment.
- The doc comments and attributes of a field or variant move with it, with a blank line among them or not,
  so the blank line goes above the first of them.
- A closing region marker stays with the field above it, so the blank line goes below the marker.
  An unmatched marker is a plain comment, so it moves with the field below.
- The rule is apart from [`separate-multi-line-constructs`](separate-multi-line-constructs.md),
  so a team that keeps fields and variants tight, as ripgrep and serde do, turns this rule off and keeps the other.
- `rustfmt` keeps the blank line and adds none, so it keeps the fix. It joins a short variant onto one line, which then needs no blank line.

## C# counterpart

[ZA0001 - Separate multi-line constructs](../../csharp/rules/ZA0001-Separate-multi-line-constructs.md), which judges the members of a type.
Rust gives the fields and variants a rule of their own.

## Python counterpart

[ZA3001 - separate-multi-line-constructs](../../python/rules/ZA3001-separate-multi-line-constructs.md),
which judges the statements of a class body, its fields among them.

## JS counterpart

[`separate-multi-line-constructs`](../../js/rules/separate-multi-line-constructs.md), which judges the members of a class, an interface and a type literal.
[`separate-multi-line-enum-members`](../../js/rules/separate-multi-line-enum-members.md) judges the members of an enum.
