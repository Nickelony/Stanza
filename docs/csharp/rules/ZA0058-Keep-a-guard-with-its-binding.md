# ZA0058 - Keep a guard with its binding

**Suggestion, off by default.**
Removes the blank line between a statement that binds a name and the guard clause below it that tests that name.

```csharp
// Before
Audit(id);
var customer = repository.Find(id);

if (customer is null)
{
	return;
}
Show(customer);

// After
Audit(id);
var customer = repository.Find(id);
if (customer is null)
{
	return;
}
Show(customer);

// Unchanged - the guard tests a name the binding does not give
Audit(id);
var customer = repository.Find(id);

if (id < 0) return;
Show(customer);
```

- A braced guard that spans several lines is a multi-line construct.
  [`ZA0001`](ZA0001-Separate-multi-line-constructs.md) separates it from its binding unless this rule keeps them together.
- A guard that tests the value a statement binds checks that value, so the two read as one step.
- The guard is an `if` that [`ZA0012`](ZA0012-Separate-the-guard-clauses.md) reads as one:
  no `else`, and a body of a lone jump or a throw helper, with braces or without.
  When a narrowing call such as `ArgumentNullException.ThrowIfNull` opens the group,
  [`ZA0060`](ZA0060-Keep-a-narrowing-assertion-with-its-binding.md) keeps the bindings with it.
- Contiguous bindings that the checks read form one group, whether or not [`ZA0023`](ZA0023-Separate-a-checked-stanza.md) is on.
  A binding the checks do not read stays outside the group.
- The binding is a local declaration, a deconstruction included, or a statement that assigns a name with `=`, and it may span several lines.
- The guard tests a name when its condition reads it, on its own or as the receiver of a member, such as `customer` in `customer.IsBlocked`.
  The member a dot names and a type are not read.
- A `nameof` operand or a name used only as an assignment target or an `out` argument supplies no value read.
- Names bound inside the condition do not attach an earlier binding; a closure can still read an outer binding.
- The rule judges the statements of a block, of a switch section and at the top level of a file.
- A comment or a directive in the gap, a trailing comment included, keeps the blank line.
- The rule owns the gap it keeps tight, so the separating rules ask for no blank line there, as [A keep rule and the other owners of its gap](../Which-rule-owns-which-gap.md#a-keep-rule-and-the-other-owners-of-its-gap) says.
- With [`ZA0057`](ZA0057-Keep-guard-clauses-together.md), a chain of guards below the binding joins it too. The gap below the chain belongs to the other rules.
- A boundary that a separating rule asks for inside the group is displaced above it,
  as [The boundary of a kept group](../Which-rule-owns-which-gap.md#the-boundary-of-a-kept-group) says.
