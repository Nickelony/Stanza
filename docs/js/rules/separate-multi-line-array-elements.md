# separate-multi-line-array-elements

**Level: stanza.**
Adds a blank line between neighboring array elements when either spans more than one line.

```ts
// Before
const queue = [
	first,
	createTask(
		options,
	),
];

// After
const queue = [
	first,

	createTask(
		options,
	),
];
```

- A destructuring pattern such as `const [a, b] = values;` stays as written. The rule skips array holes.
- A comment directly above the array element moves with it, so the blank line goes above the comment.
- The rule leaves array elements that share a line as written.
- [`keep-single-line-array-elements-together`](keep-single-line-array-elements-together.md) removes the blank line between two single-line array elements.

## C# counterpart

[ZA0141 - Separate multi-line collection elements](../../csharp/rules/ZA0141-Separate-multi-line-collection-elements.md).

## Python counterpart

[ZA3141 - separate-multi-line-collection-elements](../../python/rules/ZA3141-separate-multi-line-collection-elements.md).

## Rust counterpart

[`separate-multi-line-elements`](../../rust/rules/separate-multi-line-elements.md).

## Lua counterpart

[`separate-multi-line-table-fields`](../../lua/rules/separate-multi-line-table-fields.md).
