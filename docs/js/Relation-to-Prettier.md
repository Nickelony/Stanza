# Relation to Prettier

Prettier owns braces, indentation, spaces and line breaks, and the rules never write them.
It keeps a blank line the author wrote between statements, members, the elements of a list, switch cases and JSX children,
so the rules that add a blank line agree with it.
The rules that remove one leave a list that fits on one line for Prettier to join.

Prettier removes the blank line below a `case` label before its first statement and keeps the one between two stacked labels,
so [`keep-stacked-case-labels-together`](rules/keep-stacked-case-labels-together.md) judges only the second.

Prettier removes a blank line between a decorator and what it decorates, the padding of a JSX element and every blank line of a run past the first.
[`keep-decorator-with-declaration`](rules/keep-decorator-with-declaration.md), [`remove-jsx-element-padding`](rules/remove-jsx-element-padding.md)
and [`collapse-extra-blank-lines`](rules/collapse-extra-blank-lines.md) remove the same lines, so they agree with it
and matter for a project that runs no formatter.

[`@ianvs/prettier-plugin-sort-imports`](https://github.com/IanVS/prettier-plugin-sort-imports) writes the blank lines between import groups and removes the others.
With the default `importOrder`, the sorter removes the blank line [`separate-import-groups`](rules/separate-import-groups.md) writes beside a side-effect import.
To keep that line, include a separator in `importOrder`, for example `["<THIRD_PARTY_MODULES>", "", "^[.]"]`.

The sorter keeps `import type` with the value imports of its group unless `importOrder` holds a `<TYPES>` group between two `""` entries.
So the `typeImports` option of that rule is off by default, and it settles with the plugin only beside such a group.

## Who has the last word

Prettier removes every blank line between the declarators of one declaration,
and [`separate-multi-line-declarators`](rules/separate-multi-line-declarators.md) writes one beside a multi-line declarator.
A formatter decides the level of a rule and not whether it exists, so the rule is in the `stanza` preset, and the team picks who wins.

- **Stanza**, the presets: run Prettier, then `eslint --fix`, so the fix comes last.
  Gate the code with `eslint` and not with `prettier --check`, which reports the blank lines Prettier would remove.
- **Prettier**, the `prettier` config: load `stanza.configs.prettier` after the preset, the way `eslint-config-prettier` turns off the core rules.
  It turns the separating rule off and its tight half,
  [`keep-multi-line-declarators-together`](rules/keep-multi-line-declarators-together.md), on, so no run of Prettier undoes a fix.

```js
export default [prettier, stanza.configs.stanza, stanza.configs.prettier];
```

The `prettier` config turns `keep-multi-line-declarators-together` on at every level,
and below `stanza` it removes only blank lines that Prettier removes anyway.
The other rules agree with Prettier under both configs.

The convergence suite fixes a corpus in several rule orders, and the round trip suite checks that Prettier leaves each fixed file as it is
under the `prettier` config, and that the presets write back what Prettier removes.
