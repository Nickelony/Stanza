# separate-documented-siblings

**Level: stanza.**
Adds a blank line above a doc comment that documents a single-line item, so the documented item stands apart from the unit above it.

```rust
// Before
const FIRST: u8 = 1;
/// The size of the buffer.
const SIZE: u8 = 2;

// After
const FIRST: u8 = 1;

/// The size of the buffer.
const SIZE: u8 = 2;
```

- A doc comment is a `///` or a `/** */` comment.
  A `////` or `/***` banner and an empty `/**/` are plain comments, which [`separate-commented-siblings`](separate-commented-siblings.md) judges.
- A doc comment can follow another comment on the same line, as in `/* a */ /// b`.
  The rule ignores `///` inside a block comment.
- A run of comments that holds a doc comment belongs to this rule, so the blank line goes above the first comment of the run.
  `separate-commented-siblings` leaves such a run alone, whether or not this rule is on.
- The rule asks for the gap only when both neighbors span one line, because [`separate-multi-line-constructs`](separate-multi-line-constructs.md) owns the others.
  An attribute on its own line makes its item span several.
- The parser attaches a doc comment to the item below it across blank lines, in a block as in a file,
  so the rule still puts the line above the doc comment.
  [`keep-doc-comment-with-item`](keep-doc-comment-with-item.md) removes the blank lines below it in the same fix.
- A doc comment above a statement or an expression documents nothing, and rustc's `unused_doc_comments` lint flags it.
  It is a plain comment, which `separate-commented-siblings` judges.
  So is one above a macro call or an `extern` block, which rustc flags too, while a `macro_rules!` stays documented.
- Above a match arm a doc comment documents nothing either, and no rule judges it.
- An item inside a function body, such as a `fn` or a `struct`, stays documented.
- A plain comment between the doc comment and the blank line keeps that blank line,
  so the doc comment and the plain comment stand between two blank lines.
- The rule judges the items of a block, a file, a `mod`, an `impl`, a `trait` or an `extern` block.
  [`separate-documented-fields-and-variants`](separate-documented-fields-and-variants.md) judges the fields of a `struct` and the variants of an `enum`.
- `rustfmt` keeps the blank line and adds none, so it keeps the fix.

## C# counterpart

[ZA0015 - Separate a documented sibling](../../csharp/rules/ZA0015-Separate-a-documented-sibling.md).

## Python counterpart

None. A Python docstring sits in the body of its unit and not above it.

## JS counterpart

[`separate-documented-siblings`](../../js/rules/separate-documented-siblings.md).

## Lua counterpart

[`separate-documented-siblings`](../../lua/rules/separate-documented-siblings.md).
