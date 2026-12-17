# keep-receiver-groups-together

**Level: opt-in.**
Removes the blank lines inside a group of operations on one selected receiver.

With `receiver-roots = ["db"]`:

```rust
// Before
db.add(&cart);

db.flush().await?;
db.count += 1;

// After
db.add(&cart);
db.flush().await?;
db.count += 1;
```

- [`receiver-roots`](../Configuration.md#receiver-groups) selects the receivers, and the rule judges nothing while it selects none.
  `receiver-comparison` chooses whether two receivers are the same by their first name or by their whole path.
- An operation and a group are what [`separate-receiver-groups`](separate-receiver-groups.md) reads as one.
- A blank line between two sections of a group stays as written, a section being two operations or more with no blank line between them.
  A lone operation beside a section joins it, and so do two lone operations.
  A lone operation between two sections keeps both its blank lines.
- The rule wins the gaps inside a group, so the rules that split runs of calls and assignments ask for no blank line there.
  A blank line another rule asks for inside the group goes above the group instead, as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- The rule asks for no blank line around a group. Turn on `separate-receiver-groups` for that.
- `rustfmt` adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0064 - Keep a receiver group together](../../csharp/rules/ZA0064-Keep-a-receiver-group-together.md).

## Python counterpart

[ZA3064 - keep-receiver-groups-together](../../python/rules/ZA3064-keep-receiver-groups-together.md).

## JS counterpart

[`keep-receiver-groups-together`](../../js/rules/keep-receiver-groups-together.md).

## Lua counterpart

[`keep-receiver-groups-together`](../../lua/rules/keep-receiver-groups-together.md).
