# keep-guard-with-binding

**Level: opt-in.**
Removes the blank lines between the statements that bind the names a guard clause tests and that guard.

```lua
-- Before
audit(id)
local customer = find(id)

if not customer then
  return nil
end

-- After
audit(id)
local customer = find(id)
if not customer then
  return nil
end
```

- The guard is what [`separate-guard-clauses`](separate-guard-clauses.md) reads as one.
- The binding is a `local` other than a local function, or an assignment of a plain name such as `attempts = attempts + 1`,
  and it may span several lines.
  A Luau compound assignment such as `attempts += 1` binds nothing, as in Rust.
- The guard tests a name when its condition reads it as a value: `customer` in `not customer`, but not `customer` in `order.customer`.
- A name a nested function reads counts too, apart from a name the function declares, from where it is declared on.
  That is a parameter, the implicit `self` of a method declared with `:`, a `local`, a `local function` or a loop variable.
- A `local` in the body of a nested `repeat` holds through its `until`, as Lua scopes it.
- Neighboring bindings directly above the guard that bind a name it tests form one group with it.
  A binding the guard does not test ends the group, and the bindings above it stay apart.
- The checks below the first guard, with no comment between them, are its chain, and a name any of them tests counts.
  A check is a guard or a narrowing `assert` that [`separate-checked-stanzas`](separate-checked-stanzas.md) counts,
  so an `assert(x)` in the chain pulls the binding of `x` into the group too.
- The rule joins the group to the first guard, and [`keep-guard-clauses-together`](keep-guard-clauses-together.md) joins the chain.
  A chain that a narrowing `assert` leads goes to [`keep-assertion-with-binding`](keep-assertion-with-binding.md).
- A comment in the group, a trailing comment included, ends it and keeps its blank line.
- The group and the chain are the checked stanza that [`separate-checked-stanzas`](separate-checked-stanzas.md) sets apart.
- The rule wins the gaps it judges, so the rules that add a blank line ask for none there.
  A blank line another rule asks for inside the group goes above the group instead, as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- StyLua adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0058 - Keep a guard with its binding](../../csharp/rules/ZA0058-Keep-a-guard-with-its-binding.md).

## Python counterpart

[ZA3058 - keep-guard-with-binding](../../python/rules/ZA3058-keep-guard-with-binding.md).

## JS counterpart

[`keep-guard-with-binding`](../../js/rules/keep-guard-with-binding.md).

## Rust counterpart

[`keep-guard-with-binding`](../../rust/rules/keep-guard-with-binding.md).
