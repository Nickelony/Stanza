# separate-jump-statements

**Level: stanza.**
By default, adds a blank line above a `return`, `break`, `goto` or `continue` when the stanza directly above it spans two or more lines.

```lua
-- Before
local function total(items)
  local sum = 0
  for _, item in ipairs(items) do
    sum = sum + item
  end
  return sum
end

-- After
local function total(items)
  local sum = 0
  for _, item in ipairs(items) do
    sum = sum + item
  end

  return sum
end
```

- The stanza is the statements directly above the jump that no blank line separates, back to the start of the block.
- A gap that another rule asks for ends the stanza, as does the gap this rule asks for above an earlier jump.
- A comment line between the statements counts as a line of the stanza, and a comment directly above the jump moves with it.
- A jump that opens its block is left alone.
- An `error(...)` call is no jump, though it ends a guard of [`separate-guard-clauses`](separate-guard-clauses.md).
  A `::label::` is no jump either.
- Where another rule asks for the same gap, the first of the two in the owner order owns it,
  and a comment that silences the owner leaves the gap as written.
- So a `return` below a multi-line statement, under `-- stanza: ignore separate-jump-statements`, still gets the blank line
  from [`separate-multi-line-constructs`](separate-multi-line-constructs.md), which comes first. Silence both to keep the gap tight.
- `-- stylua: ignore` keeps the lines inside the marked statement as written, and the gap above it is still judged.
- The rule has no tight counterpart; leave it disabled to keep jumps tight.
- StyLua keeps one blank line between statements and adds none, so it keeps the fix.

## Options

| Key | Default | Effect |
| --- | --- | --- |
| `return-gaps` | `"multiline"` | `"multiline"` separates a value return after two or more lines. `"multiline-or-unrelated"` also separates it after one unrelated line. `"unrelated"` does the same, with an exception for calls on the returned name. |

A single line stays tight if it binds, writes or reads a value that the return reads.
The paths must match, or one must start with the other followed by a dot.
So `check(order)` stays tight above `return order.total`, and `check(order.total)` stays tight above `return order`.
Both `check(order.id)` and `order:refresh()` stand apart from `return order.total`.

A dot or colon call contributes its full callee path and the values in its arguments.
An index contributes the path before the brackets and the values inside them.
The rule follows no path beyond a call or an index.
A capture counts, but a parameter that hides the name does not.

- With `"unrelated"`, a longer stanza can stay tight if every statement is a single-line method call directly on the one name returned.
  Parentheses around the name are allowed.
- A method call uses `:`. A dot call or a call on the value of another method, such as `result:open():save()`, does not qualify.
- A return of several values can share any of their paths with a single line. It never qualifies for the exception after several lines.
- The option leaves bare returns and other jumps alone. This rule never removes a blank line.
  [`keep-two-units-together`](keep-two-units-together.md) and [`keep-jump-with-binding`](keep-jump-with-binding.md) still win their gaps.
- [`--return-gaps`](../Configuration.md#command-line) sets the key for one run.

## C# counterpart

[ZA0013 - Separate a jump statement](../../csharp/rules/ZA0013-Separate-a-jump-statement.md).

## Python counterpart

[ZA3013 - separate-jump-statements](../../python/rules/ZA3013-separate-jump-statements.md).

## JS counterpart

[`separate-jump-statements`](../../js/rules/separate-jump-statements.md).

## Rust counterpart

[`separate-jump-statements`](../../rust/rules/separate-jump-statements.md).
