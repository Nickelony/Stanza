# keep-single-line-declarators-together

**Level: minimal.**
Removes the blank line between two declarators of one declaration when each spans a single line.

```ts
// Before
let first = 0,

	second = 1,

	third = 2;

// After
let first = 0,
	second = 1,
	third = 2;
```

- A declarator that spans several lines keeps the blank line,
  and [`separate-multi-line-declarators`](separate-multi-line-declarators.md) asks for it where enabled.
- A comment in the gap, a trailing comment included, keeps the blank line.
- The rule reports the gap of a declaration of two single-line declarators too,
  whether or not [`keep-two-units-together`](keep-two-units-together.md) is on, because a declaration is not among that rule's containers.
- Prettier removes the same blank lines, so the rule matters for a project that runs no formatter.

## C# counterpart

[ZA0173 - Keep single-line declarators together](../../csharp/rules/ZA0173-Keep-single-line-declarators-together.md).
