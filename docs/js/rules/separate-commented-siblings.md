# separate-commented-siblings

**Level: stanza.**
Adds a blank line above a plain comment that leads a single-line statement or member, so a comment introduces a group.

```ts
// Before
open();
// Reads the file.
read();

// After
open();

// Reads the file.
read();
```

- The rule asks for the gap only when both neighbors are single-line, because [`separate-multi-line-constructs`](separate-multi-line-constructs.md) owns the others.
- A comment separated from the unit below by a blank line is not leading it.
- A comment that trails the unit above stays with it.
- The gap below the file header is left to [`separate-file-header`](separate-file-header.md),
  so a comment that leads a suppression block below the header takes no blank line from this rule.
- A tool directive does not lead a group:
  `// @ts-expect-error`, `// @ts-ignore`, `/** @ts-ignore */`, `// eslint-disable-next-line`, `/* istanbul ignore next */`, `// prettier-ignore`
  and similar comments annotate the line below and stay adjacent.
- A paired `// #region` or `// #endregion` marker leads nothing while [`separate-region-markers`](separate-region-markers.md) is on,
  and neither does a marker of an empty region that [`remove-empty-regions`](remove-empty-regions.md) removes.
  Otherwise a marker is a comment like any other.
- While [`separate-suppression-blocks`](separate-suppression-blocks.md) or [`remove-suppression-block-padding`](remove-suppression-block-padding.md) is on,
  a comment below the closing comment of a suppression block leads its own group, so the blank line goes below the closing comment.
- A JSDoc block does not count: [`separate-documented-siblings`](separate-documented-siblings.md) separates it at a lower level,
  and so it does a run of comments that holds one.

## C# counterpart

[ZA0016 - Separate a commented sibling](../../csharp/rules/ZA0016-Separate-a-commented-sibling.md).

## Rust counterpart

[`separate-commented-siblings`](../../rust/rules/separate-commented-siblings.md).

## Lua counterpart

[`separate-commented-siblings`](../../lua/rules/separate-commented-siblings.md).
