# stanza_declaration_shapes

Controls whether deconstruction declarations and ordinary declarations can share a [run](../../Terms.md).
Default: `split`.
Read by [`ZA0002`](../rules/ZA0002-Separate-declaration-runs.md) and [`ZA0003`](../rules/ZA0003-Separate-same-type-declaration-runs.md),
and by [`ZA0052`](../rules/ZA0052-Gather-a-run-of-loose-statements.md) and [`ZA0055`](../rules/ZA0055-Keep-a-run-of-statements-together.md)
where either rule is on.

| Value         | Effect                                                   |
| ------------- | -------------------------------------------------------- |
| `split`       | deconstruction declarations form runs of their own       |
| `merge`       | deconstruction and ordinary declarations can share a run |
| anything else | as `split`                                               |

```csharp
// Before - merge leaves it as written
var (first, second) = Read();
var (third, fourth) = Read();
var count = 2;
var limit = 4;

// After with split - the deconstructions form a run of their own
var (first, second) = Read();
var (third, fourth) = Read();

var count = 2;
var limit = 4;
```

- A deconstruction declares every target, as in `var (a, b) = Read()` or `(int a, int b) = Read()`.
- A tuple value assigned to one name is an ordinary declaration.
- Constants and resource declarations are kinds of their own whatever this value says.
  [`stanza_declaration_typing`](stanza_declaration_typing.md) decides whether inferred types and explicit types split.
- Under `merge`, `ZA0003` treats `var (a, b)` and `(var a, var b)` as `var`.
  A deconstruction with any explicit type joins no run of `ZA0003`.
- A run needs at least two declarations before either rule asks for a blank line at its boundaries.
  Under `split`, a deconstruction between two lone `var` declarations leaves three single declarations.
  Neither rule asks for a blank line before a call that follows them.
