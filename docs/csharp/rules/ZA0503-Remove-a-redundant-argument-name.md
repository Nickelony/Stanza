# ZA0503 - Remove a redundant argument name

**Suggestion, off by default.**
Removes the name from an argument such as `width: width` when the argument is an identifier or an `out` declaration that carries its parameter's name,
and sits at that parameter's own position.

```csharp
// Before - the name and the argument beside it are the same word
Draw(width: width, height: height, smooth: true, path: path);

// After - every argument that carries its parameter's name loses the repeat
Draw(width, height, smooth: true, path);
```

- The rule reads the arguments in order and stops at the first one that is not at its parameter's own position,
  or that fills a `params` array.
- A call that writes no name is left alone.
- An enclosing call can [capture the edited text](ZA0501-Name-the-arguments-of-a-call.md) with `CallerArgumentExpression`.
- The rule follows [`ZA0501`](ZA0501-Name-the-arguments-of-a-call.md) for conditional directives in receivers or arguments,
  conditional declarations and overload checks, including Fix All.
  A name can disambiguate an overload in another view or after a sibling lambda loses a name.
- The rule checks the names of a call together, and the fix for any one of them removes all of them,
  because one name removed alone can let another overload win.
- A name that `#pragma warning disable` silences stays, and the rule judges the other names of the call without it.
  The rule still reports that name, with no fix, wherever it would without the pragma,
  so the pragma suppresses a report and IDE0079 does not call it unnecessary.
- A comment beside the name stays, and the removal leaves no extra space beside it.
  A directive between the name and its colon, or after the colon, keeps its own line.
- A name goes only when the expression is an identifier or an `out` declaration of that name, so `this.width` keeps its name.
- [`stanza_named_argument_case`](../options/stanza_named_argument_case.md) decides whether letter case matters when the name is compared.
- Under [`stanza_named_argument_match`](../options/stanza_named_argument_match.md) `require`,
  the rule reports nothing, because [`ZA0501`](ZA0501-Name-the-arguments-of-a-call.md) can write the names back.
- The rule ignores [`stanza_named_argument_min_arguments`](../options/stanza_named_argument_min_arguments.md),
  so a call of any size is judged.
- Before C# 7.2 a name cannot precede a positional argument,
  so the rule stops at the first name that stays, a silenced one included.
  It also stops at the first unnamed argument that carries no name, which [`ZA0501`](ZA0501-Name-the-arguments-of-a-call.md) names.
