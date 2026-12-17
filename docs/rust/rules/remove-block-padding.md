# remove-block-padding

**Level: minimal.**
Removes the blank lines between a brace and the first or last line of its body.

```rust
// Before
fn process(order: Order) -> Order {

    log(&order);
    order

}

// After
fn process(order: Order) -> Order {
    log(&order);
    order
}
```

- A body counts when it holds statements or items:
  the body of a `fn`, a block under an `if`, a loop or `unsafe`, and the items of a `mod`, an `impl`, a `trait` and an `extern` block.
- A body that holds only comments counts too, so it reads as a body with statements does.
  The blank lines above the first comment and below the last go.
  A run between the comments is no padding and stays, and [`collapse-extra-blank-lines`](collapse-extra-blank-lines.md) cuts it to one.
- A body with a comment after its opening brace on the same line stays as written.
- The rule differs from `rustfmt` below the opening brace of a `mod`, in an `extern` block,
  and in a body of a `fn`, an `if`, a loop, an `unsafe` block or a closure that holds only comments.
- `rustfmt` keeps those padding lines, as [Working with rustfmt](../Working-with-rustfmt.md#gaps-rustfmt-writes) lists,
  but never writes them back, so the two never undo each other.
- The fields of a `struct`, the variants of an `enum` and the arms of a `match` are no such body.
- Only whitespace is removed. A comment under the opening brace stays tight under it,
  and a comment above the closing brace stays tight above it.
- An empty block has no first or last line, so it stays as written.
- The rule leaves the padding inside a macro body alone.
- `#[rustfmt::skip]`, in either spelling and in a `cfg_attr`, keeps the marked item as written.
- `rustfmt` removes most of these blank lines itself,
  so the rule matters most for a project without `rustfmt` and for the files that `rustfmt` skips.
  [Working with rustfmt](../Working-with-rustfmt.md#gaps-rustfmt-writes) lists the ones it keeps.
- No rule asks for a blank line in this gap, so the rule has no pair and no owner order.

## C# counterpart

[ZA0203 - Remove brace padding](../../csharp/rules/ZA0203-Remove-brace-padding.md).

## Python counterpart

[ZA3203 - remove-block-padding](../../python/rules/ZA3203-remove-block-padding.md).

## JS counterpart

None. JS Stanza leaves the padding beside braces to Prettier.

## Lua counterpart

[`remove-block-padding`](../../lua/rules/remove-block-padding.md).
