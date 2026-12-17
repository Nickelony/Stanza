# ZA0003 - Separate same-type declaration runs

**Suggestion, off by default.**
Adds a blank line between a [run](../../Terms.md) of two or more neighboring declarations of the same type and the declarations beside it.

```csharp
// Before
long nodeLineSpan = 1;
int startLine = 2;
int startPosition = 3;
bool hasComment = false;
bool hasDirective = false;
string leadingTrivia = string.Empty;

// After
long nodeLineSpan = 1;

int startLine = 2;
int startPosition = 3;

bool hasComment = false;
bool hasDirective = false;

string leadingTrivia = string.Empty;
```

- Whitespace inside a type does not matter, so `Dictionary<string, int>` and `Dictionary<string,int>` match.
- The rule compares the written type, so `var` and `using var` match even when the compiler infers different types.
- A deconstruction joins a `var` run only when every name uses `var` and
  [`stanza_declaration_shapes`](../options/stanza_declaration_shapes.md) is `merge`.
- A `const` declaration runs only with other `const` declarations of its type, never with a non-`const` one.
- A declaration with no neighbor of its type forms no run of its own,
  so it gets a blank line only where a neighboring run begins or ends.
- Another [grouping rule](../../Terms.md) wins a [gap](../../Terms.md) that both ask for,
  as [One run of statements, several owners](../Which-rule-owns-which-gap.md#one-run-of-statements-several-owners) says.
- A run ends where another grouping rule asks for a blank line, so `static int a; int b; string c;` holds no `int` run while `ZA0018` is on.
- [`ZA0055`](ZA0055-Keep-a-run-of-statements-together.md) and [`ZA0056`](ZA0056-Keep-a-run-of-members-together.md) remove the blank lines inside a run of declarations of one type where they are on.
