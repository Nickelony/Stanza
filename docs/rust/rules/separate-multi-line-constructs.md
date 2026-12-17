# separate-multi-line-constructs

**Level: stanza.**
Adds a blank line between a statement or item that spans more than one line and its neighbors.

```rust
// Before
let order = load(id);
if order.closed {
    notify(&order);
}
log(&order);

// After
let order = load(id);

if order.closed {
    notify(&order);
}

log(&order);
```

- A unit spans several lines when it is a block, a call, a literal or a chain that breaks across lines, or a string that spans lines.
  An item with a body, such as a `fn`, an `impl` or a `struct`, is one.
- A row of `use` declarations is one block of imports however long each is, so two neighboring `use` declarations stay together.
- A comment directly above the unit moves with it, so the blank line goes above the comment.
  An unmatched region marker is a plain comment, so it moves with the unit below.
- The doc comments and attributes of a unit move with it, with a blank line among them or not, so the blank line goes above the first of them.
- Statements that share a line stay joined.
- The gap between a single-line statement and a multi-line value that ends the block belongs to the opt-in rule
  [`separate-multi-line-tail-expressions`](separate-multi-line-tail-expressions.md), because nearly every function ends in one.
- A value is one only where something uses it, so a `match` that ends a function with no return type is a statement, and this rule judges it.
- The fields of a `struct` and the variants of an `enum` belong to [`separate-multi-line-fields-and-variants`](separate-multi-line-fields-and-variants.md).
- A macro call is one unit. The rule judges no gaps inside it.
- `#[rustfmt::skip]` keeps the lines inside the marked item as written, and the gap above it is still judged.
- `rustfmt` keeps one blank line between items and statements and adds none, so this rule never fights it.

## C# counterpart

[ZA0001 - Separate multi-line constructs](../../csharp/rules/ZA0001-Separate-multi-line-constructs.md).

## Python counterpart

[ZA3001 - separate-multi-line-constructs](../../python/rules/ZA3001-separate-multi-line-constructs.md).

## JS counterpart

[`separate-multi-line-constructs`](../../js/rules/separate-multi-line-constructs.md).

## Lua counterpart

[`separate-multi-line-constructs`](../../lua/rules/separate-multi-line-constructs.md).
