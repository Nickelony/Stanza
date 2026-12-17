# separate-file-header

**Level: recommended.**
Adds a blank line below the comments that open a file, above its first import or statement.

```ts
// Before
// Copyright (c) Acme.
import { load } from './load';

// After
// Copyright (c) Acme.

import { load } from './load';
```

```ts
// Before
/** @license MIT */
export function run() {}

// After
/** @license MIT */

export function run() {}
```

- The header is the first run of comments above the first statement, which a blank line ends.
  A run with a blank line below it already has its separation, and a comment that the blank line sets apart keeps leading the statement below it.
- Plain comments are a header above an `import`, a re-export or a directive of the prologue.
  Above any other statement they may describe it, so a comment such as `// Entry point.` above `run();` stays with it.
- A comment that starts with `!` names the file,
  and so does a directive for the whole file, such as `// @ts-nocheck` or `/* eslint-disable no-console */`.
  Such a comment is a header above any statement.
- TypeScript reads `@ts-check` and `@ts-nocheck` from a `//` or `///` comment only, and ESLint reads its directives from a block comment only.
- A comment with a file-level tag, such as `@license`, `@file` or `@module`, at the start of one of its lines names the file too.
- [`keep-jsdoc-block-with-declaration`](keep-jsdoc-block-with-declaration.md) lists the tags and reads them alike,
  so a JSDoc block is a header to both rules or to neither.
- Above a statement that is no import, re-export or directive, the header ends at the last of those comments.
  A comment below it stays with the statement.
- A JSDoc block directly above a declaration belongs to it,
  and so does a tool directive for the next line, such as `// eslint-disable-next-line` or `// @ts-expect-error`.
  The blank line goes above them, or the rule leaves the file alone when nothing else heads it.
- The header ends above the first comment of the run that opens a paired [suppression block](separate-suppression-blocks.md),
  because the block keeps that comment and the comments below it, whether or not a blank line stands below it.
- The blank line of such a header goes directly below it, above any comment that leads the opening comment,
  whether or not a blank line stands below the opening comment.
- A run that holds a paired `// #region` or `// #endregion` marker is no header, so the rule leaves its gap as written,
  as [`ZA0022`](../../csharp/rules/ZA0022-Separate-the-file-header.md) leaves a gap that holds a `#region`.
  The comments lead the statement below, and [`separate-region-markers`](separate-region-markers.md) judges the lines beside the marker.
- A marker below the opening comment of a suppression block counts for nothing here, because the block keeps it.
- While [`remove-empty-regions`](remove-empty-regions.md) is on, the run is read as if the empty regions it removes were gone.
- The shebang and the directive prologue stay with [`separate-directives`](separate-directives.md), which owns the blank line below each of them.
  A header below the shebang gets a blank line above it from that rule.
- The [Google TypeScript Style Guide](https://google.github.io/styleguide/tsguide.html#source-file-structure) separates the copyright and file-level JSDoc from the next section.
  [Prettier](https://prettier.io/docs/rationale#empty-lines) keeps the blank line without inserting one.
- A file that holds only comments has nothing to separate.

## C# counterpart

[ZA0022 - Separate the file header](../../csharp/rules/ZA0022-Separate-the-file-header.md),
the plain comments that open a C# file.

## Python counterpart

[ZA3022 - separate-file-header](../../python/rules/ZA3022-separate-file-header.md), which also separates the shebang, the encoding line and the module docstring.

## Rust counterpart

[`separate-file-header`](../../rust/rules/separate-file-header.md).

## Lua counterpart

[`separate-file-header`](../../lua/rules/separate-file-header.md).
