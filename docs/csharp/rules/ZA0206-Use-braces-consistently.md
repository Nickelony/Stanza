# ZA0206 - Use braces consistently

**Suggestion, on by default.**
Adds braces to every branch of an `if`/`else if`/`else` chain when any one branch is multi-line,
and to a multi-line loop, `using`, `lock` or `fixed` body.

```csharp
// Before
if (root is null)
	return;
else if (node.HasChildren)
{
	Visit(node);
	Log(node);
}
else
	Skip();

// After
if (root is null)
{
	return;
}
else if (node.HasChildren)
{
	Visit(node);
	Log(node);
}
else
{
	Skip();
}
```

- A branch is multi-line when its header spans lines, its statement spans lines,
  its block holds two or more statements,
  or a comment or directive stands on a line of its block that holds no statement.
- A block comment that starts on the statement's line and ends on a later one counts, as its last line holds no statement.
- A comment wholly on the statement's own line does not make a branch multi-line, and neither does one above an unbraced statement.
- A chain or body that only an empty block makes multi-line waits for [`ZA0205`](ZA0205-Collapse-empty-blocks.md) to join that block, where it is on,
  so the braces do not depend on which rule fixes first.
- A loop, `using`, `lock` or `fixed` body is judged on its own, without chain logic.
- A `using`, `lock` or `fixed` body that is a statement of the same kind stays unbraced, as `IDE0011` leaves it,
  so a stack of them keeps its shape and only the innermost body is braced.
- A body no deeper than its header moves in by one step as it gains its braces, and the lines inside its strings stay as written.
  CSharpier stacks nested loops of one line that way, and one fix then adds the braces of every body in the nest.
- A statement in such a nest that holds an empty block on two lines gets its braces from the next fix.
- A `try`, `catch` or `finally` body is not judged; [`ZA0203`](ZA0203-Remove-brace-padding.md) and [`ZA0205`](ZA0205-Collapse-empty-blocks.md) still check its padding and its emptiness.
- A body that shares its line with its header is left to `csharp_prefer_braces`.
- A body that ends in an `if` is left alone when an `else` in another view follows it, as the braces would close that `if`.
- The rule reports nothing when `csharp_prefer_braces` is `false`;
  see the [IDE style rules](../Working-with-formatters.md#ide-style-rules).
- [`ZA0207`](ZA0207-Remove-redundant-braces.md) removes braces only when every branch is single-line,
  so the two never report the same chain.
- The [.NET runtime style guide](https://github.com/dotnet/runtime/blob/main/docs/coding-guidelines/coding-style.md) requires braces throughout an `if` chain when a branch has a multi-line body.
  [IDE0011](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/ide0011) in `dotnet format style` also adds braces.
  Its default asks for them even around a single line.
