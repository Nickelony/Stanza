# ZA3004 - separate-invocation-runs

**Level: stanza.**
Separates a run of two or more neighboring calls of one helper from the statements beside it.

```python
# Before
print(first)
print(second)
save(first)

# After
print(first)
print(second)

save(first)
```

- A call statement is part of a run when its callee path is the same,
  so `logger.info(...)` repeats and `logger.info(...)` beside `logger.debug(...)` does not.
- A chain such as `session.get().json()` is part of the path, so only an identical chain repeats.
- A call with no callee path, such as `(a or b)()`, joins no run.
- An awaited call is an invocation of its callee while [`ZA3006`](ZA3006-separate-await-runs.md) is off, and an await statement when it is on.
- With `receiver-roots`, the calls on one selected receiver form one run, awaited or not,
  as [Receiver groups](../Configuration.md#receiver-groups) says.
- A call that matches `assertion-roots` is an assertion, and [`ZA3005`](ZA3005-separate-assertion-runs.md) owns it.

## C# counterpart

[ZA0004 - Separate invocation runs](../../csharp/rules/ZA0004-Separate-invocation-runs.md).

## JS counterpart

[`separate-invocation-runs`](../../js/rules/separate-invocation-runs.md).

## Rust counterpart

[`separate-invocation-runs`](../../rust/rules/separate-invocation-runs.md).

## Lua counterpart

[`separate-invocation-runs`](../../lua/rules/separate-invocation-runs.md).
