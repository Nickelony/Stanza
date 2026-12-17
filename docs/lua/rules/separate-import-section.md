# separate-import-section

**Level: recommended.**
Adds a blank line between the imports that open a file and the first statement below them.

```lua
-- Before
local util = require("util")
local log = require("log").logger
local M = {}

-- After
local util = require("util")
local log = require("log").logger

local M = {}
```

- An import is a `local` whose every value is a `require(...)` call, with a `.field` or a type assertion after it allowed,
  or a bare `require(...)` statement.
  Roblox's `require(script.Parent.Module)` is an import too.
- Only the top level of the file holds imports. A `require` inside a function is a declaration or a call.
- `game:GetService("Players")` and `require("x"):new()` are no imports.
- The section is the row of imports that opens the file. An import below other code starts no section.
- A comment directly above the first statement below the section moves with it, so the blank line goes above the comment.
- `-- stylua: ignore` keeps the lines inside the marked statement as written, and the gap below it is still judged.
- The [Roblox Lua Style Guide](https://roblox.github.io/lua-style-guide/#general-whitespace) shows a blank line
  between a `require` and the function below it.
  [StyLua](https://github.com/JohnnyMorganz/StyLua#requires-sorting) groups consecutive local imports for optional sorting.
  It preserves the blank line but leaves Stanza to add it.

## C# counterpart

[ZA0019 - Separate the import section](../../csharp/rules/ZA0019-Separate-the-import-section.md).

## Python counterpart

[ZA3019 - separate-import-section](../../python/rules/ZA3019-separate-import-section.md).

## JS counterpart

[`separate-import-section`](../../js/rules/separate-import-section.md).

## Rust counterpart

[`separate-import-section`](../../rust/rules/separate-import-section.md).
