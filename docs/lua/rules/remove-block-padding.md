# remove-block-padding

**Level: minimal.**
Removes the blank lines between the line that opens a block and its first statement, and between its last statement and the line that closes it.

```lua
-- Before
local function process(order)

  log(order)
  return order

end

-- After
local function process(order)
  log(order)
  return order
end
```

- The closers are `end`, `else`, `elseif` and `until`. The opener is the line of the token before the first statement.
- A blank line above `until` stays, because StyLua keeps it. The blank line below a `repeat` goes.
- A block that holds only comments loses the blank line above its closer, as StyLua removes it, and keeps the one below its opener.
  A block with a comment after its opener on the same line stays as written.
- Only whitespace is removed. A comment under the opener stays tight under it.
- A long string or long comment is one token, so no rule reads inside it.
- `-- stylua: ignore` keeps the marked statement as written, and so does a block of comments that sits in an ignored region.
- Above `elseif` and `else` the opt-in [`separate-clause-keywords`](separate-clause-keywords.md) asks for a blank line,
  and this rule outranks it there while both are on, so the gap stays tight.
  No other rule asks for a blank line in this gap.

## C# counterpart

[ZA0203 - Remove brace padding](../../csharp/rules/ZA0203-Remove-brace-padding.md).

## Python counterpart

[ZA3203 - remove-block-padding](../../python/rules/ZA3203-remove-block-padding.md).

## JS counterpart

None. JS Stanza leaves the padding beside braces to Prettier.

## Rust counterpart

[`remove-block-padding`](../../rust/rules/remove-block-padding.md).
