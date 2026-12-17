# keep-single-line-array-elements-together

**Level: stanza.**
Removes the blank line between two single-line array elements.

```ts
// Before
const queue = [
	first,

	second,
];

// After
const queue = [
	first,
	second,
];
```

- A destructuring pattern such as `const [a, b] = values;` stays as written. The rule skips array holes.
- A comment in the gap, including a trailing comment, keeps the blank line.
- A multi-line array element keeps its blank lines.
  [`separate-multi-line-array-elements`](separate-multi-line-array-elements.md) adds them where they are missing.
- After the fix, Prettier can join a list that fits on one line.

## C# counterpart

[ZA0143 - Keep single-line collection elements together](../../csharp/rules/ZA0143-Keep-single-line-collection-elements-together.md).

## Python counterpart

[ZA3143 - keep-single-line-collection-elements-together](../../python/rules/ZA3143-keep-single-line-collection-elements-together.md).

## Rust counterpart

[`keep-single-line-elements-together`](../../rust/rules/keep-single-line-elements-together.md).

## Lua counterpart

[`keep-single-line-elements-together`](../../lua/rules/keep-single-line-elements-together.md).
