# JS Stanza

*Where code becomes poetry.*

ESLint rules that lay out the blank lines of JavaScript and TypeScript code,
the sibling of the [Stanza C# analyzers](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Analyzers/README.md).
The [terms page](https://github.com/Nickelony/Stanza/blob/main/docs/Terms.md) defines a stanza, a gap and a unit, the words the rules use.

Prettier keeps at most one blank line between statements and never adds one.
The gap rules add or remove whitespace between neighboring units. No rule reorders code.
Region rules can also [remove empty regions](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/remove-empty-regions.md)
or [name closing markers](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/name-closing-region-marker.md).

The package is not published yet.

## Install

To build from source, use the Node.js version in [`js/.node-version`](https://github.com/Nickelony/Stanza/blob/main/js/.node-version).
Run these commands at the root of the checkout:

```text
npm --prefix js/eslint-plugin ci
npm --prefix js/eslint-plugin run build
npm pack ./js/eslint-plugin --pack-destination <directory>
```

Use Node.js 24 for the TypeScript setup below.
On Node.js 20, use 20.19.0 or later and replace `eslint@10` with `eslint@9` in the install commands.

Install the tarball in your project:

```text
npm install --save-dev eslint@10 eslint-config-prettier typescript-eslint@8 typescript@6 <directory>/eslint-plugin-stanza-<version>.tgz
```

After the first release, install it from the registry:

```text
npm install --save-dev eslint@10 eslint-config-prettier typescript-eslint@8 typescript@6 eslint-plugin-stanza
```

The built plugin needs ESLint 9 or 10, a flat config and a Node.js version that ESLint supports.
Its minimum is Node.js 20.9.0 with ESLint 9. The compatibility test at that minimum uses an older TypeScript parser.

In `eslint.config.mjs`, load a preset after `eslint-config-prettier`, so the plugin and Prettier agree on whitespace:

```js
import prettier from 'eslint-config-prettier';
import stanza from 'eslint-plugin-stanza';
import tseslint from 'typescript-eslint';

export default [
	{ files: ['**/*.{ts,tsx,mts,cts,jsx}'], languageOptions: { parser: tseslint.parser } },
	prettier,
	stanza.configs.recommended,
];
```

Run `eslint --fix` to apply the fixes. A fix writes the same text in every order and a second run changes nothing.

The presets give Stanza the last word, though only `stanza` holds a rule Prettier undoes.
Run Prettier, then `eslint --fix`, and gate the code with `eslint` instead of `prettier --check`,
because [`separate-multi-line-declarators`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-multi-line-declarators.md) writes a blank line that Prettier removes.
To give Prettier the last word, load `stanza.configs.prettier` after the preset, as
[Relation to Prettier](https://github.com/Nickelony/Stanza/blob/main/docs/js/Relation-to-Prettier.md#who-has-the-last-word) says.

Save this example as `order.js`.

```js
/** A shop order. */

export class Order {}
```

Run `npx eslint --fix order.js`.
The Recommended preset
[keeps the JSDoc block with the class](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-jsdoc-block-with-declaration.md).

```js
/** A shop order. */
export class Order {}
```

## Presets

| Preset | Rules |
| --- | --- |
| `none` | Registers the plugin and enables no rule. |
| `minimal` | Removes extra blank lines, gaps between single-line declarators or stacked case labels, and gaps between a JSDoc block or decorator and its declaration. |
| `recommended` | Minimal, plus a blank line after the file header and after imports, following the Google style guides. |
| `stanza` | Recommended, plus the shebang, directives, region markers, closing region marker names, empty regions and suppression blocks. Stanza groups runs, members, tests, documented siblings and commented siblings. It lays out two-unit bodies, multi-line constructs, single-line switch cases, multi-line switch cases, single-line list elements, multi-line list elements, multi-line declarators and JSX children. It adds import group, await, yield, assignment, guard, base call, jump and modifier rules, and rules that gather loose runs. |

An opt-in rule belongs to no preset in this table, so an entry of your own enables it.
`stanza.configs.prettier` also enables one, [`keep-multi-line-declarators-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-multi-line-declarators-together.md).

```js
export default [prettier, stanza.configs.stanza, { rules: { 'stanza/keep-statement-runs-together': 'error' } }];
```

## Rules

Each rule owns its gaps: when several rules ask for one blank line, the first enabled rule in the [owner order](https://github.com/Nickelony/Stanza/blob/main/js/eslint-plugin/docs/Rule-map.md#one-owner-per-gap) reports it.
The [rule map](https://github.com/Nickelony/Stanza/blob/main/js/eslint-plugin/docs/Rule-map.md) says which C# rules JS Stanza leaves to Prettier and ESLint, and the [quirks](https://github.com/Nickelony/Stanza/blob/main/js/eslint-plugin/docs/Quirks.md) list the syntax the rules take care with.
The [settings](https://github.com/Nickelony/Stanza/blob/main/docs/js/Settings.md) page lists the `settings.stanza` keys that several rules read,
and [Relation to Prettier](https://github.com/Nickelony/Stanza/blob/main/docs/js/Relation-to-Prettier.md) says how the rules agree with it.

### Layout

#### Blank lines

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`separate-multi-line-constructs`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-multi-line-constructs.md) | stanza | Separates a unit that spans several lines from its neighbors. | `ZA0001` |
| [`separate-guard-clauses`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-guard-clauses.md) | stanza | Separates the guard clauses that open a block. | `ZA0012` |
| [`separate-checked-stanzas`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-checked-stanzas.md) | opt-in | Separates a guard chain and the bindings it checks from neighboring statements. | `ZA0023` |
| [`separate-jump-statements`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-jump-statements.md) | stanza | Separates a `return`, `throw`, `break` or `continue` from a stanza above it. | `ZA0013` |
| [`separate-base-call`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-base-call.md) | stanza | Separates a `super` call that opens or closes a constructor or method body. | `ZA0014` |
| [`separate-commented-siblings`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-commented-siblings.md) | stanza | Separates a plain comment that leads a single-line unit. | `ZA0016` |
| [`separate-documented-siblings`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-documented-siblings.md) | stanza | Separates a JSDoc block that leads a single-line unit. | `ZA0015` |
| [`separate-narrowing-assertion-stanzas`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-narrowing-assertion-stanzas.md) | opt-in | Separates a chain of narrowing assertions and the bindings it checks from the statement above. | `ZA0024` |
| [`separate-test-blocks`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-test-blocks.md) | stanza | Separates the `describe`, `it` and hook calls. | none |
| [`collapse-extra-blank-lines`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/collapse-extra-blank-lines.md) | minimal | Removes the blank lines of a run past the first. | `ZA0051`, `ZA2006` |

#### Runs

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`separate-declaration-runs`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-declaration-runs.md) | stanza | Separates a run of declarations of one kind. | `ZA0002`, `ZA0003` |
| [`separate-invocation-runs`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-invocation-runs.md) | stanza | Separates a run of calls of one helper. | `ZA0004`, `ZA0008` |
| [`separate-assertion-runs`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-assertion-runs.md) | stanza | Separates a run of assertions. | `ZA0005` |
| [`separate-await-runs`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-await-runs.md) | stanza | Separates a run of await statements. | `ZA0006` |
| [`separate-yield-runs`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-yield-runs.md) | stanza | Separates a run of yield statements. | `ZA0007` |
| [`separate-assignment-runs`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-assignment-runs.md) | stanza | Separates a run of assignments. | `ZA0009` |
| [`separate-receiver-groups`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-receiver-groups.md) | opt-in | Separates neighboring groups of ordinary operations on selected receivers. | `ZA0010` |
| [`separate-member-groups`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-member-groups.md) | stanza | Separates a run of members of one kind. | `ZA0017` |
| [`separate-modifier-groups`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-modifier-groups.md) | stanza | Separates a run of members that share their access, `static` and `readonly` modifiers. | `ZA0018` |

#### Imports and headers

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`separate-import-section`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-import-section.md) | recommended | Separates the leading imports from the first statement. | `ZA0019` |
| [`separate-import-groups`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-import-groups.md) | stanza | Separates adjacent imports of different kinds. | `ZA0020` |
| [`separate-directives`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-directives.md) | stanza | Separates the shebang and the directive prologue from the code. | `ZA0021` |
| [`separate-file-header`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-file-header.md) | recommended | Separates the comments that open a file from the first import or statement. | `ZA0022` |

#### Keepers

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`gather-loose-statements`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/gather-loose-statements.md) | stanza | Removes the blank lines of a run of single-line statements that is longer than a limit. | `ZA0052` |
| [`gather-loose-members`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/gather-loose-members.md) | stanza | Removes the blank lines of a run of single-line members that is longer than a limit. | `ZA0053` |
| [`keep-two-units-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-two-units-together.md) | stanza | Removes the blank line between the only two single-line units of a container. | `ZA0054` |
| [`keep-statement-runs-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-statement-runs-together.md) | opt-in | Removes the blank lines inside a run of statements that the run rules read as one. | `ZA0055` |
| [`keep-member-runs-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-member-runs-together.md) | opt-in | Removes the blank lines inside a run of members that the member rules read as one. | `ZA0056` |
| [`keep-guard-clauses-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-guard-clauses-together.md) | opt-in | Removes the blank line between two neighboring guard clauses. | `ZA0057` |
| [`keep-guard-with-binding`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-guard-with-binding.md) | opt-in | Removes the blank line between a binding and the guard clause below it that tests it. | `ZA0058` |
| [`keep-jump-with-binding`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-jump-with-binding.md) | opt-in | Removes the blank line between a lone binding and the `return` or `throw` below it that uses it. | `ZA0059` |
| [`keep-assertion-with-binding`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-assertion-with-binding.md) | opt-in | Removes the blank line between a binding and the assertion below it that narrows it. | `ZA0060` |
| [`keep-dependent-bindings-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-dependent-bindings-together.md) | opt-in | Removes eligible blank lines inside an adjacent dependent binding chain. | `ZA0061` |
| [`keep-initialization-with-calls`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-initialization-with-calls.md) | opt-in | Removes the blank line between an initialization that opens a stanza and its first call or call chain on that name. | `ZA0062` |
| [`keep-accumulator-with-loop`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-accumulator-with-loop.md) | opt-in | Removes the blank lines between the statements that seed names and the loop below them that builds those names. | `ZA0063` |
| [`keep-receiver-groups-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-receiver-groups-together.md) | opt-in | Removes eligible blank lines inside a selected receiver group. | `ZA0064` |
| [`keep-backing-field-with-property`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-backing-field-with-property.md) | opt-in | Removes blank lines between a private field and the accessors that alone use it. | `ZA0065` |

#### List elements

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`separate-multi-line-switch-cases`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-multi-line-switch-cases.md) | stanza | Separates a case of a `switch` statement that spans several lines. | `ZA0111` |
| [`keep-multi-line-switch-cases-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-multi-line-switch-cases-together.md) | opt-in | Removes the blank line between two cases of a `switch` statement when either spans several lines. | `ZA0112` |
| [`keep-single-line-switch-cases-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-single-line-switch-cases-together.md) | stanza | Removes the blank line between two single-line cases of a `switch` statement. | `ZA0113` |
| [`separate-multi-line-object-members`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-multi-line-object-members.md) | stanza | Separates a multi-line object member from its neighbors. | `ZA0131` |
| [`keep-single-line-object-members-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-single-line-object-members-together.md) | stanza | Removes the blank line between two single-line object members. | `ZA0133` |
| [`separate-multi-line-array-elements`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-multi-line-array-elements.md) | stanza | Separates a multi-line array element from its neighbors. | `ZA0141` |
| [`keep-single-line-array-elements-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-single-line-array-elements-together.md) | stanza | Removes the blank line between two single-line array elements. | `ZA0143` |
| [`separate-multi-line-enum-members`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-multi-line-enum-members.md) | stanza | Separates a multi-line enum member from its neighbors. | none |
| [`keep-single-line-enum-members-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-single-line-enum-members-together.md) | stanza | Removes the blank line between two single-line enum members. | none |
| [`separate-multi-line-arguments`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-multi-line-arguments.md) | stanza | Separates a multi-line argument from its neighbors. | `ZA0151` |
| [`keep-single-line-arguments-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-single-line-arguments-together.md) | stanza | Removes the blank line between two single-line arguments. | `ZA0153` |
| [`separate-multi-line-parameters`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-multi-line-parameters.md) | stanza | Separates a multi-line parameter from its neighbors. | `ZA0161` |
| [`keep-single-line-parameters-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-single-line-parameters-together.md) | stanza | Removes the blank line between two single-line parameters. | `ZA0163` |
| [`separate-multi-line-declarators`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-multi-line-declarators.md) | stanza | Separates a multi-line declarator of a declaration from its neighbors. | `ZA0171` |
| [`keep-multi-line-declarators-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-multi-line-declarators-together.md) | opt-in | Removes the blank line between two declarators of one declaration when either spans several lines. | `ZA0172` |
| [`keep-single-line-declarators-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-single-line-declarators-together.md) | minimal | Removes the blank line between two single-line declarators of one declaration. | `ZA0173` |

#### Clauses and blocks

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`keep-stacked-case-labels-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-stacked-case-labels-together.md) | minimal | Removes the blank line between two stacked case labels of a `switch` statement. | `ZA0204` |

#### Directives

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`separate-region-markers`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-region-markers.md) | stanza | Separates a `// #region` or `// #endregion` comment from the code beside it. | `ZA0401` |
| [`separate-suppression-blocks`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-suppression-blocks.md) | stanza | Separates an `/* eslint-disable */` and `/* eslint-enable */` block from the code beside it. | `ZA0403` |
| [`remove-suppression-block-padding`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/remove-suppression-block-padding.md) | stanza | Removes the blank lines inside a tight suppression block. | `ZA0404` |
| [`name-closing-region-marker`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/name-closing-region-marker.md) | stanza | Copies the name of a `// #region` comment to its `// #endregion` comment. | `ZA0405` |
| [`remove-empty-regions`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/remove-empty-regions.md) | stanza | Removes a region that holds nothing, with its two markers. | `ZA0407` |

#### Attributes and decorators

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`keep-decorator-with-declaration`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-decorator-with-declaration.md) | minimal | Removes the blank lines between a decorator and what it decorates. | `ZA0701` |

#### Documentation comments and docstrings

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`keep-jsdoc-block-with-declaration`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-jsdoc-block-with-declaration.md) | minimal | Removes the blank lines between a JSDoc block and the declaration it documents. | `ZA0905` |

#### Markup rules

| Rule | Level | What it does | C# rule |
| --- | --- | --- | --- |
| [`separate-multi-line-jsx-children`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-multi-line-jsx-children.md) | stanza | Separates a multi-line child of a JSX element from its siblings. | `ZA2001` |
| [`keep-multi-line-jsx-children-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-multi-line-jsx-children-together.md) | opt-in | Removes the blank line between two children of a JSX element when either spans several lines. | `ZA2002` |
| [`keep-single-line-jsx-children-together`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/keep-single-line-jsx-children-together.md) | stanza | Removes the blank line between two single-line children of a JSX element. | `ZA2003` |
| [`separate-commented-jsx-children`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/separate-commented-jsx-children.md) | stanza | Separates a comment that leads a single-line child of a JSX element. | `ZA2004` |
| [`remove-jsx-element-padding`](https://github.com/Nickelony/Stanza/blob/main/docs/js/rules/remove-jsx-element-padding.md) | opt-in | Removes the blank lines between the tags of a JSX element and its first and last child. | `ZA2005` |

## CSS in templates

The rules read the CSS in a template literal as text and never change it.
[`stylelint-config-stanza`](https://github.com/Nickelony/Stanza/blob/main/js/stylelint-config/README.md) is a sibling package in `js/stylelint-config/`
that lays out the blank lines of the CSS in an Emotion template and in a stylesheet, with Stylelint.
Linting that package requires a [build of the ESLint plugin](#install). The package is not published yet.

## Development

```text
pwsh -File ../../verify.ps1 -Only js
```

Node.js runs the TypeScript tests by stripping types.
The `devEngines` field of `package.json` names the Node.js versions that run them,
and npm 10.9 or later stops in this directory on a Node.js outside that range.
The built plugin needs only the Node.js of the [install](#install) section.

`npm run lint` lints the plugin's own source with the `stanza` preset and the opt-in rules that keep a run together, so it needs the build first.
It leaves the statement rule off for the tests, which set their arrange, act and assert steps apart with blank lines.

`npm run build` writes `dist/metadata.json` for the [configurator](https://github.com/Nickelony/Stanza/blob/main/site/README.md).
It takes the rules and presets from the built plugin and the shared settings from the table that reads `settings.stanza`.
Rebuild before running `npm test` so the metadata test can compare that file with the source.
