# separate-assertion-runs

**Level: stanza.**
Separates a run of two or more assertions from the statements beside it.

```lua
-- Before
local value = compute()
assert(value)
assert(value > 0)
print(value)

-- After
local value = compute()

assert(value)
assert(value > 0)

print(value)
```

- An assertion is a call statement whose callee starts with the name `assert`, so `assert(x)` is one,
  and so is `assert.are.equal(a, b)` from busted and luassert.
- Every assertion is of one run, whatever it asserts.
- A `local` on its own directly above a run, and a gap a multi-line statement asks for, are read as
  [How a run ends](../../../rust/docs/Rule-map.md#how-a-run-ends) says.
- `local x = assert(f())` is a declaration, because the assertion is part of a value.
- A comment directly above an assertion moves with it, so the blank line goes above the comment.
- `-- stylua: ignore` keeps the lines inside the marked statement as written, and the gap above it is still judged.
- StyLua keeps one blank line between statements and adds none, so this rule never fights it.

## C# counterpart

[ZA0005 - Separate assertion runs](../../csharp/rules/ZA0005-Separate-assertion-runs.md).

## Python counterpart

[ZA3005 - separate-assertion-runs](../../python/rules/ZA3005-separate-assertion-runs.md).

## JS counterpart

[`separate-assertion-runs`](../../js/rules/separate-assertion-runs.md).

## Rust counterpart

[`separate-assertion-runs`](../../rust/rules/separate-assertion-runs.md).
