# collapse-extra-blank-lines

**Level: minimal.**
Removes the blank lines of a run past the first, wherever the run stands.

```ts
// Before
const total = sum(prices);



const count = prices.length;

// After
const total = sum(prices);

const count = prices.length;
```

- The rule reads every run of blank lines between two tokens or comments:
  between statements, members and the elements of a list, around comments, and at the start and the end of a file.
- The rule counts lines ending in LF or CRLF. A final line without a line break does not count.
- Outside JSX text, a blank line is empty or contains only spaces, tabs, form feeds, vertical tabs,
  nonbreaking spaces or U+FEFF. An em space (U+2003) breaks the run.
- In JSX text, only lines of spaces or tabs and empty lines count as blank. A nonbreaking space is content.
- A comment ends a run, so the blank lines on each side of it are two runs and each keeps one line.
- A template literal, a string, a JSX attribute value and a comment stay as written, because their blank lines are text, not layout.
- The fix removes the first lines of a run and keeps the last one, so the kept line stays beside the code below.
  It leaves the line endings of the file as they are.
- The rule never removes the last blank line of a run, so no rule that asks for a blank line can write it back.
- A rule that removes every blank line of a gap, such as [`keep-single-line-array-elements-together`](keep-single-line-array-elements-together.md),
  removes the whole run in its own fix where it is on.
  This rule leaves that run to it, so the gap gets one report, unless a directive silences that rule there.
- The same holds for the blank lines that `keep-jsdoc-block-with-declaration`, `keep-decorator-with-declaration`,
  `remove-jsx-element-padding` and `remove-suppression-block-padding` remove, unless a directive silences that rule there.
  It holds as well for an empty region that `remove-empty-regions` removes, with the blank lines beside it.
- A `stanza/collapse-extra-blank-lines` disable directive at a run that another rule removes silences nothing,
  so `reportUnusedDisableDirectives` names it as unused.
- The rule stands outside the [owner order](../../../js/eslint-plugin/docs/Rule-map.md#one-owner-per-gap), because no rule asks for a second blank line.
- In the example above, Prettier and ESLint `no-multiple-empty-lines` with `max: 1`
  also leave one blank line between the declarations.

## C# counterpart

[ZA0051 - Collapse extra blank lines](../../csharp/rules/ZA0051-Collapse-extra-blank-lines.md)
and [ZA2006 - Collapse extra blank lines between markup elements](../../markup/rules/ZA2006-Collapse-extra-blank-lines-between-markup-elements.md),
which this one rule covers at a cap of one line.

## Python counterpart

[ZA3051 - collapse-extra-blank-lines](../../python/rules/ZA3051-collapse-extra-blank-lines.md).

## Rust counterpart

[`collapse-extra-blank-lines`](../../rust/rules/collapse-extra-blank-lines.md).

## Lua counterpart

[`collapse-extra-blank-lines`](../../lua/rules/collapse-extra-blank-lines.md).
