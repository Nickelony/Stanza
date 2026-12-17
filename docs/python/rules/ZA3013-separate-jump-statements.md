# ZA3013 - separate-jump-statements

**Level: stanza.**
By default, adds a blank line above a `return`, `raise`, `break` or `continue` when the stanza directly above it spans two or more lines.

```python
# Before
def close(order_id):
    order = load(order_id)
    validate(order)
    order.close()
    return order

# After
def close(order_id):
    order = load(order_id)
    validate(order)
    order.close()

    return order
```

With the default [`return-gaps`](#options), one line above keeps the jump tight.
For example, `order = load(order_id)` directly above `return order` stays as it is.

- The stanza is the statements directly above the jump that no blank line separates and no other enabled rule asks to separate.
  A statement that spans several lines is a stanza of several lines.
- A function docstring is no line of the stanza, so the first statement below one reads as the first of its body.
- A comment directly above the jump moves with it, so the blank line goes above the comment.
- A jump that opens its block is left alone.
- Where [`ZA3012`](ZA3012-separate-guard-clauses.md) also asks for the gap, the guard rule reports it.
- The rule has no tight counterpart; leave it disabled to keep jumps tight.

## Options

| Key | Default | Effect |
| --- | --- | --- |
| `return-gaps` | `"multiline"` | Selects when to set a `return` with a value apart from the stanza above it. |

- `multiline` adds the blank line only after a stanza of two or more lines.
- `multiline-or-unrelated` also adds it after one line when that line and the return share no value.
- `unrelated` does the same but leaves a longer stanza tight when each statement fits on one line
  and calls a method directly on the name the return hands back.

For example, both opt-ins set `return result` apart from a lone `audit()`.
They leave it tight below `result, count = load()`, `check(result)` or `result.normalize()`.

Any statement on the preceding line can bind or read a value the return reads, even before a semicolon.
A captured name counts. A lambda parameter, a comprehension target or a type parameter that shadows the name does not.
An annotation alone binds no value, but `items[result]: int` reads `items` and `result`.

The rule compares whole paths, including the name of a called method.
A path matches itself, a parent or a descendant.

- `check(order)` stays tight above `return order.total`, as does `check(order.total)` above `return order`.
- `check(order.id)` takes a blank line above `return order.total` because the paths name different members.
- `self.audit()` takes a blank line above `return self.result`, but `self.result.normalize()` stays tight.
- Arguments and indices count too. The rule follows no aliases and does not infer what a call changes.

With `unrelated`, `result.refresh()` and `await result.normalize()` on successive lines can stay tight above `return result`.
An initialization in the same stanza, a call chain, a different receiver or `return result.value` still takes a blank line.

- The option removes no blank lines and leaves a bare `return` and other jumps alone.
- [`ZA3054`](ZA3054-keep-two-units-together.md) keeps a qualifying pair together.
  When it is disabled or silenced, both opt-ins can separate an unrelated value return even in a pair.
  An import or a comment between the units, including a trailing comment on the first, rules out the pair.
- Other rules still own their gaps. For example, [`ZA3004`](ZA3004-separate-invocation-runs.md)
  can separate repeated calls of one method from the return.

## C# counterpart

[ZA0013 - Separate a jump statement](../../csharp/rules/ZA0013-Separate-a-jump-statement.md).

## JS counterpart

[`separate-jump-statements`](../../js/rules/separate-jump-statements.md).

## Rust counterpart

[`separate-jump-statements`](../../rust/rules/separate-jump-statements.md).

## Lua counterpart

[`separate-jump-statements`](../../lua/rules/separate-jump-statements.md).
