# ZA0651 - Use a pattern for a null check

**Suggestion, on by default.**
Writes `x is null` and `x is not null` for `x == null` and `x != null`, wherever the pattern means the same.
A pattern calls no operator, so the rule binds the operand and leaves a comparison alone where `==` could do more than test for `null`.

```csharp
// Before
static string Describe(Exception error)
{
	if (error == null)
		return "none";

	return null != error.InnerException ? error.InnerException.Message : error.Message;
}

// After
static string Describe(Exception error)
{
	if (error is null)
		return "none";

	return error.InnerException is not null ? error.InnerException.Message : error.Message;
}
```

A type that declares its own `==` keeps the comparison, because the pattern would skip the operator:

```csharp
// Unchanged - Name counts an empty name as null, which the pattern would not
class Name
{
	public string Text = "";

	public static bool operator ==(Name left, Name right) => (left?.Text ?? "") == (right?.Text ?? "");
	public static bool operator !=(Name left, Name right) => !(left == right);

	static bool IsBlank(Name name) => name == null;
}
```

- `null == x` turns into `x is null` too, unless a comment stands between the two operands.
  A parenthesized `(null)` keeps the comparison.
- An equality on the left takes parentheses, so `a == b == null` becomes `(a == b) is null`.
- The keywords take a space where the operator touched its operand, `null` or a comment, so `x==null` becomes `x is null`.
- `is null` needs C# 7 and `is not null` C# 9, and an operand that is a pointer or a type parameter takes either only from C# 8.
  The rule reads the language version of the project and leaves a comparison the version cannot write.
- A comparison stays as written where the operand's type, a base class or the constraint of a type parameter declares `==` or `!=`.
  That includes a static abstract operator.
- `string`, a delegate, a sealed record with generated equality, a nullable value type and a pointer are rewritten,
  because their `==` against `null` only tests for it.
  The operator of a nullable struct lifts, and the lifted form answers `null` without calling it.
- A record that declares its own `Equals` keeps the comparison.
  For an unsealed record, `x == null` and `x != null` can call a derived record's `Equals`, so they stay too.
  In `null == x`, the generated operator skips that call.
- A non-nullable value type keeps the comparison, because `==` there always answers `false` and `is null` does not compile.
  So do `dynamic`, a constant, two `null` literals and an operand that does not bind.
- In `Pick(x => x == null)`, a pattern can let another overload supply a different type for `x`.
  For a lambda with inferred parameter types or a query, the compiler binds a copy of the statement or initializer.
  The calls, delegate types and query methods must stay the same.
- A single edit can change the overload even when the complete rewrite would keep it.
  The rule tries the complete rewrite first.
  If each target has at most four checks, it also tries each target's subsets.
  Independent targets share a trial for the same positions.
- If any target has five or more checks, the rule tries only the complete rewrite.
  The fix checks each requested edit before offering it.
  A reported check can have no individual fix even when Fix All can rewrite it.
- A change in binding can keep other checks in the statement as written.
  A call to a local function declared inside the lambda can also prevent the edit,
  because the compiler can treat the copy as a separate function.
- Fix All checks the selected edits, which a pragma can limit.
  If they change a binding, it considers the first edit per statement or initializer it binds
  and the first outside inferred lambdas and queries.
  It applies only the first safe candidate in source order.
- A comparison inside an expression tree stays, because an expression tree holds no pattern.
  This includes a lambda passed to `IQueryable` and a query over one, even when a `from` or `join` takes the final `select`.
  A `join` takes its inner sequence as an ordinary argument.
- The rule checks every clause for an expression tree.
  In a custom query where `Where` takes a tree but returns an array, the rule can skip a safe edit in the final `select`.
- A conditional declaration can give a lambda an expression tree as its target in another build.
  The rule checks the target type in a declaration, assignment, cast or argument.
- A query can switch from `IEnumerable<T>` to `IQueryable<T>` in another build.
  The rule follows the source of the first `from` through nested queries and inferred locals.
- For a lambda argument, a branch in the call can change the target.
  The rule checks the receiver, explicit type arguments and sibling arguments,
  including `Get<Width>()` in `M(Get<Width>(), x => x == null)`.
- The rule checks the delegate in `d(x => x == null)` and the target type of `new(x => x == null)`.
  It follows a bound field or parameter to its declaration even in another file.
- A conditional directive that splits the check can change an operand in another [view](../../Terms.md).
  The rule skips a split check but can rewrite a complete comparison inside a branch.
- The rule checks the operand's declaration and the [imports in scope](ZA0501-Name-the-arguments-of-a-call.md).
  It follows the inputs of calls and indexers, the receiver of `?.`, the expression after `await` and the operands of `??` and both branches of `?:`.
- A disabled operator or a record's disabled `Equals` can change the result too.
- For a partial type, the rule looks for its name in disabled declarations across the compilation.
  A directive can separate the name from the type keyword, so a matching name at the start of a disabled fragment counts too.
- The rule follows [inferred locals](ZA0501-Name-the-arguments-of-a-call.md), including deconstructions.
  It can miss a change to the operand's type under `#if`.
  It does not trace chains of assignments, search for every disabled overload or bind every configuration.
- [`ZA0652`](ZA0652-Use-an-equality-operator-for-a-null-check.md) writes the comparison instead.
  This rule is the [default half](../../Terms.md) of the pair, and it owns the check where both halves are enabled from one source.
  [The pair table](../Which-rule-owns-which-gap.md#pairs-and-their-default-halves) lists the pair.
- Roslynator's `RCS1248` makes the same change in either direction, so a project enables one of the two.
- The [C# pattern matching guide](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/patterns/pattern-matching) recommends both null patterns.
  [IDE0041](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/ide0041) prefers `is null` by default.
  In `dotnet format style` it rewrites `(object)x == null` but leaves `x == null` alone.
  This rule also covers the plain comparison.
