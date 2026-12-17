# ZA0062 - Keep an initialization with its calls

**Suggestion, off by default.**
Removes the blank line between a single-line local initialization that opens a stanza
and its first single-line call on that local, alone or at the start of a call chain.

```csharp
// Before
Print();

var item = new Item();

item.Call1();
item.Call2();

// After
Print();

var item = new Item();
item.Call1();
item.Call2();

// Unchanged - the initialization belongs to the preceding stanza
Print();
var item = new Item();

item.Call1();
item.Call2();

// Before
Print();

var item = new Item();

item.Open().Call();

// After
Print();

var item = new Item();
item.Open().Call();

// Unchanged - the chain spans two lines
Print();

var item = new Item();

item.Open()
	.Call();
```

- The initialization opens its stanza: it opens the block, has a blank line above it that no run rule removes,
  or has one that a separating rule asks for.
- The declaration binds one local to a constructor or factory call, including an awaited factory call.
  Parentheses and null suppression around the initializer are transparent.
- The next statement calls a method on that local, optionally awaited.
  Parentheses, `!` and nested awaits inside the chain are transparent, but a cast or an `as` keeps the gap.
  Only calls link the chain,
  so a `?.`, an element access or a member such as `builder.Services.AddLogging()` keeps the gap.
- A chain longer than one call keeps the gap when a call at any link names
  an [assertion root](../options/stanza_assertion_roots.md) or a [guard root](../options/stanza_guard_roots.md),
  as `result.Should().Be(5)` and `result.Open().Should()` do.
  The name of the local itself never counts.
- Where [`ZA0013`](ZA0013-Separate-a-jump-statement.md) is on, it counts the initialization and its call as a stanza of two lines before the blank line between them is removed,
  so the jump below them gets its blank line in every fix order.
- A multi-line initialization, a multi-line call or chain, a comment or a directive keeps the gap as written.
- The rule owns the gap it keeps tight, so the separating rules ask for no blank line there, as [A keep rule and the other owners of its gap](../Which-rule-owns-which-gap.md#a-keep-rule-and-the-other-owners-of-its-gap) says.
- Calls farther down follow [`ZA0004`](ZA0004-Separate-invocation-runs.md) and, on a selected receiver, [`ZA0064`](ZA0064-Keep-a-receiver-group-together.md).
