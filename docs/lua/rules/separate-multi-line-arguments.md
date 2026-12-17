# separate-multi-line-arguments

**Level: opt-in.**
Adds a blank line between two arguments of a call when either spans more than one line,
so a function or a table passed to a call stands apart from its neighbor.

```lua
-- Before
call(
  first,
  function()
    return first
  end,
  last
)

-- After
call(
  first,

  function()
    return first
  end,

  last
)
```

- The list is the arguments inside the parentheses of a call. `f{...}` and `f"..."` have no such list.
- The rule leaves two single-line arguments as written, and arguments that share a line.
- A comment directly above an argument moves with it, so the blank line goes above the comment.
- `-- stylua: ignore` above a statement keeps its calls as written.
- [`keep-single-line-elements-together`](keep-single-line-elements-together.md) removes the blank line between two single-line arguments.

## StyLua

StyLua removes every blank line between the arguments of a call, so no level turns this rule on.
[`stanza-lua format`](../Working-with-StyLua.md#the-format-command) runs the rule after StyLua and writes the line back,
but `stylua --check` reports it.

Turn the rule on where `stanza-lua format --check` checks the project, or where StyLua does not run.

## C# counterpart

[ZA0151 - Separate multi-line arguments](../../csharp/rules/ZA0151-Separate-multi-line-arguments.md).

## Python counterpart

[ZA3151 - separate-multi-line-arguments](../../python/rules/ZA3151-separate-multi-line-arguments.md).

## JS counterpart

[`separate-multi-line-arguments`](../../js/rules/separate-multi-line-arguments.md).

## Rust counterpart

[`separate-multi-line-elements`](../../rust/rules/separate-multi-line-elements.md), which reads the arguments of a call with the other lists.
