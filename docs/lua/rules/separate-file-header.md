# separate-file-header

**Level: stanza.**
Adds a blank line below the header of a file: its shebang, its `---@meta` line, its doc comment,
and the comments that open the file above a first import.

```lua
-- Before
-- Copyright (c) Acme.
-- Licensed under the MIT license.
local util = require("util")

-- After
-- Copyright (c) Acme.
-- Licensed under the MIT license.

local util = require("util")
```

- A `#!` line, a `---@meta` line and a doc comment that a blank line parts from the first statement are part of the header
  above any first statement.
- The plain comments that open the file, or that stand below the lines above, are part of the header
  when the first statement is an import, as [`separate-import-section`](separate-import-section.md) reads one.
  Those comments are the first run of comment lines, which a blank line ends.
- A comment above any other first statement moves with that statement, so the rule reports nothing for it.
- A doc comment directly above the first statement documents it, so a `---@class` block belongs to the statement below it.
- A doc comment that opens the file and that a blank line parts from what follows is the doc comment of the file,
  even when plain comments stand between it and the first statement.
- A paired region marker or a `stylua: ignore start` comment above the first statement ends the header above itself.
- A comment that directs a tool ends the header too, because it speaks for its own place or the line below it:
  a `stanza:`, `stylua:`, `selene:` or `luacheck:` comment, and a `---@cast` or `---@diagnostic` line.
- So a `-- stanza: ignore` above the first import silences the gap above the import, and a directive stays tight to its target.
- A file with a header and no statement has nothing to separate.
- StyLua keeps the blank line and adds none, so it keeps the fix.

## C# counterpart

[ZA0022 - Separate the file header](../../csharp/rules/ZA0022-Separate-the-file-header.md).

## Python counterpart

[ZA3022 - separate-file-header](../../python/rules/ZA3022-separate-file-header.md).

## JS counterpart

[`separate-file-header`](../../js/rules/separate-file-header.md).

## Rust counterpart

[`separate-file-header`](../../rust/rules/separate-file-header.md).
