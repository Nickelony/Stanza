# keep-accumulator-with-loop

**Level: opt-in.**
Removes the blank lines between the statements that seed names and the loop below them that builds those names.

```rust
// Before
check(cart);

let mut total = 0;

let mut count = 0;

for item in &cart.items {
    total += item.price;
    count += 1;
}

// After
check(cart);

let mut total = 0;
let mut count = 0;
for item in &cart.items {
    total += item.price;
    count += 1;
}
```

- A seed is a single-line `let` of one plain name, or an assignment of a plain name with `=`,
  whose value reads no variable, such as `0`, `String::new()`, `Vec::new()`, `None` or `vec![]`.
  A name may stand in a seed only as the callee of a call.
- The loop is a `for`, a `while` or a `loop`.
  It builds a seed when its body assigns the name, through `*` or an index too.
- It also builds a seed when it calls a building method on it, directly or at the end of a chain such as `map.entry(key).or_insert(0)`.
  The building methods are `push`, `push_str`, `push_back`, `push_front`, `insert`, `extend`, `extend_from_slice`, `append`,
  `or_insert`, `or_insert_with` and `or_default`.
- A run of seeds directly above the loop joins it when the loop builds every seed of the run.
  A seed the loop does not build ends the run, so the seeds above it stay apart from the loop.
- A loop pattern or a local `let` can hide the seed. Updates to that local leave the gap above the loop alone.
- A closure or an item inside the loop builds nothing of it.
- A comment between two of them, a trailing comment included, keeps the blank line.
- The rule wins the gaps it judges, so [`separate-multi-line-constructs`](separate-multi-line-constructs.md) asks for none of them.
  A blank line another rule asks for inside the group goes above the group instead, as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- `rustfmt` adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0063 - Keep an accumulator with its loop](../../csharp/rules/ZA0063-Keep-an-accumulator-with-its-loop.md).

## Python counterpart

[ZA3063 - keep-accumulator-with-loop](../../python/rules/ZA3063-keep-accumulator-with-loop.md).

## JS counterpart

[`keep-accumulator-with-loop`](../../js/rules/keep-accumulator-with-loop.md).

## Lua counterpart

[`keep-accumulator-with-loop`](../../lua/rules/keep-accumulator-with-loop.md).
