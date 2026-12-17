# ZA0602 - Merge nested if statements

**Suggestion, off by default.**
Merges an `if` that holds only another `if` into one condition joined by `&&`,
as long as the result stays within [`stanza_max_logical_operators`](../options/stanza_max_logical_operators.md).

```csharp
// Before
static void PrintName(string name)
{
	if (name is not null)
	{
		if (name.Length > 0)
		{
			System.Console.WriteLine(name);
		}
	}
}

// After
static void PrintName(string name)
{
	if (name is not null && name.Length > 0)
	{
		System.Console.WriteLine(name);
	}
}
```

An operand that `&&` binds tighter than takes parentheses:

```csharp
// Before
static void CheckAccess(bool isAdmin, bool isOwner, bool isActive)
{
	if (isAdmin || isOwner)
	{
		if (isActive)
		{
			System.Console.WriteLine("Access granted");
		}
	}
}

// After
static void CheckAccess(bool isAdmin, bool isOwner, bool isActive)
{
	if ((isAdmin || isOwner) && isActive)
	{
		System.Console.WriteLine("Access granted");
	}
}
```

A merge that would pass the limit stays nested:

```csharp
// Unchanged - five operators, past the default limit
static void Check(bool a, bool b, bool c, bool d, bool e, bool f)
{
	if (a && b && c)
	{
		if (d && e && f)
		{
			System.Console.WriteLine("Ready");
		}
	}
}
```

- Both `if` statements must have no `else`, and the inner one must be the only statement of the outer body, braced or not.
- A chain of three or more merges as far as the limit allows, in one fix, and the rule reports it once, at the outermost `if`.
- An `if` that a merge of the `if` around it takes in is not reported on its own.
- The merged condition counts the operators of both conditions and the `&&` that joins them, as
  [`ZA1005`](ZA1005-Shorten-a-long-condition.md) does,
  so the rule never writes a condition that one reports.
- A limit of `0` lets a merge grow without bound, and so does a merge inside an `Equals` method or an `==` or `!=` operator, which `ZA1005` skips.
- An operand that holds `||`, `??`, `?:`, an assignment, a lambda, an anonymous method or a query at its top takes parentheses.
  An operand that already binds as tightly as `&&` does not.
- A comment or a directive between the two heads keeps the `if` statements apart, as it would be left without the line it belongs to.
  A comment elsewhere, in the body or after a closing brace, stays on a line.
- A variable that the inner condition declares joins the scope around the outer `if`.
  The `if` statements stay apart when that scope reads its name elsewhere, in the outer condition or in disabled text included.
- A `goto` in that scope, including `goto case`, also prevents the merge if the inner condition or body could capture the variable,
  as for [`ZA0601`](ZA0601-Remove-the-else-after-a-jump.md).
- The fix moves the body out one indent step for each head the merge loses.
  It treats the token after the closing brace, a directive in or around the statement and the order of the [`ZA0206`](ZA0206-Use-braces-consistently.md) and [`ZA0207`](ZA0207-Remove-redundant-braces.md) fixes
  as [`ZA0601`](ZA0601-Remove-the-else-after-a-jump.md) does.
- The fix writes the blank lines [`ZA0001`](ZA0001-Separate-multi-line-constructs.md) asks for around the pair,
  as [A blank line a fix leaves behind](../Which-rule-owns-which-gap.md#a-blank-line-a-fix-leaves-behind) says.
- A condition that is not a `bool` keeps its `if` apart from the one around it and the one inside it.
  A type that defines `true` and `false` but no `&` is a valid condition and no valid operand of `&&`.
- The `if` statements before such a condition and the ones inside it merge as far as their own conditions allow.
  The ones inside wait for the merge around them, which moves their lines.
- The rule checks the declaration of each condition's value, including a `foreach` variable or a delegate's return type.
  For `v.Enabled` it also checks the declaration of `v`.
- In `foreach (var flag in flags)`, the rule checks the declaration of `flags`.
  It can miss a change to the type of `flag` when `#if` changes the enumerator.
  In `if (Get<B>())` it checks whether `B` is a conditional alias.
- In `if (Get(w))` or `Read(w, out var b)` followed by `if (b)`, a different overload can change the condition's type.
  The rule checks the [inputs to the call](ZA0501-Name-the-arguments-of-a-call.md) before merging.
- A conditional type alias can give `b` a type that supports `if (b)` but lacks the operator for `a && b`.
  The rule checks direct references in the current compilation and does not trace a value through a chain of assignments.
- Each condition must bind as a `bool` without a target type.
  An `if` can supply that type to `default`, `new()` or the branches of a conditional or switch expression.
  The operands of `&&` lose that context, even inside `checked` or `unchecked`.
- Roslynator offers the same change as `RCS1061`, hidden by default.
