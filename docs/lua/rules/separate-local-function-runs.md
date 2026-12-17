# separate-local-function-runs

**Level: stanza.**
Separates a run of two or more neighboring local functions from the statements beside it.

```lua
-- Before
local limit = 3
local function clamp(x) return math.min(x, limit) end
local double = function(x) return x * 2 end
print(clamp(double(2)))

-- After
local limit = 3

local function clamp(x) return math.min(x, limit) end
local double = function(x) return x * 2 end

print(clamp(double(2)))
```

- A local function is a `local function` statement, or a `local` whose one value is a `function`.
- A `function M.f()` or `function M:m()` statement sets a field, so it is no local function.
- A lone local function stays tight against a single-line neighbor.
- A `local` on its own directly above a run, and a gap a multi-line statement asks for, are read as
  [How a run ends](../../../rust/docs/Rule-map.md#how-a-run-ends) says.
- A local function that spans several lines is set apart by [`separate-multi-line-constructs`](separate-multi-line-constructs.md) too.
- A comment directly above a local function moves with it, so the blank line goes above the comment.
- `-- stylua: ignore` keeps the lines inside the marked statement as written, and the gap above it is still judged.
- StyLua writes the body of a function over several lines, so after it this rule rarely finds a single-line run,
  and the multi-line rule owns the gaps.

## C# counterpart

[ZA0011 - Separate local function runs](../../csharp/rules/ZA0011-Separate-local-function-runs.md).

## Python counterpart

None. Black and `ruff format` write a nested `def` over several lines, so a run of single-line local functions does not occur.

## JS counterpart

None. Prettier expands a nested function that has a body onto several lines.

## Rust counterpart

[`separate-local-function-runs`](../../rust/rules/separate-local-function-runs.md).
