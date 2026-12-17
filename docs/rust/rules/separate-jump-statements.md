# separate-jump-statements

**Level: stanza.**
By default, adds a blank line above a `return`, `break` or `continue` when the stanza directly above it spans two or more lines.

```rust
// Before
let sum = items.iter().sum();
log(sum);
return sum;

// After
let sum = items.iter().sum();
log(sum);

return sum;
```

- The stanza is the statements directly above the jump that no blank line separates, back to the start of the block.
- A gap that another rule asks for ends the stanza, as does the gap this rule asks for above an earlier jump.
- A text settles the same whether that blank line was there before or is written in the same fix.
  A gap whose rule is silenced takes no blank line, so it does not end the stanza.
- A blank line that a keeping rule removes in the same fix ends no stanza. With [`keep-dependent-bindings-together`](keep-dependent-bindings-together.md) on,
  two bindings that a blank line parts, the second reading the first, become a stanza of two lines,
  and the fix writes a blank line above the `return` below them.
- A comment line between the statements counts as a line of the stanza, and a comment directly above the jump moves with it.
- A jump that opens its block and a labeled `break` or `continue` are left alone.
- A `return` without a semicolon at the end of a block is a jump too. The value of a block with no `return` is no jump.
- The rule has no tight counterpart; leave it disabled to keep jumps tight.
- `rustfmt` keeps one blank line between statements and adds none, so it keeps the fix.

## Options

| Key | Default | Effect |
| --- | --- | --- |
| `return-gaps` | `"multiline"` | `"multiline"` separates a value return after two or more lines. `"multiline-or-unrelated"` also separates it after one unrelated line. `"unrelated"` does the same, with an exception for calls on the returned name. |

A single line stays tight if it binds, writes or reads a value that the return reads.
The paths must match, or one must start with the other followed by a dot.
So `check(order)` stays tight above `return order.total`, and `check(order.total)` stays tight above `return order`.
Both `check(order.id)` and `order.refresh()` stand apart from `return order.total`.

A call contributes its full callee path and the values in its arguments.
An index contributes the path before the brackets and the values inside them.
The rule follows no path beyond a call or an index.
A capture counts, but a parameter that hides the name does not.

The rule treats a name such as `helpers::next` as one value.
So `helpers::next()` stays tight above `return helpers::next()`, but `helpers::one()` and `helpers.next()` stand apart.
The rule ignores generic arguments and skips paths that start with a type in angle brackets, such as `<T as Trait>::next`.

The rule skips qualified names inside macro arguments.
It reads macro arguments as tokens, so the parameter in `vec![|result: i32| result]` can count as a read of the outer `result`.
It reads a format string capture only in the [standard formatting macros](keep-guard-with-binding.md).

- With `"unrelated"`, a longer stanza can stay tight if every statement is a single-line method call directly on the one name returned.
  Parentheses around the name are allowed.
- A method call may be awaited. In `result.open().save()`, `save` acts on the value of `open()`, so the exception does not apply.
- `return result?` and `return result.value` do not return the name directly.
- The option leaves bare returns and other jumps alone. This rule never removes a blank line.
  [`keep-two-units-together`](keep-two-units-together.md) and [`keep-jump-with-binding`](keep-jump-with-binding.md) still win their gaps.
- [`--return-gaps`](../Configuration.md#command-line) sets the key for one run.

## C# counterpart

[ZA0013 - Separate a jump statement](../../csharp/rules/ZA0013-Separate-a-jump-statement.md).

## Python counterpart

[ZA3013 - separate-jump-statements](../../python/rules/ZA3013-separate-jump-statements.md).

## JS counterpart

[`separate-jump-statements`](../../js/rules/separate-jump-statements.md).

## Lua counterpart

[`separate-jump-statements`](../../lua/rules/separate-jump-statements.md).
