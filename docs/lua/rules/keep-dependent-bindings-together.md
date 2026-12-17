# keep-dependent-bindings-together

**Level: opt-in.**
Removes the blank lines between single-line `local` statements whose values read the name bound directly above.

```lua
-- Before
local path = root .. "/config"

local text = read(path)

local config = decode(text)
use(config)

-- After
local path = root .. "/config"
local text = read(path)
local config = decode(text)
use(config)
```

- Each `local` binds one name, and the value below reads the name above as a value, not as a field such as `t.path`.
- A read inside a nested function, as in `local load = function() return read(path) end`, does not count,
  as in `ZA0061`, while [`keep-guard-with-binding`](keep-guard-with-binding.md) counts it.
- A chain of such bindings joins one gap at a time, and a blank line between two sections of two or more stays,
  so the rule never merges two stanzas that already read as groups.
- Either statement spanning several lines keeps the blank line, and so does a comment between them.
- The rule wins the gap it judges, so the rules that add a blank line ask for none there.
  A blank line another rule asks for inside the group goes above the group instead, as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- StyLua adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0061 - Keep dependent bindings together](../../csharp/rules/ZA0061-Keep-dependent-bindings-together.md).

## Python counterpart

[ZA3061 - keep-dependent-bindings-together](../../python/rules/ZA3061-keep-dependent-bindings-together.md).

## JS counterpart

[`keep-dependent-bindings-together`](../../js/rules/keep-dependent-bindings-together.md).

## Rust counterpart

[`keep-dependent-bindings-together`](../../rust/rules/keep-dependent-bindings-together.md).
