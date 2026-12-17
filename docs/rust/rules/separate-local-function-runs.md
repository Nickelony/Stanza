# separate-local-function-runs

**Level: stanza.**
Separates a run of two or more neighboring `fn` items inside a block from the statements beside it.

```rust
// Before
let base = 1;
fn one() -> u32 { 1 }
fn two() -> u32 { 2 }
one() + two() + base

// After
let base = 1;

fn one() -> u32 { 1 }
fn two() -> u32 { 2 }

one() + two() + base
```

- A local function is an `fn` item among the statements of a block.
  The `fn` items of a file, a `mod` or an `impl` are items, which [`separate-item-groups`](separate-item-groups.md) judges.
- A lone local function stays tight against a single-line neighbor.
- A `let` on its own directly above a run, and a gap a multi-line statement asks for, are read as
  [How a run ends](../../../rust/docs/Rule-map.md#how-a-run-ends) says.
- A local function that spans several lines is set apart by [`separate-multi-line-constructs`](separate-multi-line-constructs.md) too.
- `rustfmt` writes the body of an `fn` over several lines, so after it this rule rarely finds a single-line run,
  and the multi-line rule owns the gaps.

## C# counterpart

[ZA0011 - Separate local function runs](../../csharp/rules/ZA0011-Separate-local-function-runs.md).

## Python counterpart

None. Black and `ruff format` write a nested `def` over several lines, apart from a `...` stub,
so a run of single-line local functions does not occur and the formatters own the gaps around a nested function.

## JS counterpart

None. Prettier expands a nested function that has a body onto several lines,
so [`separate-multi-line-constructs`](../../js/rules/separate-multi-line-constructs.md) sets it apart.

## Lua counterpart

[`separate-local-function-runs`](../../lua/rules/separate-local-function-runs.md).
