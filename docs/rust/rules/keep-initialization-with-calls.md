# keep-initialization-with-calls

**Level: opt-in.**
Removes the blank lines between a single-line `let` that opens a stanza with the value of a call
and the first call on the name it binds, alone or at the start of a chain of method calls.

```rust
// Before
print("test");

let mut item = Item::new();

item.load();
item.check();

// After
print("test");

let mut item = Item::new();
item.load();
item.check();

// Before
print("test");

let mut command = Command::new("git");

command.arg("status").arg("--short");

// After
print("test");

let mut command = Command::new("git");
command.arg("status").arg("--short");

// Unchanged - the chain spans three lines
print("test");

let mut command = Command::new("git");

command
    .arg("status")
    .arg("--short");
```

- The initialization binds one plain name, `x` or `mut x`, to the value of a call or a method call, awaited or with a `?` or not.
- It stands alone, as [`keep-jump-with-binding`](keep-jump-with-binding.md) says.
- The first call is a single-line statement that calls a method on that name, alone or at the start of a chain.
  An `.await`, a `?` and parentheses are transparent inside the chain and around its root,
  as in `client.open().await?.write(data)?`, `(client).open()` and `client?.open()`.
- Only method calls link the chain, so a field, as in `item.child.load()`, an index or a call on `self` keeps the blank line.
- The rule keeps only the first gap. The other rules judge the calls below it.
- A comment between the two, a trailing comment included, keeps the blank line.
- The rule wins the gap it judges, so the rules that add a blank line ask for none there.
  A blank line another rule asks for inside the group goes above the group instead, as [The boundary of a kept group](../../../rust/docs/Rule-map.md#the-boundary-of-a-kept-group) says.
- A body of the two statements alone belongs to [`keep-two-units-together`](keep-two-units-together.md) while that rule is on.
- `rustfmt` adds no blank line between statements, so it keeps the fix.

## C# counterpart

[ZA0062 - Keep an initialization with its calls](../../csharp/rules/ZA0062-Keep-an-initialization-with-its-calls.md).

## Python counterpart

[ZA3062 - keep-initialization-with-calls](../../python/rules/ZA3062-keep-initialization-with-calls.md).

## JS counterpart

[`keep-initialization-with-calls`](../../js/rules/keep-initialization-with-calls.md).

## Lua counterpart

[`keep-initialization-with-calls`](../../lua/rules/keep-initialization-with-calls.md).
