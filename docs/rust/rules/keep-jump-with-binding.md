# keep-jump-with-binding

**Level: opt-in.**
Removes the blank lines between a lone single-line binding and the `return`, the `break` or the value of the block below it that uses what it binds.

```rust
// Before
validate(order);
order.close();

let sum = order.total();

sum

// After
validate(order);
order.close();

let sum = order.total();
sum
```

- A binding that only names the value a jump gives is one step with the jump.
- The jump is a `return` or a `break` with a value, or the expression that ends a block with no semicolon.
  That last expression counts only in a block whose value something uses, such as a function with a return type or a closure.
  A labeled `break` is left alone.
- The value that ends a block is a jump here only. [`separate-jump-statements`](separate-jump-statements.md) reads a `return`, a `break` and a `continue`,
  so it asks for no blank line above such a value.
- The binding stands alone: it opens its block, or a blank line stands above it.
  A blank line another enabled rule writes there in the same pass counts, and one a keeping rule removes does not.
- A binding at the end of a longer stanza stays apart from the jump, so the rule never moves a blank line from one gap to another.
  It agrees with [`separate-jump-statements`](separate-jump-statements.md), which leaves the jump beside a single-line binding it reads.
- The binding is read as [`keep-guard-with-binding`](keep-guard-with-binding.md) reads one, and both statements span one line.
- A comment between the two, a trailing comment included, keeps the blank line.
- The rule wins the gap it judges, so the rules that add a blank line ask for none there.
  A blank line another rule asks for inside the group goes above the group instead, as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- A body of the two statements alone belongs to [`keep-two-units-together`](keep-two-units-together.md) while that rule is on.
- `rustfmt` adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0059 - Keep a jump with its binding](../../csharp/rules/ZA0059-Keep-a-jump-with-its-binding.md).

## Python counterpart

[ZA3059 - keep-jump-with-binding](../../python/rules/ZA3059-keep-jump-with-binding.md).

## JS counterpart

[`keep-jump-with-binding`](../../js/rules/keep-jump-with-binding.md).

## Lua counterpart

[`keep-jump-with-binding`](../../lua/rules/keep-jump-with-binding.md).
