# keep-initialization-with-calls

**Level: opt-in.**
Removes the blank line between a single-line initialization that opens a stanza
and its first call on that name, alone or at the start of a call chain.

```ts
// Before
print('test');

const item = new Item();

item.call1();
item.call2();
item.call3();

// After
print('test');

const item = new Item();
item.call1();
item.call2();
item.call3();

// Unchanged - the initialization belongs to the stanza above
print('test');
const item = new Item();

item.call1();
item.call2();
item.call3();

// Unchanged - a multi-line first call stays apart
print('test');

const item = new Item();

item.call1(
	first,
	second,
);

item.call2();
item.call3();
```

```ts
// Before
print('test');

const item = new Item();

item.open().call();

// After
print('test');

const item = new Item();
item.open().call();
```

- The initialization declares one plain local name from a call or constructor, optionally awaited.
  A type assertion, a `satisfies` operator or a non-null `!` around the call or the await does not matter.
  It opens the container or follows a blank line that holds only whitespace.
- The first call must be a single-line expression statement on that name, optionally awaited.
  A destructuring declaration and an assignment stay outside the rule.
- Only calls link the chain,
  so a `?.`, a computed member or a member such as `item.child.call()` keeps the gap.
- Parentheses, `!` and nested awaits inside the chain are transparent.
  An `as`, a `satisfies` or a `<T>x` assertion around the name or a link, as in `(item as Item).open().call()`,
  erases at runtime and leaves the chain whole.
- A chain longer than one call keeps the gap
  when a call at any link names an assertion or a guard root of the [settings](../Settings.md),
  as `item.expect().toBe(5)` does, an awaited link included.
  The initialized name itself never counts.
- The rule keeps only the first gap. The invocation rules judge the calls below it.
  The [receiver setting](separate-invocation-runs.md#settings) can group calls of different methods on a configured receiver.
- A multi-line initialization, first call or chain, a comment on either edge
  and a keep or run rule holding the upper gap prevent the join.
- A blank line another enabled rule asks for above the initialization counts as standing there,
  unless a rule that removes the blank lines of a run takes that gap.
- A separation another rule asks for inside the kept group moves above the group, as the [rule map](../../../js/eslint-plugin/docs/Rule-map.md#rules-that-keep-a-pair-together) says.
- [`keep-two-units-together`](keep-two-units-together.md) owns a container of two single-line statements while that rule is enabled.

## C# counterpart

[ZA0062 - Keep an initialization with its calls](../../csharp/rules/ZA0062-Keep-an-initialization-with-its-calls.md).

## Python counterpart

[ZA3062 - keep-initialization-with-calls](../../python/rules/ZA3062-keep-initialization-with-calls.md).

## Rust counterpart

[`keep-initialization-with-calls`](../../rust/rules/keep-initialization-with-calls.md).

## Lua counterpart

[`keep-initialization-with-calls`](../../lua/rules/keep-initialization-with-calls.md).
