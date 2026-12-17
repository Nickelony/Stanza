# ZA3012 - separate-guard-clauses

**Level: stanza.**
Adds a blank line below the guard clauses that open a block, so the checks of the arguments read apart from the work.

```python
# Before
def close(order):
    """Closes the order."""
    if order.closed: return
    validate(order)
    order.close()

# After
def close(order):
    """Closes the order."""
    if order.closed: return

    validate(order)
    order.close()
```

- A guard is an `if` with no `else` whose body is a lone `return`, `raise`, `break` or `continue`.
  An `assert` statement is a guard too, and so is a bare call of a helper that `guard-roots` lists, awaited or not.
- Only the guards that open the block count, after the docstring of a function, so a guard below another statement gets no blank line from this rule.
- A chain of guards stays together: the blank line goes below the last guard.
- A comment directly above the statement below moves with it, so the blank line goes above the comment.
- The rule judges function bodies and the bodies of compound statements, and leaves a module and a class body alone.
- Black and `ruff format` put the body of an `if` on its own line.
  [`ZA3001`](ZA3001-separate-multi-line-constructs.md) then asks for a blank line beside the guard,
  but [`ZA3058`](ZA3058-keep-guard-with-binding.md) keeps it with the binding it tests.
  This rule matters for single-line guards and for the `guard-roots` helpers.
- The first guard stays against a function docstring, unless [`ZA3801`](ZA3801-separate-docstring-from-body.md) is enabled,
  which writes the blank line below it.

## Options

| Key | Default | Effect |
| --- | --- | --- |
| `guard-roots` | `[]` | The patterns that make a bare call a guard, such as `check_argument`. |

A pattern is a shell-style glob that matches the dotted path of the callee or any name along it, as the [configuration page](../Configuration.md#patterns) says.
Unlike the exact names of the C# and JS roots, it can match a family of helpers.
[`ZA3014`](ZA3014-separate-base-call.md) reads the list too, to find where the guards before a base call end.

## C# counterpart

[ZA0012 - Separate the guard clauses](../../csharp/rules/ZA0012-Separate-the-guard-clauses.md),
whose helper list is [`stanza_guard_roots`](../../csharp/options/stanza_guard_roots.md).

## JS counterpart

[`separate-guard-clauses`](../../js/rules/separate-guard-clauses.md).

## Rust counterpart

[`separate-guard-clauses`](../../rust/rules/separate-guard-clauses.md).

## Lua counterpart

[`separate-guard-clauses`](../../lua/rules/separate-guard-clauses.md).
