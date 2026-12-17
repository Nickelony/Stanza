# keep-single-line-arguments-together

**Level: stanza.**
Removes the blank line between two single-line arguments.

```ts
// Before
create(
	name,

	true,
);

// After
create(
	name,
	true,
);
```

- The rule judges the arguments of a call or a `new` expression. It leaves arguments that share a line alone, as in `run(a, () => {`.
- A comment in the gap, including a trailing comment, keeps the blank line.
- A multi-line argument keeps its blank lines.
  [`separate-multi-line-arguments`](separate-multi-line-arguments.md) adds them where they are missing.
- After the fix, Prettier can join a list that fits on one line.

## C# counterpart

[ZA0153 - Keep single-line arguments together](../../csharp/rules/ZA0153-Keep-single-line-arguments-together.md).

## Python counterpart

[ZA3153 - keep-single-line-arguments-together](../../python/rules/ZA3153-keep-single-line-arguments-together.md).

## Rust counterpart

[`keep-single-line-elements-together`](../../rust/rules/keep-single-line-elements-together.md).

## Lua counterpart

[`keep-single-line-elements-together`](../../lua/rules/keep-single-line-elements-together.md).
