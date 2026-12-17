# separate-multi-line-declarators

**Level: stanza.**
Separates a declarator that spans more than one line from the declarator beside it in one declaration.

```ts
// Before
let retries = 0,
	options = {
		timeout: 100,
	},
	done = false;

// After
let retries = 0,

	options = {
		timeout: 100,
	},

	done = false;
```

- A declarator is one `name = value` of a `const`, `let`, `var` or `using` declaration that declares more than one name.
- Two declarators on one line, as in `let a = 1, b = {`, are joined, and the rule leaves them.
- A declaration in the head of a `for`, `for-in` or `for-of` loop is left alone, because a blank line there splits the head of the loop.
- The separating half of a [pair](../../../js/eslint-plugin/docs/Rule-map.md#pairs-and-their-tight-halves)
  with [`keep-multi-line-declarators-together`](keep-multi-line-declarators-together.md),
  which owns the gaps it judges while it is enabled.
- Prettier removes every blank line between the declarators of one declaration, so the two disagree.
  The presets give Stanza the last word: run Prettier, then `eslint --fix`, and gate the code with ESLint instead of `prettier --check`.
- The [`prettier` config](../Relation-to-Prettier.md#who-has-the-last-word) gives Prettier the last word,
  turning this rule off and its tight half on.

## C# counterpart

[ZA0171 - Separate multi-line declarators](../../csharp/rules/ZA0171-Separate-multi-line-declarators.md).
