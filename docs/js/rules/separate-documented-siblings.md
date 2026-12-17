# separate-documented-siblings

**Level: stanza.**
Adds a blank line above a JSDoc block that leads a single-line statement or member, so a documented unit stands apart from the unit above it.

```ts
// Before
interface Options {
	name: string;
	/** The size of the buffer. */
	size: number;
}

// After
interface Options {
	name: string;

	/** The size of the buffer. */
	size: number;
}
```

- A JSDoc block opens with `/**`. A `/***` banner and an empty `/**/` are plain comments, which [`separate-commented-siblings`](separate-commented-siblings.md) judges.
- A tool directive written as `/** @ts-ignore */` is no JSDoc block, and neither sibling rule asks for a blank line above it.
- Only `@ts-ignore`, `@ts-expect-error` and the `__PURE__` marks count behind the second star, as only their tools read them there.
  A directive below the first line of a `/**` block is read as JSDoc.
- The rule asks for the gap only when both neighbors are single-line, because [`separate-multi-line-constructs`](separate-multi-line-constructs.md) owns the others.
- A block separated from the unit below by a blank line is not leading it.
- A block that trails the unit above stays with it.
- A run of comments that holds a JSDoc block belongs to this rule, so a tool directive above the block travels with it.
- A statement, a class member, an interface member and a type literal member count, but the elements of a list do not.
- Prettier keeps the blank line this rule writes.

## C# counterpart

[ZA0015 - Separate a documented sibling](../../csharp/rules/ZA0015-Separate-a-documented-sibling.md).

## Python counterpart

None. A Python docstring sits in the body of its unit and not above it, so [`ZA3016 - separate-commented-siblings`](../../python/rules/ZA3016-separate-commented-siblings.md) stays as it is.

## Rust counterpart

[`separate-documented-siblings`](../../rust/rules/separate-documented-siblings.md),
and [`separate-documented-fields-and-variants`](../../rust/rules/separate-documented-fields-and-variants.md) for the fields and variants of a type.

## Lua counterpart

[`separate-documented-siblings`](../../lua/rules/separate-documented-siblings.md).
