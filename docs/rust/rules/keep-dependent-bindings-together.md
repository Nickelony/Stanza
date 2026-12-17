# keep-dependent-bindings-together

**Level: opt-in.**
Removes the blank lines between single-line `let` statements whose values read the name bound directly above.

```rust
// Before
let file = handle.file()?;

let bytes = file.bytes()?;

let stream = Stream::new(bytes);

// After
let file = handle.file()?;
let bytes = file.bytes()?;
let stream = Stream::new(bytes);
```

- Each `let` binds one plain name, `x` or `mut x`, and the value of the next one reads that name.
  A destructuring `let` and a `let … else` end the chain.
- A name counts as read as [`keep-guard-with-binding`](keep-guard-with-binding.md) reads one,
  apart from a name read inside a closure or a nested `fn`, which counts for nothing here, as in C#.
- A comment, a multi-line `let` and a `let` that shares its line with another statement end the chain, as in C#.
- A blank line between two sections of a chain stays as written, a section being two bindings or more with no blank line between them.
  A lone binding beside a section joins it, and so do two lone bindings.
- A lone binding between two sections keeps both its blank lines, so it joins neither.
- The rule owns the gaps inside a chain and asks for no blank line around it.
  A blank line another rule asks for inside the group goes above the group instead, as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- `rustfmt` adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0061 - Keep dependent bindings together](../../csharp/rules/ZA0061-Keep-dependent-bindings-together.md).

## Python counterpart

[ZA3061 - keep-dependent-bindings-together](../../python/rules/ZA3061-keep-dependent-bindings-together.md).

## JS counterpart

[`keep-dependent-bindings-together`](../../js/rules/keep-dependent-bindings-together.md).

## Lua counterpart

[`keep-dependent-bindings-together`](../../lua/rules/keep-dependent-bindings-together.md).
