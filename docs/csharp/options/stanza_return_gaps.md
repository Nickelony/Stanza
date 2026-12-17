# stanza_return_gaps

Selects when to add a blank line above a `return` with a value.
Default: `multiline`.
Read by [`ZA0013`](../rules/ZA0013-Separate-a-jump-statement.md).

| Value | Effect |
| --- | --- |
| `multiline` | Separate the return when the preceding [stanza](../../Terms.md) spans two or more lines. |
| `multiline_or_unrelated` | Also separate it from a single line when they share no value. |
| `unrelated` | As `multiline_or_unrelated`, but leave a return tight after a series of single-line calls on the returned name. |
| anything else | As `multiline`. |

```csharp
// Before with multiline_or_unrelated
AuditCompleted();
return result;

// After with multiline_or_unrelated
AuditCompleted();

return result;
```

A return stays tight if it reads a value that any statement on the preceding line uses or supplies.
The paths must start at the same binding. They match when they are equal or one extends the other by whole member names.
For example, `order` matches `order.Total`, but `order.Id` and `order.Total` name different members.

| Line above | Return | Result |
| --- | --- | --- |
| `Check(order);` | `return order.Total;` | Tight |
| `Check(order.Total);` | `return order;` | Tight |
| `Check(order.Id);` | `return order.Total;` | Blank line |
| `order.Refresh();` | `return order.Total;` | Blank line |
| `order.Normalize();` | `return order;` | Tight |

- A declaration, an assignment or an `out` argument can supply a value.
  An assignment such as `error = null;` shares no value with `return true;`, so they take a blank line.
- A call on a value contributes the full path to the method and each argument.
  An index contributes its receiver and the expressions inside the brackets.
  For example, `order.Items[i].Name` contributes `order.Items` and `i`.
  The rule follows no alias and infers no path through a call result.
- The compiler must resolve the starting value. A static member such as `Environment.CurrentDirectory` counts,
  as does a member of `this` or `base`. A bare `this` matches members of the current instance.
  Parentheses and the null-forgiving `!` leave the receiver unchanged.
- A type, a method name alone, a named argument's label, a shadowing parameter and an operand of `nameof` do not connect the statements.
- A name the return only assigns or passes as `out` supplies no read. For example, writing `order.Item.Id` still reads `order.Item`.

With `unrelated`, a longer stanza can stay tight too.

```csharp
// Unchanged with unrelated
dynamic Finish(dynamic result)
{
	result.Refresh();
	result.Normalize();
	return result;
}
```

- Each statement must fit on one line and call a method directly on the name the return hands back.
  An awaited call counts.
- A call chain, a conditional call, a different receiver or a return such as `return result.Value;` still takes a blank line.
- The setting removes no blank lines. A bare `return;` and other jumps keep the test of stanza length.
- [Gap ownership](../Which-rule-owns-which-gap.md) still applies.
  For example, [`ZA0054`](../rules/ZA0054-Keep-the-two-units-of-a-container-together.md) can keep a body of two statements tight,
  and [`ZA0004`](../rules/ZA0004-Separate-invocation-runs.md) can separate repeated calls of one method from a return.
