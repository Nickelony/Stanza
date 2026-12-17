# ZA0023 - Separate a checked stanza

**Suggestion, off by default.**
Adds blank lines around a guard chain and the bindings directly above it that its checks read.

```csharp
// Before
Audit(id);
var customer = repository.Find(id);
if (customer is null) return;
Show(customer);

// After
Audit(id);

var customer = repository.Find(id);
if (customer is null) return;

Show(customer);
```

- A checked stanza holds one or more guards and the contiguous bindings above them whose names the checks read.
  A binding the checks do not read stays above the stanza; a `nameof` operand does not attach it.
- A stanza that opens or ends its block needs no blank line at that edge.
- A narrowing assertion can join a guard chain, even as its first check.
  [`ZA0024`](ZA0024-Separate-a-narrowing-assertion-stanza.md) judges a chain of narrowing assertions alone.
- A braced guard that spans several lines is a multi-line construct.
  [`ZA0001`](ZA0001-Separate-multi-line-constructs.md) separates it from its binding unless [`ZA0058`](ZA0058-Keep-a-guard-with-its-binding.md) is on.
- A neighboring run that mixes narrowing and ordinary assertions is an assertion phase, so this rule leaves it alone.
- A comment or directive between a binding and a check ends the binding group.
- The rule judges blocks, switch sections and top-level statements.
- [`ZA0012`](ZA0012-Separate-the-guard-clauses.md) owns the gap below an opening guard chain where it is on.
- [`ZA0019`](ZA0019-Separate-the-import-section.md) owns the gap below the last import,
  so a top-level stanza that follows the imports gets that blank line from it alone.
- [`ZA0013`](ZA0013-Separate-a-jump-statement.md) owns the lower gap when it asks for a blank line above a jump.
- Where [`ZA0010`](ZA0010-Separate-receiver-groups.md) asks for the same gap, this rule owns it.
- The keep rules and the rules that group runs own their gaps first, as [A keep rule and the other owners of its gap](../Which-rule-owns-which-gap.md#a-keep-rule-and-the-other-owners-of-its-gap) says.
- Where [`ZA0061`](ZA0061-Keep-dependent-bindings-together.md) keeps the checked binding with the bindings it depends on,
  the upper blank line goes above that whole kept group, as [The boundary of a kept group](../Which-rule-owns-which-gap.md#the-boundary-of-a-kept-group) says.
