# keep-attribute-with-item

**Level: minimal.**
Removes the blank lines below an outer attribute, so it stands directly above the attribute, doc comment or item it leads to.

```rust
// Before
#[derive(Debug)]

#[allow(dead_code)]

struct Point;

// After
#[derive(Debug)]
#[allow(dead_code)]
struct Point;
```

- The rule judges the attributes of an item, a field, a variant, a parameter, a match arm and a statement.
- An inner attribute, `#![...]`, applies to the body around it and not to an item, so the rule leaves the lines around it alone.
- If a comment sits in the gap, the rule reports nothing, and the gap stays as written.
- A blank line between a doc comment and the attribute below it belongs to [`keep-doc-comment-with-item`](keep-doc-comment-with-item.md).
- `rustfmt` keeps the blank line, so the rule has work after it.
- Clippy's `empty_line_after_outer_attr` reports the gap above an item. The rule has its own level and fix.

## C# counterpart

[ZA0701 - Keep an attribute with its declaration](../../csharp/rules/ZA0701-Keep-an-attribute-with-its-declaration.md).

## Python counterpart

[ZA3701 - keep-decorator-with-definition](../../python/rules/ZA3701-keep-decorator-with-definition.md).

## JS counterpart

[`keep-decorator-with-declaration`](../../js/rules/keep-decorator-with-declaration.md).
