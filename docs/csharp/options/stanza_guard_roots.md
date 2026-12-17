# stanza_guard_roots

Controls which names mark a call as a throw helper: the root call's own name (`Guard(...)`),
or a name in its receiver chain (`Guard` in `Guard.NotNull(...)`).
Default: `none`.
Read by [`ZA0012`](../rules/ZA0012-Separate-the-guard-clauses.md), which treats such a call as a guard clause.
[`ZA0014`](../rules/ZA0014-Separate-the-base-call.md), [`ZA0013`](../rules/ZA0013-Separate-a-jump-statement.md) and the rules that gather or keep a run (`ZA0052`, `ZA0053`, `ZA0055` and `ZA0056`)
read it to find where the guards end.
[`ZA0023`](../rules/ZA0023-Separate-a-checked-stanza.md), [`ZA0024`](../rules/ZA0024-Separate-a-narrowing-assertion-stanza.md), [`ZA0057`](../rules/ZA0057-Keep-guard-clauses-together.md), [`ZA0058`](../rules/ZA0058-Keep-a-guard-with-its-binding.md)
and [`ZA0062`](../rules/ZA0062-Keep-an-initialization-with-its-calls.md) read it to find the guards they judge.

| Value                                     | Effect                                                                    |
| ----------------------------------------- | ------------------------------------------------------------------------- |
| a comma separated list                    | a call that holds a listed name is a guard, like `ThrowIfNull`            |
| `none`, empty, absent, or only separators | no root: only the calls of an `...Exception` type that start with `Throw` |

With `Guard` listed as a root, `Guard.NotNull(value);` is a guard, so ZA0012 writes a blank line below it;
under the default it is an ordinary call, and the rule writes nothing:

```csharp
// stanza_guard_roots = Guard
internal void M(object value)
{
	Guard.NotNull(value);

	Run(value);
}
```

- A name matches as one whole segment of the callee's dotted chain,
  so `Company.Guard.NotNull(...)` matches a bare `Guard`.
- A conditional access keeps the same root, as in `Guard?.NotNull(value)`.
- An entry with a dot matches nothing, so list the bare name instead.
- Names are compared case-sensitively.
- A `Throw` method of a type that ends in `Exception`, such as `ArgumentNullException.ThrowIfNull(value)`,
  is a throw helper without a listed name.
- The whole value `none` in any case lists no root.
  Write `None,` to select the name `None` alone.
