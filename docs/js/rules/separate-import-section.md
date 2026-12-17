# separate-import-section

**Level: recommended.**
Adds a blank line between the imports that open a file and the first statement below them.

```ts
// Before
import { readFile } from 'node:fs/promises';
import { parse } from './parse.ts';
export const config = parse(await readFile('a.json', 'utf8'));

// After
import { readFile } from 'node:fs/promises';
import { parse } from './parse.ts';

export const config = parse(await readFile('a.json', 'utf8'));
```

- The [Google TypeScript Style Guide](https://google.github.io/styleguide/tsguide.html#source-file-structure) separates imports from the implementation.
  [Prettier](https://prettier.io/docs/rationale#empty-lines) keeps the blank line without inserting one.
- The section is the `import` statements and `import x = require()` statements at the top, after the shebang, the file header and the directives.
- The rule fires whether or not a neighbor spans several lines.
- The gaps between two imports of different kinds belong to [`separate-import-groups`](separate-import-groups.md).
  The groups by origin belong to the sort rule of the team,
  such as `@ianvs/prettier-plugin-sort-imports` or `import-x/order` with `newlines-between`.
- A `declare module` block has an import section of its own.

## C# counterpart

[ZA0019 - Separate the import section](../../csharp/rules/ZA0019-Separate-the-import-section.md).

## Rust counterpart

[`separate-import-section`](../../rust/rules/separate-import-section.md).

## Lua counterpart

[`separate-import-section`](../../lua/rules/separate-import-section.md).
