# ZA0061 - Keep dependent bindings together

**Suggestion, off by default.**
Removes the blank lines between neighboring single-line bindings that each read the binding above.

```csharp
// Before
string path = "input.dat";

byte[] bytes = System.IO.File.ReadAllBytes(path);

var stream = new System.IO.MemoryStream(bytes);

// After
string path = "input.dat";
byte[] bytes = System.IO.File.ReadAllBytes(path);
var stream = new System.IO.MemoryStream(bytes);

// Unchanged - destructuring ends the chain
var (catalog, store) = ReadPage();

var owner = ResolveOwner(catalog);
```

- Each declaration initializes one ordinary local name. The next initializer must read that local as a value.
  Calls, constructor arguments, member access, operators and awaited expressions can supply that read.
- The rule follows immediate neighbors only. An unrelated binding ends the chain; no statement is moved or searched for.
- A multi-line declaration ends the chain. A comment, a directive or a statement that shares its line with another ends it too.
- Deconstruction, multiple declarators, fields and resource declarations are outside the rule, so a blank line beside one stays.
- Type references, string contents, member names, `nameof` expressions, anonymous functions and queries do not supply a value read.
- An initializer that assigns or updates the preceding local, or passes it through a writable `ref` or `out` argument, is outside the rule.
  This includes dynamic calls; an `in` argument can supply a value read.
- A blank line between two [sections](../../Terms.md) of a chain that already stand tight stays as written,
  and one fix removes every eligible blank line of its chain.
- Inside a chain the rule wins over the splits by declaration kind and by written type, and it asks for no blank line around the chain.
- A chain that ends in a binding a guard checks stays whole: this rule removes its inner blank lines,
  and the upper blank line of [`ZA0023`](ZA0023-Separate-a-checked-stanza.md) or [`ZA0024`](ZA0024-Separate-a-narrowing-assertion-stanza.md) goes above the whole chain.
- If joining checked bindings would turn a blank line this rule reports into a section break,
  [`ZA0058`](ZA0058-Keep-a-guard-with-its-binding.md), [`ZA0060`](ZA0060-Keep-a-narrowing-assertion-with-its-binding.md)
  or the run rule that owns the join waits for this fix.
  With `dotnet format analyzers`, run a second pass for that join.
- Selecting only the waiting rule leaves the gap in place.
  If [`stanza_format_report_only`](../options/stanza_format_report_only.md) lists `ZA0061`, apply its fix by hand first.
- The other keep rules judge their own pairs.
  A binding whose upper blank line this rule removes is not a lone binding for [`ZA0059`](ZA0059-Keep-a-jump-with-its-binding.md).
- A boundary that a separating rule asks for inside the chain is displaced above it,
  as [The boundary of a kept group](../Which-rule-owns-which-gap.md#the-boundary-of-a-kept-group) says.
