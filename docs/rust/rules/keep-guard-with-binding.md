# keep-guard-with-binding

**Level: opt-in.**
Removes the blank lines between the statements that bind the names a guard clause tests and that guard.

```rust
// Before
audit(id);
let customer = find(id);

if customer.is_none() {
    return None;
}

// After
audit(id);
let customer = find(id);
if customer.is_none() {
    return None;
}
```

- The guard is what [`separate-guard-clauses`](separate-guard-clauses.md) reads as one: an `if` guard tests its condition,
  and a `let … else` tests its value.
- The binding is a `let`, destructuring included, or an assignment of a plain name with `=`, and it may span several lines.
  A raw identifier and its plain spelling name the same binding, so `let r#answer = read();` binds `answer`.
- The guard tests a name when it reads it as a value: `customer` in `customer.is_none()`, but not `customer` in `order.customer`.
  A name a closure reads counts, and so does a name a macro writes as an argument.
- A name the format string of a standard formatting macro captures counts as a read too:
  `name` in `format!("{name}!")`, and `width` and `prec` in `{x:>width$.prec$}`.
  An escape such as `\u{a}` and a `{{` capture nothing, while a raw string reads its text as written.
- The macros are `format!`, `format_args!`, `print!`, `println!`, `eprint!`, `eprintln!`, `write!`, `writeln!`, `panic!`,
  `unreachable!`, `todo!`, `unimplemented!`, and the messages of `assert!`, `assert_eq!`, `assert_ne!` and their `debug_` forms.
  Each counts written bare or behind `std::`, `core::` or `alloc::`, so `my::format!` captures nothing.
- A comma in the generic arguments of a turbofish, as in `assert_eq!(x::<A, B>(), "{a}")`, shifts the message,
  so the rule reads the wrong string there.
- A name declared again inside the value read is no read of the outer one, in a macro or a format string too,
  as C# binds a name by its symbol.
- A name a macro binds, as `x` in `matches!(k, Some(x) if x > 0)`, still counts as a read of the outer name.
  That can join a guard and move the blank line that [`separate-checked-stanzas`](separate-checked-stanzas.md) writes.
- Assigning to `x` with `x = value` reads only `value`.
  A compound assignment such as `x += value` reads `x` too, as do `x.field = value` and `x[i] = value`.
- The parameters of a closure declare names in its body, `x` in `|(x, y)|` or `|&x|` included.
- A `fn`, `const` or `static` declares its name throughout its block, even above the declaration.
- A name inside a nested `fn` reads nothing, since a `fn` captures no local.
- A `let`, a `let … else` included, declares its names from its end to the end of its block,
  so a use before that `let` still reads the outer name.
- The pattern of an `if let` or a `while let` declares its names in the rest of the condition and in the body.
  The pattern of a match arm declares its names in its guard and its expression, and that of a `for` in its body.
- Neighboring bindings directly above the guard that bind a name it tests form one group with it.
  A binding the guard does not test ends the group, and the bindings above it stay apart.
- The guards below the first one, with no comment between them, are its chain, and a name any of them tests counts.
  The rule joins the group to the first guard, and [`keep-guard-clauses-together`](keep-guard-clauses-together.md) joins the chain.
- A comment in the group, a trailing comment included, ends it and keeps its blank line.
- The group and the chain are the checked stanza that [`separate-checked-stanzas`](separate-checked-stanzas.md) sets apart.
- The rule wins the gaps it judges, so the rules that add a blank line ask for none there.
  A blank line another rule asks for inside the group goes above the group instead, as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- `rustfmt` adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0058 - Keep a guard with its binding](../../csharp/rules/ZA0058-Keep-a-guard-with-its-binding.md).

## Python counterpart

[ZA3058 - keep-guard-with-binding](../../python/rules/ZA3058-keep-guard-with-binding.md).

## JS counterpart

[`keep-guard-with-binding`](../../js/rules/keep-guard-with-binding.md).

## Lua counterpart

[`keep-guard-with-binding`](../../lua/rules/keep-guard-with-binding.md).
