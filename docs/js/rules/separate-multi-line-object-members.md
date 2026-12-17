# separate-multi-line-object-members

**Level: stanza.**
Adds a blank line between neighboring object members when either spans more than one line.

```ts
// Before
const retry = {
	attempts: 3,
	backoff: {
		factor: 2,
	},
};

// After
const retry = {
	attempts: 3,

	backoff: {
		factor: 2,
	},
};
```

- A destructuring pattern such as `const { a, b } = value;` stays as written.
  [`separate-multi-line-constructs`](separate-multi-line-constructs.md) judges the members of interfaces and type literals.
- A comment directly above the object member moves with it, so the blank line goes above the comment.
- The rule leaves object members that share a line as written.
- [`keep-single-line-object-members-together`](keep-single-line-object-members-together.md) removes the blank line between two single-line object members.

## C# counterpart

[ZA0131 - Separate multi-line initializer members](../../csharp/rules/ZA0131-Separate-multi-line-initializer-members.md).

## Python counterpart

[ZA3141 - separate-multi-line-collection-elements](../../python/rules/ZA3141-separate-multi-line-collection-elements.md).

## Rust counterpart

[`separate-multi-line-elements`](../../rust/rules/separate-multi-line-elements.md).

## Lua counterpart

[`separate-multi-line-table-fields`](../../lua/rules/separate-multi-line-table-fields.md).
