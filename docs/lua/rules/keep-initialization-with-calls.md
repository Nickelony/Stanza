# keep-initialization-with-calls

**Level: opt-in.**
Removes the blank lines between a single-line `local` that opens a stanza with the value of a call
and the first method call on the name it binds, alone or at the start of a chain of method calls.

```lua
-- Before
local function start(config)
  local server = Server.new(config)

  server:listen(8080)
  server:serve()
end

-- After
local function start(config)
  local server = Server.new(config)
  server:listen(8080)
  server:serve()
end

-- Before
local function start(config)
  local server = Server.new(config)

  server:bind(8080):listen()
end

-- After
local function start(config)
  local server = Server.new(config)
  server:bind(8080):listen()
end
```

- The `local` binds one name to the value of a call, in parentheses or not.
- The statement below calls a method on that name with `:`, alone or at the start of a chain,
  as `server:bind(8080):listen()` does.
  A call on `self`, as in `self:listen(8080)`, is on no name, as in Rust.
- Only `:` calls link the chain, so a call on a field, as in `server.http:listen(8080)`, a function of the name,
  as in `server.bind(8080):listen()`, and a call that passes the name, as in `listen(server)`, do not count.
- The `local` opens a stanza: it opens its block, or a blank line stays above it.
- Either statement spanning several lines keeps the blank line, and so does a comment between them.
- The rule wins the gap it judges, so the rules that add a blank line ask for none there.
  A blank line another rule asks for inside the group goes above the group instead, as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- StyLua adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0062 - Keep an initialization with its calls](../../csharp/rules/ZA0062-Keep-an-initialization-with-its-calls.md).

## Python counterpart

[ZA3062 - keep-initialization-with-calls](../../python/rules/ZA3062-keep-initialization-with-calls.md).

## JS counterpart

[`keep-initialization-with-calls`](../../js/rules/keep-initialization-with-calls.md).

## Rust counterpart

[`keep-initialization-with-calls`](../../rust/rules/keep-initialization-with-calls.md).
