# collapse-extra-blank-lines

**Level: minimal.**
Cuts a run of two or more blank lines to one.

```lua
-- Before
local limit = 3


log(limit)

-- After
local limit = 3

log(limit)
```

- Every gap counts: between statements, between the fields of a table and the arguments of a call,
  beside the keywords of a block, above a comment that ends a block, and at both ends of the file.
- A gap that another rule empties is that rule's, so the blank lines beside `end` go to
  [`remove-block-padding`](remove-block-padding.md) and the ones below a doc comment to
  [`keep-doc-comment-with-declaration`](keep-doc-comment-with-declaration.md).
- The cap is one blank line, and no key changes it.
- `-- stylua: ignore` keeps the lines inside the marked statement as written, and the gaps around it are still judged.
- StyLua collapses the same runs, so the rule agrees with it and matters where StyLua does not run.

## C# counterpart

[ZA0051 - Collapse extra blank lines](../../csharp/rules/ZA0051-Collapse-extra-blank-lines.md).

## Python counterpart

[ZA3051 - collapse-extra-blank-lines](../../python/rules/ZA3051-collapse-extra-blank-lines.md),
which allows two blank lines beside a module-level definition.

## JS counterpart

[`collapse-extra-blank-lines`](../../js/rules/collapse-extra-blank-lines.md).

## Rust counterpart

[`collapse-extra-blank-lines`](../../rust/rules/collapse-extra-blank-lines.md).
