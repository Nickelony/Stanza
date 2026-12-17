# ZA0501 - Name the arguments of a call

**Suggestion, off by default.**
Writes the name of the bound parameter before each unnamed argument of a call that passes at least [`stanza_named_argument_min_arguments`](../options/stanza_named_argument_min_arguments.md) arguments,
except an identifier or an `out` declaration that carries its parameter's name while [`stanza_named_argument_match`](../options/stanza_named_argument_match.md) is `allow`.

```csharp
// Before - four arguments, and nothing but their order says which is which
Draw(640, 480, true, "image.png");

// After - each argument names the parameter it binds to
Draw(width: 640, height: 480, smooth: true, path: "image.png");
```

- A call is an invocation, an object creation, a `this` or `base` constructor initializer,
  the base call of a primary constructor, or an indexer access.
- The rule reports once per call, at its argument list, and its fix names every argument the rule asks for.
- An argument that already has a name is left as it is.
- This rule and [`ZA0502`](ZA0502-Name-the-literal-arguments-of-a-call.md) prefix a reserved keyword or `await` with `@`.
  An async method or lambda needs the escape in `@await: true`.
- A conditional directive (`#if`, `#elif`, `#else` or `#endif`) in a receiver or argument list rules out the edit,
  even inside a lambda block. Another [view](../../Terms.md) can shift arguments or declare an overload the compiler cannot see.
- When a conditional block ends immediately before a call, the rule checks each disabled piece between directives separately.
  A piece that cannot stand alone as complete statements might supply a receiver such as `other.`,
  so the rule skips the call.
- A directive around the whole call still lets the rule check the active branch.
  A `#region` or `#pragma` does not count as a conditional directive.
- Below C# 7.2 a named argument cannot precede a positional one, so only the leading arguments that carry their parameter's name stay unnamed,
  and every argument after the first one named is named too.
- The rule skips a call if the names would select another overload or make the call ambiguous.
  Inside a lambda, it also checks enclosing calls and operators for overload changes and conditional directives,
  even when the lambda sits in a conditional expression or a switch arm.
- Adding or removing an argument name changes the text an enclosing call captures with `CallerArgumentExpression`.
  For example, [`ZA0502`](ZA0502-Name-the-literal-arguments-of-a-call.md) can name the literal in `Check(M(1,true))`,
  changing the captured string to `M(1,enabled: true)`.
  Both calls still bind to the same methods.
- The rule skips calls in lambdas passed to a conditional indexer or an indexer in an object initializer.
  It also skips them when a collection initializer chooses the overload of `Add`.
- In a query, the compiler checks that each clause still calls the same method.
  For example, removing a name from `select x.Move(width: width)` can let a different `Select` overload win.
- Fix All checks edits together when they share a query or a call or operator that takes a lambda.
  It checks each group independently, so a conflict in one group leaves the others free to change.
- If the compiler cannot confirm the same bindings for a group, Fix All keeps the complete action
  whose first edit comes earliest in the source. Run Fix All again to check the remaining names.
- The rule skips a call when a conditional block holds the selected declaration or overlaps its parameter list.
  The same check applies to calls and operators that supply a lambda's parameter types.
- The rule looks for disabled overloads beside the selected member and for local functions in enclosing blocks.
  In the call's file, it also checks partial declarations and base classes from the receiver to the selected member.
  A matching name can rule out the edit even when the signatures differ.
- For a fully disabled partial declaration, the rule matches the type name and the number of type parameters.
  An unrelated type in another namespace can therefore prevent an edit.
- The rule checks receivers, arguments and operator operands, including the inputs to nested calls and indexers.
  In `Move(Get(w), true)`, a different type for `w` can select another overload of `Get` and change the parameter name for `true`.
- The rule checks type aliases in declarations such as `foreach (V v in items)` and `out Width width`.
  It also checks explicit types in casts, `as` expressions and initializers such as `var v = new V()`.
- The rule follows up to two inferred locals through an initializer, a `foreach` collection or a call that supplies `out var`.
  In `Read(w, out var v)`, a branch in the call or a conditional type for `w` can change the type of `v`.
- For `var (width, height) = pair`, the rule checks the whole source and the output parameters of `Deconstruct`.
  This includes the outputs a record generates from its positional parameters.
  A conditional type for one element can keep the name of another.
- In `Reader r = new(out var v)`, a conditional alias for `Reader` can change the type of `v`.
  The rule checks the type in a declaration, a cast or a simple assignment to a name.
  It skips the edit if the constructor target is uncertain.
- The checks cover indexer receivers, explicit type arguments and the target of a lambda or `new(...)`.
  In `r?.Child.M(true, true)`, the rule follows the receiver through `Child` to `r`.
- The rule checks conditional aliases, namespace imports and `using static` directives in scope.
  It reads complete imports in disabled text and `global using` directives in other files.
  An inner import can hide a type from an outer namespace or start with an alias declared outside it.
- In `using Alias = NS.Two;`, `NS` can name a namespace or another alias.
  For a declaration in another file the rule checks both candidates.
  It follows alias targets in the active build and can miss aliases that change together.
- Imports can change the binding of an unqualified static member or an extension method.
  The rule checks implicit calls to `Deconstruct` and `GetAwaiter` at the deconstruction or `await` expression.
- The rule looks up imported names in the active compilation.
  It can miss a type absent from that build, and a matching name can prevent an edit even when the call would bind the same way.
- The compiler checks the edit in the active view.
  The rule reads disabled pieces separately and can miss a declaration split across directives.
  It does not trace arbitrary data flow or search other files for hidden candidates.
- The rule can miss a type change under `#if` in a query variable, a LINQ projection, an anonymous type's member,
  a `var` pattern, a `switch` expression, an enumerator's `Current` or an awaiter's `GetResult`.
  Build and test each configuration after applying the fix.
- [`stanza_named_argument_case`](../options/stanza_named_argument_case.md) decides what counts as the same name.
- A call is left alone when any argument binds to no parameter or to a `params` parameter,
  because naming some arguments and not others leaves a shape no fix can finish.
- A call the compiler cannot bind as a whole is left alone.
- Calls through a delegate, array element accesses and attribute arguments are left alone.
  So are a conditional element access such as `grid?[row, column]` and an indexer written in an object initializer.
- A call inside an expression tree is left alone in every language version.
  Up to C# 13 an expression tree may not contain a named argument. From C# 14 on it may, if the argument stands at its own position.
- A query over `IQueryable` can pass its final `select` to the method for a preceding `from` or `join`.
- The inner sequence of a `join` is an ordinary argument, so a call there can take names.
- In any part of a query, the rule skips a call if it would write a query keyword such as `on` or `where` as an argument name.
  Outside the query, `on: true` is valid.
- [`ZA0503`](ZA0503-Remove-a-redundant-argument-name.md) removes the name of each argument that carries it,
  so from C# 7.2 on the rules never undo each other under `allow`.
- [`ZA0502`](ZA0502-Name-the-literal-arguments-of-a-call.md) names the literals alone,
  and leaves a call this rule reports to this rule.
