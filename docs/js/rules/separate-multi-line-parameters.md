# separate-multi-line-parameters

**Level: stanza.**
Adds a blank line between neighboring parameters when either spans more than one line.

```ts
// Before
function make(
	name: string,
	options: {
		deep: boolean;
	},
) {}

// After
function make(
	name: string,

	options: {
		deep: boolean;
	},
) {}
```

- The rule judges the parameters of a function, method, constructor or function type.
- A comment directly above the parameter moves with it, so the blank line goes above the comment.
- The rule leaves parameters that share a line as written.
- [`keep-single-line-parameters-together`](keep-single-line-parameters-together.md) removes the blank line between two single-line parameters.

## C# counterpart

[ZA0161 - Separate multi-line parameters](../../csharp/rules/ZA0161-Separate-multi-line-parameters.md).

## Python counterpart

[ZA3161 - separate-multi-line-parameters](../../python/rules/ZA3161-separate-multi-line-parameters.md).

## Rust counterpart

[`separate-multi-line-elements`](../../rust/rules/separate-multi-line-elements.md).
