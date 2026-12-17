# ZA0017 - Separate member groups

**Suggestion, off by default.**
Adds a blank line between a [run](../../Terms.md) of two or more neighboring members of the same kind and the members beside it.

```csharp
// Before
public sealed class Widget
{
	private int _count;
	private string _name;
	public int Count => _count;
	public string Name => _name;
	public void Reset() => _count = 0;
}

// After
public sealed class Widget
{
	private int _count;
	private string _name;

	public int Count => _count;
	public string Name => _name;

	public void Reset() => _count = 0;
}
```

The blank line above `Count` ends the field run, so [`ZA0002`](ZA0002-Separate-declaration-runs.md) writes it.
The blank line above `Reset` ends the property run, so this rule writes it.

A field that stands alone before a run of members gets a blank line on both sides:

```csharp
// Before
public void Setup() => Reset();
private int _count;
public int First => _count;
public int Second => _count;

// After
public void Setup() => Reset();

private int _count;

public int First => _count;
public int Second => _count;
```

- A change in member kind ends the run.
- A field that stands alone gets no blank line above it when a blank line already stands between it and the run.
- The [rules of a run of statements](../Which-rule-owns-which-gap.md#one-run-of-statements-several-owners) own the [gaps](../../Terms.md) around their runs,
  such as a run of fields or event fields for `ZA0002`;
  this rule skips those unless the rule that owns them is [off](../../Terms.md) there.
- [`ZA0018`](ZA0018-Separate-modifier-groups.md) and [`ZA0003`](ZA0003-Separate-same-type-declaration-runs.md) leave a gap alone when one of those rules or this rule owns it.
- [`ZA0056`](ZA0056-Keep-a-run-of-members-together.md) removes the blank lines inside a run of members of one kind where it is on.
