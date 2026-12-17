# Stylelint config Stanza

*Where code becomes poetry.*

A Stylelint config that lays out the blank lines of CSS, SCSS and the CSS-in-JS of Emotion,
the sibling of [JS Stanza](https://github.com/Nickelony/Stanza/blob/main/js/eslint-plugin/README.md).
It sets core rules of Stylelint and ships the syntax that lets them read an Emotion template, and it adds no rule of its own.
A fix inserts or removes whitespace between two neighboring nodes and never reorders code.

The package is not published yet.

## Install

On Node.js 20, use 20.19.0 or later with `stylelint@17` as shown below.
Stylelint 18 needs a newer Node.js release.

Until the first release, pack the config at the root of a checkout of the repository, then install the tarball in your project:

```text
npm pack ./js/stylelint-config --pack-destination <directory>
npm install --save-dev stylelint@17 <directory>/stylelint-config-stanza-<version>.tgz
```

After the first release, install it from the registry:

```text
npm install --save-dev stylelint@17 stylelint-config-stanza
```

Extend the config in an ES module with Stylelint 17 or 18.

```js
// stylelint.config.mjs
export default { extends: ['stylelint-config-stanza'] };
```

Run `stylelint --fix "src/**/*.{css,scss,ts,tsx}"` to apply the fixes.
A fix writes the same text on every run, and a second run changes nothing.

The config reads a `.js`, `.jsx`, `.mjs`, `.cjs`, `.ts`, `.tsx`, `.mts` or `.cts` file as a script with CSS in its templates,
and a `.scss` file as SCSS through `postcss-scss`. It lints any other file as Stylelint reads it, so a `.css` file is CSS.

## What it does

The fixes separate a multi-line rule, an at-rule block and the declaration that follows a block from their neighbors,
and they remove the blank line that opens a block, except above a single-line rule.
Here is a CSS-in-JS template as Prettier leaves it, and as the fix writes it:

```tsx
/* Before */
import styled from '@emotion/styled';

const Card = styled.div`
	color: red;
	&:hover {
		color: blue;
	}
	${truncate}
	@media (min-width: 600px) {
		padding: 8px;
	}
	margin: 0;
`;

/* After */
import styled from '@emotion/styled';

const Card = styled.div`
	color: red;

	&:hover {
		color: blue;
	}

	${truncate}

	@media (min-width: 600px) {
		padding: 8px;
	}

	margin: 0;
`;
```

A plain stylesheet gets the same fixes:

```css
/* Before */
.card {

	color: red;
	.title {
		font-weight: bold;
	}
}

/* After */
.card {
	color: red;

	.title {
		font-weight: bold;
	}
}
```

## Rules

The config sets these Stylelint rules, and each page owns its option set:

| Rule | What it does |
| --- | --- |
| [`rule-empty-line-before`](https://github.com/Nickelony/Stanza/blob/main/docs/js/stylelint/rules/rule-empty-line-before.md) | Separates a multi-line rule from the node above it. |
| [`at-rule-empty-line-before`](https://github.com/Nickelony/Stanza/blob/main/docs/js/stylelint/rules/at-rule-empty-line-before.md) | Separates an at-rule from the node above it, and keeps blockless at-rules compact. |
| [`declaration-empty-line-before`](https://github.com/Nickelony/Stanza/blob/main/docs/js/stylelint/rules/declaration-empty-line-before.md) | Separates a declaration from the block above it, and keeps the groups of declarations as written. |

Extending the config enables its rules at every JS Stanza level, including `none`.
A rule of your own config replaces the entry of the same name, and `null` turns a rule off.
The JS page of the [rule configurator](https://nickelony.github.io/Stanza/js/) writes a `stylelint.config.mjs` that extends this config and turns off the rules you turn off.

## CSS in scripts

The [syntax](https://github.com/Nickelony/Stanza/blob/main/docs/js/stylelint/Syntax.md#which-templates-count-as-css)
checks imports from Emotion and styled-components before it reads a template.
A local `css` function or a parameter named `styled` keeps its raw template text.
Use the documented import names because the syntax skips renamed tags.

A standalone `${...}` such as `${truncate}` above counts as a sibling of the surrounding rules.
The fix keeps its JavaScript intact and formats any CSS template inside it.
Keep this config's `customSyntax` for script files so those fixes apply.

## Relation to other tools

**JS Stanza.**
[`eslint-plugin-stanza`](https://github.com/Nickelony/Stanza/blob/main/js/eslint-plugin/README.md) lays out the blank lines between the statements and members of the script.
This config lays out the blank lines inside its CSS templates and stylesheets.
Both follow the same principle, and neither touches the other's text.

**Prettier.**
Prettier formats the CSS in a `css` or `styled` template and in a stylesheet, keeps a blank line the author wrote, and adds none.
So the fixes of this config stand, and Prettier leaves the fixed file as it is.
Prettier does not format a `keyframes` template or a template under a renamed tag, which is why the indentation there is hand-kept.

**Stylelint.**
The rules are core rules of Stylelint, and no other formatting rule is needed beside them.
`stylelint-config-standard` sets the same rules with stricter options:
it removes the blank line between two declarations and between two blockless at-rules of one name.
Extend this config after it to keep the groups that you wrote.

`declaration-block-no-redundant-longhand-properties`, which this config does not turn on, can delete a declaration that has an effect.
In `padding: 8px; padding-block: 0; padding-top: 8px;`, its fix removes the last declaration, so the top padding becomes `0`.
A `${mixin}` between the two can hide such an override too. Keep the warning without the fix:

```js
export default {
	extends: ['stylelint-config-stanza'],
	rules: { 'declaration-block-no-redundant-longhand-properties': [true, { disableFix: true }] },
};
```

## Dependencies

- `stylelint` is a peer dependency, because the config is a set of its rules and the project owns the version that runs them.
- `postcss` is a peer dependency, because the syntax builds nodes that Stylelint's own copy of PostCSS must accept.
- `postcss-styled-syntax` parses the templates that the syntax selects.
- `postcss-scss` is the parser of a `.scss` file, so a `//` comment and a `$variable` read as SCSS.
- `typescript` binds the names of a script, so the syntax can skip a tag that shadows an import.
  `postcss-styled-syntax` depends on it already, so it adds no second copy.

## Development

Use the Node.js version in [`js/.node-version`](https://github.com/Nickelony/Stanza/blob/main/js/.node-version).
Run the gate from the repository root.

```text
pwsh -File ./verify.ps1 -Only stylelint
```

The gate installs and builds JS Stanza before installing this package's dependencies and running its checks.
The package's ESLint config imports the built plugin for `npm run lint`, `npm run format` and `npm run format:check`.
