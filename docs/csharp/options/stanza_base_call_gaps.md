# stanza_base_call_gaps

Selects which base calls to set apart in a member body.
Default: `both`.
Read by [`ZA0014`](../rules/ZA0014-Separate-the-base-call.md).

| Value | Effect |
| --- | --- |
| `both` | Separate the opening and closing calls. |
| `opening` | Add a blank line only below the opening call. |
| `closing` | Add a blank line only above the closing call. |
| anything else | As `both`. |

```csharp
// Before with opening
public override void Run()
{
	base.Start();
	Work();
	base.Stop();
}

// After with opening
public override void Run()
{
	base.Start();

	Work();
	base.Stop();
}
```

- A guard can precede the opening call. The closing call must end the body.
- When the calls are adjacent, either choice asks for the same blank line between them.
- The rule leaves an unselected gap to the other rules. For example,
  [`ZA0012`](../rules/ZA0012-Separate-the-guard-clauses.md) can still separate the guards from a closing call.
