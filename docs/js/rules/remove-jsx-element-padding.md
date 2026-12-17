# remove-jsx-element-padding

**Level: opt-in.**
Removes the blank lines between the opening tag of a JSX element and its first child, and between its last child and the closing tag.

```ts
// Before
const page = (
	<main>

		<Header />
		<Content />

	</main>
);

// After
const page = (
	<main>
		<Header />
		<Content />
	</main>
);
```

- A child is an element, a fragment, an expression or a `{/* note */}` comment. A comment at the edge of an element keeps its place.
- A blank line between two children is not padding. The JSX child rules and [`collapse-extra-blank-lines`](collapse-extra-blank-lines.md) own it.
- Only spaces and tabs around LF or CRLF line breaks count as layout.
  An entity such as `&nbsp;` or `&#10;` counts as text, as does a literal nonbreaking space.
- An element with text among its children stays as written, because the whitespace is part of its content,
  and an element that holds only whitespace has no child to pad.
- The blank lines lie inside one unit, so the rule stands outside the [owner order](../../../js/eslint-plugin/docs/Rule-map.md#one-owner-per-gap).
- Like the C# rule, it belongs to no preset.
  Prettier removes the same blank lines, so the rule matters for a project that runs no formatter.

## C# counterpart

[ZA2005 - Remove markup element padding](../../markup/rules/ZA2005-Remove-markup-element-padding.md).
