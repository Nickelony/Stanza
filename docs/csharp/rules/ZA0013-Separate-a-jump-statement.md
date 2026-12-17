# ZA0013 - Separate a jump statement

**Suggestion, off by default.**
By default, adds a blank line above a `return`, `break`, `continue`, `throw`, `goto` or `yield break` statement
when the [stanza](../../Terms.md) directly above it spans two or more lines.

```csharp
// Before
var order = Load(id);
Validate(order);
order.Close();
return order;

// After
var order = Load(id);
Validate(order);
order.Close();

return order;
```

A single binding and a return that reads it stay tight.

```csharp
// Unchanged
var order = Load(id);
return order;
```

- [`stanza_return_gaps`](../options/stanza_return_gaps.md) can also separate a value return from one unrelated line
  or leave it tight after calls on the returned name.
  For example, `Check(order.Id);` and `return order.Total;` use different members and can take a blank line.
  The setting leaves other jumps alone.
- [`ZA0054`](ZA0054-Keep-the-two-units-of-a-container-together.md) keeps two single-line statements together where it owns their gap.
  [`ZA0059`](ZA0059-Keep-a-jump-with-its-binding.md) owns the gap after a lone binding the return uses.
- The stanza is the statements directly above the jump that no blank line separates.
  It spans from the first line of its first statement to the last line of its last statement.
- A statement that spans several lines is a stanza of several lines, so a jump below a multi-line statement fires.
  Two statements on one line span one line.
- A jump that shares a line with the statement above it leaves that statement in the stanza,
  so `x = 1;` over `x = 2; return x;` is reported, and the fix moves the jump to a line of its own below a blank line.
- A comment line between the statements counts as a line of the stanza.
  A comment above the first statement, and a comment that trails the last one, do not.
- A comment directly above the jump moves with it, so the blank line goes above the comment.
- The rule judges the statements of a block, of a switch section and at the top level of a file.
  A jump that opens its block, an `if (done) return;` and a labeled jump are left alone.
- The `break` that closes a switch section is not judged, because it ends the section rather than the logic above it.
  That is a `break` that stands in the section, or ends the block that is the section's only statement.
- A `break` anywhere else, and every other jump at the end of a section, is judged.
- A directive in the gap keeps it as written, and a directive between the statements ends the stanza,
  so every [view](../../Terms.md) reads the same stanza.
- A gap that another rule asks for ends the stanza, and this rule leaves that gap to the rule that asks.
- Those rules are
  the [grouping rules](../../Terms.md) around a run,
  [`ZA0001`](ZA0001-Separate-multi-line-constructs.md) beside a multi-line statement,
  [`ZA0019`](ZA0019-Separate-the-import-section.md) below the imports,
  [`ZA0401`](ZA0401-Separate-a-region-marker.md) beside a region marker,
  [`ZA0402`](ZA0402-Separate-a-conditional-block.md) beside a conditional block and
  [`ZA0016`](ZA0016-Separate-a-commented-sibling.md) or [`ZA0015`](ZA0015-Separate-a-documented-sibling.md) above a comment.
- [`ZA0014`](ZA0014-Separate-the-base-call.md) owns the gap below an opening base call when it asks for one.
  When `ZA0014` selects only the closing call, this rule judges a jump below an opening call.
- A `return base.Load();` is a jump, so this rule judges the gap above it.
- A rule that is [off](../../Terms.md) at a gap hands it back, so this rule covers the gap, a multi-line statement above it included.
- [`ZA0012`](ZA0012-Separate-the-guard-clauses.md) asks for a blank line below the guards that open a block, and that gap ends the stanza where the rule is on.
- A guard counts as a line of the stanza above a jump, so `if (a) return;`, `if (b) return;` and `return c;`
  gets its blank line from this rule, and `ZA0012` leaves the gap.
- [`ZA0052`](ZA0052-Gather-a-run-of-loose-statements.md) judges the gap above a jump as gathered,
  so it keeps that gap blank where gathering the run above would leave this rule asking for it.
- This rule has no tight counterpart; leave it disabled to keep jumps tight.
