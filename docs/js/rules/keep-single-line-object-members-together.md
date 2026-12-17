# keep-single-line-object-members-together

**Level: stanza.**
Removes the blank line between two single-line object members.

```ts
// Before
const retry = {
	attempts: 3,

	delay: 100,
};

// After
const retry = {
	attempts: 3,
	delay: 100,
};
```

- A destructuring pattern such as `const { a, b } = value;` stays as written.
  [`separate-multi-line-constructs`](separate-multi-line-constructs.md) judges the members of interfaces and type literals.
- A comment in the gap, including a trailing comment, keeps the blank line.
- A multi-line object member keeps its blank lines.
  [`separate-multi-line-object-members`](separate-multi-line-object-members.md) adds them where they are missing.

## C# counterpart

[ZA0133 - Keep single-line initializer members together](../../csharp/rules/ZA0133-Keep-single-line-initializer-members-together.md).

## Python counterpart

[ZA3143 - keep-single-line-collection-elements-together](../../python/rules/ZA3143-keep-single-line-collection-elements-together.md).

## Rust counterpart

[`keep-single-line-elements-together`](../../rust/rules/keep-single-line-elements-together.md).

## Lua counterpart

[`keep-single-line-elements-together`](../../lua/rules/keep-single-line-elements-together.md).
