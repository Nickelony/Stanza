# separate-receiver-groups

**Level: opt-in.**
Separates a group of two operations or more on one selected receiver from the statements beside it.

With `receiver-roots = ["item", "other"]`:

```lua
-- Before
item:load()
item:check()
other:load()
other:check()

-- After
item:load()
item:check()

other:load()
other:check()
```

- [`receiver-roots`](../Configuration.md#receiver-groups) selects the receivers, and the rule judges nothing while it selects none.
- An operation is a single-line statement that calls a method on a receiver with `:`,
  or assigns to one field or index of it, with `=` or a Luau compound operator, as `item.name = v` or `item.n += 1` do.
- Two operations share a group when their receivers start with the same name, so `item` and `item.child` are one group.
  With [`receiver-comparison = "path"`](../Configuration.md#receiver-groups) they share one only when the whole receivers match.
- A `local`, an assignment to a plain name, a call with a dot such as `item.load()`, a call on a call such as `item:query():run()`
  and a guard are no operations.
- An [assertion](separate-assertion-runs.md) such as `assert:check(x)` ends a group even when the assertion rules are off.
- A group of two operations or more is set apart from such a statement too, as in C#.
  The gap between a lone operation and such a statement is left to the other rules.
- The gap above a `return`, `break`, `goto` or `continue` goes to [`separate-jump-statements`](separate-jump-statements.md)
  where that rule is on and asks for it, as `ZA0010` leaves it to `ZA0013`. Otherwise this rule takes it.
- A comment and a multi-line operation end a group.
  An operation that shares its line with another statement is no operation, so it joins no group, as in C#.
- A comment between a group and the statement beside it does not stop the blank line, which goes above the comment, as in C#.
- Two lone operations on different receivers stay tight.
- [`keep-receiver-groups-together`](keep-receiver-groups-together.md) removes the blank lines inside a group, and both rules can be on.
- StyLua keeps one blank line between statements and adds none, so it keeps the fix.

## C# counterpart

[ZA0010 - Separate receiver groups](../../csharp/rules/ZA0010-Separate-receiver-groups.md).

## Python counterpart

[ZA3010 - separate-receiver-groups](../../python/rules/ZA3010-separate-receiver-groups.md).

## JS counterpart

[`separate-receiver-groups`](../../js/rules/separate-receiver-groups.md).

## Rust counterpart

[`separate-receiver-groups`](../../rust/rules/separate-receiver-groups.md).
