# separate-assignment-runs

**Level: stanza.**
Separates a run of two or more neighboring assignments from the statements beside it,
so the lines that set state read apart from the calls around them.

```lua
-- Before
local order = load()
order.total = 0
order.count = 0
save(order)

-- After
local order = load()

order.total = 0
order.count = 0

save(order)
```

- An assignment is a statement that sets a name, a field or an index with `=`, as `a = 1`, `t.k = 1`, `t[i] = 1` and `a, b = f()` do.
  A Luau compound assignment such as `count += 1` is one too.
- A `local` is no assignment, and [`separate-declaration-runs`](separate-declaration-runs.md) judges it.
- A lone assignment stays tight.
- A `local` on its own directly above a run, and a gap a multi-line statement asks for, are read as
  [How a run ends](../../../rust/docs/Rule-map.md#how-a-run-ends) says.
- A comment directly above an assignment moves with it, so the blank line goes above the comment.
- `-- stylua: ignore` keeps the lines inside the marked statement as written, and the gap above it is still judged.
- StyLua keeps one blank line between statements and adds none, so it keeps the fix.

## C# counterpart

[ZA0009 - Separate assignment runs](../../csharp/rules/ZA0009-Separate-assignment-runs.md).

## Python counterpart

[ZA3009 - separate-assignment-runs](../../python/rules/ZA3009-separate-assignment-runs.md).

## JS counterpart

[`separate-assignment-runs`](../../js/rules/separate-assignment-runs.md).

## Rust counterpart

[`separate-assignment-runs`](../../rust/rules/separate-assignment-runs.md).
