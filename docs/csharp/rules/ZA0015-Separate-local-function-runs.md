# ZA0015 - Separate local function runs

**Suggestion, off by default.**
Separates a [run](../../Terms.md) of two or more neighboring single-line local functions from its neighbors.

```csharp
// Before
return total;
static int Square(int v) => v * v;
static int Clamp(int v) => Math.Clamp(v, 0, 100);

// After
return total;

static int Square(int v) => v * v;
static int Clamp(int v) => Math.Clamp(v, 0, 100);
```

- A local function is single-line when its whole declaration, attributes and body included, stands on one line.
  A multi-line local function has no run: [`ZA0001`](ZA0001-Separate-multi-line-constructs.md) owns the gaps beside it.
- Local functions are one kind whatever they return, take or call, so an expression body and a single-line block body join one run.
- A lone local function stays tight.
- Where [`stanza_local_function_modifiers`](../options/stanza_local_function_modifiers.md) is `split`,
  `static` local functions and the others form runs of their own. Other modifiers, such as `async` and `unsafe`, never split a run.
- A declaration on its own, directly above a run of local functions, takes its blank line from this rule,
  and stays tight against the run while this rule is [off](../../Terms.md).
- A gap where two runs meet goes to the owner that [One run of statements, several owners](../Which-rule-owns-which-gap.md#one-run-of-statements-several-owners) names.
- [`ZA0055`](ZA0055-Keep-a-run-of-statements-together.md) removes the blank lines inside a run of local functions where it is on.
