# separate-multi-line-constructs

**Level: stanza.**
Adds a blank line at a gap when either neighbor spans more than one line.

```ts
// Before
const options = buildOptions();
for (const section of options.sections) {
	bind(section);
}
logger.info('Starting the host.');

// After
const options = buildOptions();

for (const section of options.sections) {
	bind(section);
}

logger.info('Starting the host.');
```

- A construct needs no block: a wrapped call, a chain of calls, a template literal over several lines
  and a class or a member with a decorator on its own line all count.
- A comment directly above the second unit travels with it, so the blank line goes above the comment.
- A comment that trails the first unit on its last line stays with that unit.
- Two imports in a row stay together, even when one spans several lines.
- Overload signatures, and a getter with its setter, stay together, as the [quirks](../../../js/eslint-plugin/docs/Quirks.md#gaps-where-no-rule-inserts-a-blank-line) say.
- The rule judges the statements of a file, a block, a `static` block, a `declare module` block and a switch case,
  and the members of a class, an interface and a type literal.
- The children of a JSX element belong to [`separate-multi-line-jsx-children`](separate-multi-line-jsx-children.md),
  and the cases of a `switch` statement to [`separate-multi-line-switch-cases`](separate-multi-line-switch-cases.md).

## C# counterpart

[ZA0001 - Separate multi-line constructs](../../csharp/rules/ZA0001-Separate-multi-line-constructs.md).

## Rust counterpart

[`separate-multi-line-constructs`](../../rust/rules/separate-multi-line-constructs.md),
with the fields and variants of a type in [`separate-multi-line-fields-and-variants`](../../rust/rules/separate-multi-line-fields-and-variants.md).

## Lua counterpart

[`separate-multi-line-constructs`](../../lua/rules/separate-multi-line-constructs.md).
