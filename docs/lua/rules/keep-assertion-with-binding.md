# keep-assertion-with-binding

**Level: opt-in.**
Removes the blank lines between a single-line assertion that narrows a name and the bindings directly above it that its chain of checks reads.

```lua
-- Before
local function ship(id)
  audit(id)
  local order = orders[id]

  assert(order)
  order:ship()
end

-- After
local function ship(id)
  audit(id)
  local order = orders[id]
  assert(order)
  order:ship()
end

-- Unchanged - the assertion checks a value, as the assert phase of a test does
local count = repository:count()

assert(count == 3)
```

- An assertion that narrows the name the statement above binds checks that the value is there,
  and the Lua language server reads the name as not `nil` below it, so the two read as one step.
- The assertion is a call of `assert` whose first argument is the name, `name ~= nil`, `nil ~= name`, or `type(name) ==` a type name,
  with the two sides of the `==` either way round and a message or not. LuaLS and Luau narrow the name after each.
- Any other check, such as `assert(count == 3)`, `assert(#items > 0)` or `assert.is_true(order)`, checks a value,
  so the blank line that sets an assert phase apart stays.
- An assertion with another assertion directly below it, a blank line between them or not, leads an assert phase,
  so it stays with that phase and the blank line above it stays, as in `ZA0060`. A comment between the two parts them.
- A run of single-line narrowing assertions alone is no assert phase but a chain of checks, so its first assertion joins the binding above it.
  A multi-line assertion is no part of such a run, so a narrowing assertion directly above one leads no phase either, as in `ZA0060`.
- The rule joins every gap of the [assertion stanza](separate-narrowing-assertion-stanzas.md) or [guard chain](separate-checked-stanzas.md) such an assertion leads.
  It joins the bindings the checks read and keeps the last binding with the assertion.
- So `local x`, `local y`, `assert(x)` and `if not y then return end` stay tight.
  A stanza whose chain a guard leads goes to [`keep-guard-with-binding`](keep-guard-with-binding.md).
- The binding is read as [`keep-guard-with-binding`](keep-guard-with-binding.md) reads one, and it may span several lines.
  An assertion that spans several lines keeps the blank line.
- A comment between the two, a trailing comment included, keeps the blank line.
- The rule wins the gaps it judges, so the rules that add a blank line ask for none there.
  A blank line another rule asks for inside the group goes above the group instead, as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- StyLua adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0060 - Keep a narrowing assertion with its binding](../../csharp/rules/ZA0060-Keep-a-narrowing-assertion-with-its-binding.md).

## Python counterpart

[ZA3060 - keep-assertion-with-binding](../../python/rules/ZA3060-keep-assertion-with-binding.md).

## JS counterpart

[`keep-assertion-with-binding`](../../js/rules/keep-assertion-with-binding.md).

## Rust counterpart

None, as the [rule map](../../../rust/docs/Rule-map.md#differences) says.
