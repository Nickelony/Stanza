# ZA3001 - separate-multi-line-constructs

**Level: stanza.**
Adds a blank line between a statement that spans more than one line and its neighbors.

```python
# Before
order = load(order_id)
if order.closed:
    notify(order)
log(order)

# After
order = load(order_id)

if order.closed:
    notify(order)

log(order)
```

- A unit spans several lines when it is a block, a call or literal that breaks across lines, a string that spans lines,
  or a statement that continues with a backslash.
- An `if`, `for`, `while`, `with`, `try` or `match` statement is a block when its body stands on its own lines,
  and one written on a single line, as in `if ok: return`, is not.
- At the `stanza` level, [`ZA3058`](ZA3058-keep-guard-with-binding.md) keeps a guard with the binding it tests,
  even when the guard spans several lines.
- Two multi-line imports in a row stay together.
- A comment directly above the unit moves with it, so the blank line goes above the comment.
- The gaps beside a function or class belong to the formatter, so this rule leaves them as written.
- Statements that share a line, as in `a = 1; b = foo(`, stay joined.
- The `case` clauses of a `match` statement are the business of [`ZA3111`](ZA3111-separate-multi-line-cases.md),
  and this rule judges the statements around the `match`.

## C# counterpart

[ZA0001 - Separate multi-line constructs](../../csharp/rules/ZA0001-Separate-multi-line-constructs.md).

## JS counterpart

[`separate-multi-line-constructs`](../../js/rules/separate-multi-line-constructs.md).

## Rust counterpart

[`separate-multi-line-constructs`](../../rust/rules/separate-multi-line-constructs.md),
with the fields and variants of a type in [`separate-multi-line-fields-and-variants`](../../rust/rules/separate-multi-line-fields-and-variants.md).

## Lua counterpart

[`separate-multi-line-constructs`](../../lua/rules/separate-multi-line-constructs.md).
