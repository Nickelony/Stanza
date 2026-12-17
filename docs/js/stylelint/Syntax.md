# Syntax

The syntax reads the CSS in the templates of a script, so the rules of the config see a `css`, `styled` or `keyframes` template as a stylesheet.
The config sets it as the `customSyntax` of the script files, and `stylelint-config-stanza/syntax` exports it for a config that sets its own.

```js
import syntax from 'stylelint-config-stanza/syntax';

export default { overrides: [{ files: ['**/*.ts'], customSyntax: syntax }] };
```

It wraps [`postcss-styled-syntax`](https://github.com/hudochenkov/postcss-styled-syntax).
The syntax reads each supported template separately at the backticks TypeScript finds.
TypeScript also finds the end of each `${...}`, even inside a CSS string or comment.
In `content: "${label ?? "Email; @support"}";`, the rules leave `@support` alone because it belongs to the script.

Before Stylelint can offer an edit, the syntax checks that writing the template without fixes reproduces the source exactly.
It skips a template that fails this check and still checks its neighbors.
When a standalone interpolation or a declaration value contains another CSS template,
the fix uses its source range so identical text elsewhere stays intact.

## Editor fixes

With `computeEditInfo: true`, Stylelint gives an editor the range and replacement text for a blank-line fix.
The range counts from the start of the script, even for a template inside a `${...}`.
Apply the edit to that range and lint the result again.
Stylelint can offer one fix at a time for the same block.
Run `stylelint --fix` to apply fixes to the whole file.
A template inside a selector can still need an editor fix after that run.

A rule such as `declaration-property-value-allowed-list` sees `${theme.primary}` as written in a declaration value.
A rule that reads the raw CSS can see a temporary name for an expression such as `${getColor(theme)}`.
Avoid matching that raw text.
If a fix bypasses the temporary name and replaces the parsed value of the same property, the syntax keeps the original declaration.

When a rule merges declarations into a shorthand, the syntax checks the spelling and count of each substitution.
The same check applies when a rule such as `property-no-vendor-prefix` renames a property.
For example, it rejects a transition that repeats `${duration}` and a fix that swaps two different calls.

Among these fixes, only a merge into `gap`, `inset`, `margin` or `padding` can reorder substitutions.
It can reorder a run of names such as `${size}`, property reads such as `${theme.space.sm}`
and arrow functions such as `${({ theme }) => theme.space.sm}`.
A getter can therefore run in a different order.
Evaluating the template creates each arrow function without calling it.
The library can call the functions later in a different order, so avoid side effects in them.

The syntax requires the original order throughout the template or editor block
if it contains a standalone interpolation or another kind of property rename.
It also requires that order if the merged block has a possible competing property,
such as `grid-gap` beside `gap` or `margin-block` beside `margin`.
The check includes `all` and escaped property names, even outside the longhands being merged.

The check compares substitutions, so a merge that keeps their order can still change which CSS declaration wins.
For example, Stylelint can merge `row-gap:${y}; grid-gap:1px; column-gap:${x};` into `gap:${y} ${x}; grid-gap:1px;`.

If the check fails, the syntax discards every fix in that template for a whole-file fix or in that block for an editor fix.
`stylelint --fix` can exit with code 0 without reporting the discarded fixes.
Run Stylelint again without `--fix` to see which reports remain.

The syntax cannot tell two calls written as `${next()}` apart.
For example, Stylelint's `declaration-block-no-redundant-longhand-properties` can merge
`column-gap:${next()}px; row-gap:${next()}em;` into `gap:${next()}em ${next()}px;`.
If the calls return different values, the first result goes to the row gap instead of the column gap.

## Which templates count as CSS

The syntax checks the name and import of each tag before the upstream parser reads its template.
It uses the TypeScript compiler to bind names in the script without reading other files.

| Package | Supported imports |
| --- | --- |
| `@emotion/react` or `@emotion/css` | Named `css` and `keyframes`. |
| `@emotion/styled` | Default `styled`. |
| `styled-components` | Default or named `styled` and named `css` and `createGlobalStyle`. |

- Use the names in the table. A renamed import such as `import s from '@emotion/styled'` is skipped.
- The parser reads `styled.div`, `styled(Component)`, their `.attrs(...)` forms and callbacks such as `styled.div(props => ...)`.
- A local declaration or parameter that shadows an import keeps its template text.
  The syntax also skips type-only imports, tags from other packages and tags without an import.
- If TypeScript cannot parse the script, the syntax leaves it as written and reports nothing.

## Standalone interpolations

A `${...}` that stands alone on the whitespace before a node, or at the end of a block, becomes a node of its own.
The upstream parser keeps it in the whitespace of the node below, where a rule reading the blank lines of a block would consume it.

```tsx
/* Before */
import { css } from '@emotion/react';

const error = css`
	&.error {
		${border}
		.label {
			color: red;
		}
		${tail}
	}
`;

/* After */
import { css } from '@emotion/react';

const error = css`
	&.error {
		${border}

		.label {
			color: red;
		}

		${tail}
	}
`;
```

- The node is a declaration with the property `stanza-@{interpolation}`, so the empty-line rules treat it as a sibling.
  A rule or an at-rule below it gets a blank line, and the first node of a block has none above it.
- The `@{` makes the property a Less interpolation, so a rule that judges a known property, a duplicate or a value skips the node.
- `stylelint-order` sorts the properties between two interpolations and never moves one, so each interpolation stays between its neighbors.
  The syntax writes a marker into the whitespace before the node, which the sorter reads as the `${` of the upstream parser, and drops it on output.
- A property that stands out of order across an interpolation is reported and left, since moving it would change what the template says.
- `order/order` and `custom-properties-alphabetical-order` only report in a block that holds a standalone interpolation,
  as they do with the upstream parser.
- A rule that matches every property still sees the node,
  as `declaration-property-value-allowed-list` and `-disallowed-list` do with a catch-all pattern.
  So does one that counts declarations, as `declaration-block-single-line-max-declarations` does.
- No fix edits the JavaScript, because the syntax writes each interpolation from its source.
- A `${...}` at the end of a block is a declaration too, so a rule or an at-rule above it gets a blank line, and one alone in a block has none.
- The blank lines inside a multi-line `${...}` are JavaScript, so no rule counts them as CSS spacing.
- A `${...}` inside a selector, a property or a value stays part of it.
  Stylelint does not judge a rule whose selector holds one, so no blank line is added above `${Button}:hover & { ... }`.
- Keep the opening brace on the selector line in `${Button}:hover { ... }`.
  With the brace on its own line, the parser can lose the selector, so the syntax skips that template.
- An editor fix for a nested template inside a `${...}` uses the range of that template.

## Keyframes

The syntax presents a `keyframes` template to the upstream parser as a `css` template.
It preserves the tag's spelling and any comments before the backtick, even inside an interpolation.

```tsx
/* Before */
import { keyframes } from '@emotion/react';

const spin = keyframes`
	from {
		opacity: 0;
	}
	to {
		opacity: 1;
	}
`;

/* After */
import { keyframes } from '@emotion/react';

const spin = keyframes`
	from {
		opacity: 0;
	}

	to {
		opacity: 1;
	}
`;
```

## Limits

- The syntax checks the blank lines of a template and never the JavaScript around it.
- Object styles, such as `css({ color: 'red' })`, are not CSS text and are not read.
- A `//` comment inside a template is a syntax error, although Emotion accepts it. Stylelint then fixes nothing in that file.
  Write `/* */` instead.
- Vue, Svelte and HTML files are not read.
