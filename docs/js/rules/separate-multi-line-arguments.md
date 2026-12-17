# separate-multi-line-arguments

**Level: stanza.**
Adds a blank line between neighboring arguments when either spans more than one line.

```ts
// Before
create(
	name,
	(key) => {
		warn(key);
	},
);

// After
create(
	name,

	(key) => {
		warn(key);
	},
);
```

- The rule judges the arguments of a call or a `new` expression. It leaves arguments that share a line alone, as in `run(a, () => {`.
- A comment directly above the argument moves with it, so the blank line goes above the comment.
- [`keep-single-line-arguments-together`](keep-single-line-arguments-together.md) removes the blank line between two single-line arguments.

## C# counterpart

[ZA0151 - Separate multi-line arguments](../../csharp/rules/ZA0151-Separate-multi-line-arguments.md).

## Python counterpart

[ZA3151 - separate-multi-line-arguments](../../python/rules/ZA3151-separate-multi-line-arguments.md).

## Rust counterpart

[`separate-multi-line-elements`](../../rust/rules/separate-multi-line-elements.md).

## Lua counterpart

[`separate-multi-line-arguments`](../../lua/rules/separate-multi-line-arguments.md).
