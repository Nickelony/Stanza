# keep-accumulator-with-loop

**Level: opt-in.**
Removes the blank lines between the statements that seed names and the loop below them that builds those names.

```lua
-- Before
local names = {}
local count = 0

for _, user in ipairs(users) do
  table.insert(names, user.name)
  count = count + 1
end

-- After
local names = {}
local count = 0
for _, user in ipairs(users) do
  table.insert(names, user.name)
  count = count + 1
end
```

- A seed is a single-line `local` or assignment of one name to a value that reads no name, such as `0`, `{}`, `nil` or `setmetatable({}, {})`.
  A value that reads `...`, such as `{...}` or `select("#", ...)`, reads the arguments, so it seeds nothing.
- The loop is a `for`, `while` or `repeat` whose body builds every seed of the run above it:
  it assigns the name, sets an index of it as in `list[#list + 1] = x`, or grows it with `table.insert(list, x)`.
- A loop that only reads a seed, and a nested function that builds one, do not count.
- A name the loop declares is its own within its scope, so building it builds no seed.
  That covers a variable of the loop or of an inner `for`, and a `local` of the body or of an inner `do`, `if`, `while` or `for` block.
- A `local` counts from below itself, so a build above it still builds the seed.
- A comment between two seeds, or between the last seed and the loop, keeps the blank lines.
- The rule wins the gap it judges, so the rules that add a blank line ask for none there.
  A blank line another rule asks for inside the group goes above the group instead, as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- StyLua adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0063 - Keep an accumulator with its loop](../../csharp/rules/ZA0063-Keep-an-accumulator-with-its-loop.md).

## Python counterpart

[ZA3063 - keep-accumulator-with-loop](../../python/rules/ZA3063-keep-accumulator-with-loop.md).

## JS counterpart

[`keep-accumulator-with-loop`](../../js/rules/keep-accumulator-with-loop.md).

## Rust counterpart

[`keep-accumulator-with-loop`](../../rust/rules/keep-accumulator-with-loop.md).
