# keep-single-line-parameters-together

**Level: stanza.**
Removes the blank line between two single-line parameters.

```ts
// Before
function make(
	name: string,

	count: number,
) {}

// After
function make(
	name: string,
	count: number,
) {}
```

- The rule judges the parameters of a function, method, constructor or function type.
- A comment in the gap, including a trailing comment, keeps the blank line.
- A multi-line parameter keeps its blank lines.
  [`separate-multi-line-parameters`](separate-multi-line-parameters.md) adds them where they are missing.
- After the fix, Prettier can join a list that fits on one line.

## C# counterpart

[ZA0163 - Keep single-line parameters together](../../csharp/rules/ZA0163-Keep-single-line-parameters-together.md).

## Python counterpart

[ZA3163 - keep-single-line-parameters-together](../../python/rules/ZA3163-keep-single-line-parameters-together.md).

## Rust counterpart

[`keep-single-line-elements-together`](../../rust/rules/keep-single-line-elements-together.md).
