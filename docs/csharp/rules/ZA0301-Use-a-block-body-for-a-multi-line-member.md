# ZA0301 - Use a block body for a multi-line member

**Suggestion, off by default.**
Gives a method, constructor, destructor, operator, conversion operator or local function a block body
when its signature or expression body spans more than one line.

```csharp
// Before
private static Kind Pick(bool first) =>
	first ? Kind.One
		: Kind.Two;

// After
private static Kind Pick(bool first)
{
	return first ? Kind.One
		: Kind.Two;
}
```

- [`stanza_multi_line_member_part`](../options/stanza_multi_line_member_part.md) decides whether the signature,
  the expression body, either of them, or both make the member multi-line; `ZA0303` reads the same key for a value member.
- The block gets a `return` when the member hands a value back.
  A conditional return type or `async` modifier can change whether another [view](../../Terms.md) needs that `return`,
  so the rule keeps the arrow.
- The rule checks for a disabled `async` even before a second branch that holds the member.
  A conditional `static` alone does not change the return.
- For an async member, a conditional alias can stand for `Task` in one view and `Task<int>` in another.
  The rule keeps the arrow in both.
- The expression text stays as written, so its wrapped lines keep their indentation.
- A wrapped arrow does not make a member multi-line, so a member with a single-line signature and a single-line expression keeps its arrow.
- A comment beside the arrow or a directive in the expression keeps the arrow,
  because the fix cannot move either one.
- `ZA0302` judges only block bodies, so both can be [enabled](../../Terms.md).
- An expression body that only an empty block makes multi-line waits for [`ZA0205`](ZA0205-Collapse-empty-blocks.md) to join that block, where it is on,
  because the block body this rule writes would outlive the line break that asked for it.
