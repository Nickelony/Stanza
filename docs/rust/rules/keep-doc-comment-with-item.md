# keep-doc-comment-with-item

**Level: minimal.**
Removes the blank lines between an outer doc comment and the attribute or item below it.

```rust
// Before
/// Adds two numbers.

#[inline]
pub fn add(a: u32, b: u32) -> u32 {
    a + b
}

// After
/// Adds two numbers.
#[inline]
pub fn add(a: u32, b: u32) -> u32 {
    a + b
}
```

- A doc comment is a `///` or `/** */` comment. It documents the item below it, a field or a variant included.
- One above a statement, an expression, a match arm, a macro call or an `extern` block documents nothing,
  as [`separate-documented-siblings`](separate-documented-siblings.md) says,
  so the rule leaves the blank lines below it, as below a plain comment.
- A blank line between two doc comments stays, because no rule owns it.
- An inner doc comment, `//!` or `/*! */`, documents the body around it, so the rule leaves it alone.
- If a plain comment sits in the gap, the rule reports nothing, and the gap stays as written.
- A blank line between an attribute and a doc comment below it belongs to [`keep-attribute-with-item`](keep-attribute-with-item.md).
- `rustfmt` keeps the blank line, so the rule has work after it.
- Clippy's `empty_line_after_doc_comments` reports the same gap. The rule has its own level and fix.

## C# counterpart

[ZA0905 - Keep a documentation comment with its declaration](../../csharp/rules/ZA0905-Keep-a-documentation-comment-with-its-declaration.md).

## Python counterpart

None. A docstring stands below its header, so [ZA3905 - keep-docstring-with-body](../../python/rules/ZA3905-keep-docstring-with-body.md) judges another gap.

## JS counterpart

[`keep-jsdoc-block-with-declaration`](../../js/rules/keep-jsdoc-block-with-declaration.md).

## Lua counterpart

[`keep-doc-comment-with-declaration`](../../lua/rules/keep-doc-comment-with-declaration.md).
