# keep-jump-with-binding

**Level: opt-in.**
Removes the blank lines between a lone single-line binding and the `return` below it that uses what it binds.

```lua
-- Before
local function area(w, h)
  audit(w, h)

  local size = w * h

  return size
end

-- After
local function area(w, h)
  audit(w, h)

  local size = w * h
  return size
end
```

- The binding is a `local` other than a local function, or an assignment of a plain name, and the `return` reads one of the names it binds.
- The binding stands alone: it opens its block, or a blank line stays above it.
  A binding that ends a stanza keeps the blank line, as [`separate-jump-statements`](separate-jump-statements.md) asks.
- A `break`, a `continue`, a `goto` and a bare `return` read no name, so the rule leaves them.
- Either statement spanning several lines keeps the blank line, and so does a comment between them.
- The rule wins the gap it judges, so the rules that add a blank line ask for none there.
  A blank line another rule asks for inside the group goes above the group instead, as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- StyLua adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0059 - Keep a jump with its binding](../../csharp/rules/ZA0059-Keep-a-jump-with-its-binding.md).

## Python counterpart

[ZA3059 - keep-jump-with-binding](../../python/rules/ZA3059-keep-jump-with-binding.md).

## JS counterpart

[`keep-jump-with-binding`](../../js/rules/keep-jump-with-binding.md).

## Rust counterpart

[`keep-jump-with-binding`](../../rust/rules/keep-jump-with-binding.md).
