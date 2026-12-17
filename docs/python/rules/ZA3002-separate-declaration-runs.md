# ZA3002 - separate-declaration-runs

**Level: stanza.**
Separates a run of two or more neighboring declarations of one kind from the statements beside it.

```python
# Before
limit = 3
retries: int = 5
log(limit)

# After
limit = 3
retries: int = 5

log(limit)
```

- A declaration binds names:
  an assignment whose targets are names or a tuple or list of names, an annotated assignment to a name,
  a `global` or `nonlocal` statement, or a `type` alias.
- Declarations group by kind, so a run of `global` names stands apart from a run of assignments. An annotation does not make a kind.
- Unpacking assignments form their own runs unless [`declaration-shapes`](../Configuration.md#declaration-shapes) is `merge`.
- An assignment to an attribute or an item is an assignment, and [`ZA3009`](ZA3009-separate-assignment-runs.md) owns it.
- A lone declaration stays tight against the statement below it, unless that statement starts a run of another rule.
- A declaration that awaits or yields, such as `data = await load()` or `line = yield`, is a declaration,
  and [`ZA3006`](ZA3006-separate-await-runs.md) and [`ZA3007`](ZA3007-separate-yield-runs.md) leave it alone.
- A class body is judged by [`ZA3017`](ZA3017-separate-member-groups.md), which reads fields and attributes.

## C# counterpart

[ZA0002 - Separate declaration runs](../../csharp/rules/ZA0002-Separate-declaration-runs.md).

## JS counterpart

[`separate-declaration-runs`](../../js/rules/separate-declaration-runs.md).

## Rust counterpart

[`separate-declaration-runs`](../../rust/rules/separate-declaration-runs.md).

## Lua counterpart

[`separate-declaration-runs`](../../lua/rules/separate-declaration-runs.md).
