# separate-multi-line-table-fields

**Level: stanza.**
Adds a blank line between two fields of a table when either spans more than one line,
so a nested table or a function stands apart from its neighbor.

```lua
-- Before
local config = {
  name = "x",
  options = {
    debug = true,
  },
  size = 1,
}

-- After
local config = {
  name = "x",

  options = {
    debug = true,
  },

  size = 1,
}
```

- The list is the fields of a table constructor, keyed or not.
- The arguments of a call belong to the opt-in [`separate-multi-line-arguments`](separate-multi-line-arguments.md),
  and the parameters of a function are not judged.
- The rule leaves two single-line fields as written, and fields that share a line.
- A comment directly above a field moves with it, so the blank line goes above the comment.
- `-- stylua: ignore` above a statement keeps its tables as written.
- [`keep-single-line-elements-together`](keep-single-line-elements-together.md) removes the blank line between two single-line fields.
- StyLua keeps the blank line between the fields of a table, so it keeps the fix.

## C# counterpart

The rule folds two C# rules:
[ZA0131 - Separate multi-line initializer members](../../csharp/rules/ZA0131-Separate-multi-line-initializer-members.md) and
[ZA0141 - Separate multi-line collection elements](../../csharp/rules/ZA0141-Separate-multi-line-collection-elements.md).

## Python counterpart

[ZA3141 - separate-multi-line-collection-elements](../../python/rules/ZA3141-separate-multi-line-collection-elements.md).

## JS counterpart

[`separate-multi-line-object-members`](../../js/rules/separate-multi-line-object-members.md)
and [`separate-multi-line-array-elements`](../../js/rules/separate-multi-line-array-elements.md).

## Rust counterpart

[`separate-multi-line-elements`](../../rust/rules/separate-multi-line-elements.md).
