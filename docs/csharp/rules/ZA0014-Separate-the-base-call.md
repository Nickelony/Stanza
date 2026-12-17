# ZA0014 - Separate the base call

**Suggestion, off by default.**
Adds a blank line below a call to the base implementation that opens a member body, and above one that closes it,
so the base call stands apart from the member's own work.

```csharp
// Before
protected override void OnStart()
{
	base.OnStart();
	_timer.Start();
	Log("Started.");
}

// After
protected override void OnStart()
{
	base.OnStart();

	_timer.Start();
	Log("Started.");
}
```

```csharp
// Before
protected override void Dispose(bool disposing)
{
	_timer.Dispose();
	_stream.Dispose();
	base.Dispose(disposing);
}

// After
protected override void Dispose(bool disposing)
{
	_timer.Dispose();
	_stream.Dispose();

	base.Dispose(disposing);
}
```

A returned base call is a jump, which this rule leaves to [`ZA0013`](ZA0013-Separate-a-jump-statement.md):

```csharp
// Unchanged
public override string ToString()
{
	Validate();
	Refresh();
	return base.ToString();
}
```

- [`stanza_base_call_gaps`](../options/stanza_base_call_gaps.md) selects the opening call, the closing call or both.
  Only a selected gap ends a run or makes another rule defer to this rule.
- A base call is a statement that calls a member through a chain that starts at `base`,
  such as `base.Load();`, `await base.LoadAsync();`, `_ = base.Load();` or `base.Items.Clear();`.
- An assignment such as `base.Value = value;` is no call, and neither is a call that passes `base.Value` as an argument.
- The rule judges the block body of a method, a constructor, a finalizer and an accessor.
  A local function, a lambda and a nested block such as the body of an `if` are left alone,
  because a base call there is not the call the member extends.
- The opening call is the first statement below the guard clauses that open the body, as
  [`ZA0012`](ZA0012-Separate-the-guard-clauses.md) reads them,
  so `ZA0012` can ask for a blank line above the call and this rule for one below it.
- The closing call is the last statement of the body.
  With both ends selected, a body that opens and closes with a base call gets both blank lines,
  or one between two adjacent calls,
  and a base call alone in its body has no gap to set apart.
- `return base.Load();` is a jump, so `ZA0013` judges it by [`stanza_return_gaps`](../options/stanza_return_gaps.md).
- Where selected, this rule owns the gap below an opening call even when a jump follows it,
  and the gap above a closing call that stands directly below the guards, so `ZA0013` and `ZA0012` leave those gaps.
- A gap this rule asks for ends a run for the
  [grouping rules](../../Terms.md),
  so a call of the same name below `base.Clear();` starts a run of its own, and the grouping rules leave the gap to this rule.
- The gap also ends the stanza that `ZA0013` reads above a jump,
  and [`ZA0052`](ZA0052-Gather-a-run-of-loose-statements.md) keeps it blank when it gathers a run.
- [`ZA0001`](ZA0001-Separate-multi-line-constructs.md) owns the gap beside a multi-line statement,
  [`ZA0016`](ZA0016-Separate-a-commented-sibling.md) and [`ZA0015`](ZA0015-Separate-a-documented-sibling.md) the gap above a comment,
  and [`ZA0054`](ZA0054-Keep-the-two-units-of-a-container-together.md) a body of two statements.
  A rule that is [off](../../Terms.md) at a gap hands it back, so this rule writes the blank line.
- A comment directly above the statement below the call moves with it, so the blank line goes above the comment.
- A directive in the gap keeps it as written.
- A pragma that silences this rule at a gap hands the gap back, and the grouping rules read a run across it again.
- This rule has no tight counterpart; leave it disabled to keep base calls tight.
