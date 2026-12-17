# ZA0601 - Remove the else after a jump

**Suggestion, off by default.**
Moves the statements of an `else` after their `if`,
when the branch of the `if` ends in a `return`, `throw`, `break`, `continue`, `goto` or `yield break`.
The branch never reaches the `else`, so the statements run on the same paths and stand one level less deep.

```csharp
// Before
if (root is null)
{
	return;
}
else
{
	Skip();
}

// After - with ZA0001 enabled
if (root is null)
{
	return;
}

Skip();
```

An `else if` and a branch that can fall through keep the `else`:

```csharp
// Unchanged
if (root is null)
{
	return;
}
else if (root.IsEmpty)
{
	Skip();
}
```

- The branch ends in a jump when its last statement is one, whether the branch is a block or a single statement.
- The rule leaves an `else if`, since the statements of the last `else` would run for the earlier branches too.
- The `if` has to be a statement of a block, so the statements land among their siblings.
  Any other `if` keeps its `else`, such as an `else if`, the unbraced body of a loop or another statement,
  a labeled statement, a statement of a switch section or a top-level statement.
- An empty `else` stays.
- The statements join the block around the chain, so the `else` stays when that block reads a name they declare.
  Those names are a local, a local function, a label, and a variable that an `out` argument, a pattern or a deconstruction declares.
- An identifier in disabled text counts as a read, even if it uses a Unicode escape.
  For example, a local named `field` could hide the field in `return \u0066ield;` in another [view](../../Terms.md).
- When the block contains a `goto`, the rule keeps the `else` if its statements declare a name
  and contain a lambda, anonymous method, local function or query.
  A jump back to the declaration could make callbacks from separate visits share a variable.
- A name that the condition of the `if` declares is in that block already, so it is no obstacle.
- A `using` declaration, also one behind a label, stays in its `else`, as it would be disposed later in the block around.
- An `if` inside the `else` of another `if` that this rule reports waits for the outer one, so a Fix All never moves a name twice.
- A directive in the statement, above it, or in the trivia of the token after it keeps the `else` in every
  [view](../../Terms.md), because another view can join the `else` to another `if`.
- A comment beside the `else` and its braces stays on a line of its own, or beside the branch when it began there.
- A token after the closing brace on its line goes to a line of its own when a line comment now ends the line before it.
- The blank lines between the branch and the first statement, and between the last statement and the closing brace, go with the `else`.
- The statements come out by one indent step when every line of them is indented by it and no string spans lines.
  The lines after the first of a block comment beside them come out by the same step.
- Otherwise they keep their indentation, and the layout step of [`stanza-format`](../Format-command-reference.md#steps) settles it.
- The fix writes the blank lines [`ZA0001`](ZA0001-Separate-multi-line-constructs.md) asks for around the chain and the statements it frees,
  as [A blank line a fix leaves behind](../Which-rule-owns-which-gap.md#a-blank-line-a-fix-leaves-behind) says.
- The rule waits while [`ZA0206`](ZA0206-Use-braces-consistently.md) has braces to add to the chain,
  so the two reach the same text in either order.
- [`ZA0207`](ZA0207-Remove-redundant-braces.md) leaves the same text whether it runs before or after.
- The blank line that [`ZA0201`](ZA0201-Separate-clause-keywords.md) and
  [`ZA0202`](ZA0202-Keep-clause-keywords-adjacent.md) settle before an `else` goes with the `else`.
- `IDE0046` reports an `if` that returns on both paths whether or not the `else` stands, so it reports the result of this fix too.
- `IDE0045` reports only the assignment form, which has no jump to end the branch.
- Roslynator offers the same change as `RCS1211`, hidden by default.
