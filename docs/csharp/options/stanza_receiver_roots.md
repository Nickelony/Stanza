# stanza_receiver_roots

Selects the direct receivers that participate in configured receiver grouping.
Default: `none`.
Read by [`ZA0004`](../rules/ZA0004-Separate-invocation-runs.md), [`ZA0010`](../rules/ZA0010-Separate-receiver-groups.md) and [`ZA0064`](../rules/ZA0064-Keep-a-receiver-group-together.md).
[`ZA0052`](../rules/ZA0052-Gather-a-run-of-loose-statements.md) and [`ZA0055`](../rules/ZA0055-Keep-a-run-of-statements-together.md) read it through the runs of those rules, only while one of them is on.

| Value                   | Effect                                                                     |
| ----------------------- | -------------------------------------------------------------------------- |
| a comma separated list  | receivers that contain a matching case-sensitive name segment are selected |
| `*`                     | every eligible concrete receiver is selected                               |
| `none`, empty or absent | no receiver is selected, so ordinary run classification applies            |

With `stanza_receiver_roots = db`, and [`ZA0004`](../rules/ZA0004-Separate-invocation-runs.md) and [`ZA0055`](../rules/ZA0055-Keep-a-run-of-statements-together.md) enabled:

```csharp
// Before
db.Add(cart);

await db.Flush();
await db.Refresh(cart);

// After
db.Add(cart);
await db.Flush();
await db.Refresh(cart);
```

- The whole value `none` in any case selects no receiver.
  Write `None,` to select the name `None` alone, or `unset,` to select the name `unset` without resetting the key.
  The survey proposal keeps the comma when it selects one such name.
- An entry matches any complete receiver name: `db` selects `service.db.Items`.
  Unselected operations stay outside receiver groups, even when their root matches a selected operation.
- Selection ignores a leading `this` or `base`, so `this.db` selects the same receiver as `db`.
  A call directly on `this` or `base` has no concrete receiver.
- [`stanza_receiver_comparison`](stanza_receiver_comparison.md) chooses whether two selected receivers are the same by root or by full path.
- The key takes effect only where [`ZA0004`](../rules/ZA0004-Separate-invocation-runs.md), [`ZA0010`](../rules/ZA0010-Separate-receiver-groups.md) or [`ZA0064`](../rules/ZA0064-Keep-a-receiver-group-together.md) is on.
  Elsewhere [`ZA0006`](../rules/ZA0006-Separate-await-runs.md) reads awaited calls as usual.
- [`ZA0004`](../rules/ZA0004-Separate-invocation-runs.md) separates the runs of calls on a receiver, and [`ZA0055`](../rules/ZA0055-Keep-a-run-of-statements-together.md) keeps them tight while [`ZA0004`](../rules/ZA0004-Separate-invocation-runs.md) is enabled.
  [`ZA0010`](../rules/ZA0010-Separate-receiver-groups.md) and [`ZA0064`](../rules/ZA0064-Keep-a-receiver-group-together.md) also group member writes, with or without [`ZA0004`](../rules/ZA0004-Separate-invocation-runs.md).
- A receiver is a path of names and members. Parentheses and null suppression are transparent;
  calls, indexers and conditional access do not qualify as receiver paths.
- Awaits around a direct call leave its receiver unchanged.
  For example, `await await db.Open();` counts as a call on `db`, but `(await db.Get()).Open();` does not.
- A statement must fit on one line, including its semicolon, and share that line with no other statement.
  Guards, assertions, [narrowing assertions](../rules/ZA0024-Separate-a-narrowing-assertion-stanza.md), comments and directives end a receiver run.
  A blank line between two sections of a group stays.
- The JS and Python tools read the same selection under their own spelling.
  [JS Stanza](../../js/Settings.md) compares each name exactly with a segment of the path, after it removes a leading `this`, `self` or `super`,
  and writes a private member as `#db`.
  [Python Stanza](../../python/Configuration.md#receiver-groups) reads each entry as a case-sensitive glob.
