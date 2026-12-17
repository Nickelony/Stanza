# keep-multi-line-declarators-together

**Level: opt-in.**
Removes the blank line between two declarators of one declaration when either spans more than one line.

```ts
// Before
let retries = 0,

	options = {
		timeout: 100,
	};

// After
let retries = 0,
	options = {
		timeout: 100,
	};
```

- The tight half of a [pair](../../../js/eslint-plugin/docs/Rule-map.md#pairs-and-their-tight-halves)
  with [`separate-multi-line-declarators`](separate-multi-line-declarators.md).
  An entry that enables it over a preset makes it the owner of those gaps.
- A comment in the gap, a trailing comment included, keeps the blank line.
- Prettier removes the same blank lines, so the [`prettier` config](../Relation-to-Prettier.md#who-has-the-last-word) turns the rule on.

## C# counterpart

[ZA0172 - Keep multi-line declarators together](../../csharp/rules/ZA0172-Keep-multi-line-declarators-together.md).
