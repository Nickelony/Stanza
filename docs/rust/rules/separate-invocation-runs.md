# separate-invocation-runs

**Level: stanza.**
Separates a run of two or more neighboring calls of one callee from the statements beside it.

```rust
// Before
let line = format!("{total}");
println!("Total:");
println!("{line}");
log(total);

// After
let line = format!("{total}");

println!("Total:");
println!("{line}");

log(total);
```

- A call statement calls a function, a method or a macro, as `log(x);`, `out.write(x);` or `println!(x);` do.
- Calls are of one callee when their whole paths match, whitespace and comments left out, as in Python and JS,
  so `out.write` and `out.flush` are two callees, and `a().b()` and `a.b()` are two too.
  C# compares the method name alone, so `a.log(1); b.log(2);` is one run there and two callees here.
- The arguments of a call in the path are left out, so `map.entry(a).or_insert(0);` and `map.entry(b).or_insert(0);` call one callee.
- So are an index and generic arguments, so `v[0].push(1);` and `v[1].push(2);` call one callee, as do `Foo::<u8>::new` and `Foo::<u16>::new`.
- A `?` or parentheses around the call change nothing, so `f(a)?;` calls `f`, and so does `let _ = f(a)?;`.
- A `let _ = f();` discards the value of a call, so it is a call of `f`, as `_ = Read();` is in C#.
- An `assert!` is an assertion, which [`separate-assertion-runs`](separate-assertion-runs.md) judges.
- An awaited call is an `.await` statement and joins no run of calls.
- The expression that ends a block is its value and no call statement, so it joins no run.
- A lone call stays tight.
- A `let` on its own directly above a run, and a gap a multi-line statement asks for, are read as
  [How a run ends](../../../rust/docs/Rule-map.md#how-a-run-ends) says.
- A comment directly above a call moves with it, so the blank line goes above the comment.
- `rustfmt` keeps one blank line between statements and adds none, so it keeps the fix.

## C# counterpart

[ZA0004 - Separate invocation runs](../../csharp/rules/ZA0004-Separate-invocation-runs.md).

## Python counterpart

[ZA3004 - separate-invocation-runs](../../python/rules/ZA3004-separate-invocation-runs.md).

## JS counterpart

[`separate-invocation-runs`](../../js/rules/separate-invocation-runs.md).

## Lua counterpart

[`separate-invocation-runs`](../../lua/rules/separate-invocation-runs.md).
