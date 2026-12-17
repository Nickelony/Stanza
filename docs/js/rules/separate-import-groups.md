# separate-import-groups

**Level: stanza.**
Adds a blank line between two adjacent imports of different kinds, so a side-effect import stands apart from the value imports.

```ts
// Before
import './polyfills.ts';
import { readFile } from 'node:fs/promises';
import { parse } from './parse.ts';

// After
import './polyfills.ts';

import { readFile } from 'node:fs/promises';
import { parse } from './parse.ts';
```

With the `typeImports` option, a type import stands apart from the value imports too:

```ts
// Before
import type { Order } from './order.ts';
import { parse } from './parse.ts';

// After
import type { Order } from './order.ts';

import { parse } from './parse.ts';
```

- The kinds are the value import, the side-effect import and, with `typeImports`, the type import.
  A side-effect import binds nothing, as in `import './polyfills.ts'`.
- Two imports of one kind stay as written, and the rule removes no blank line.
- `import { type Id } from 'x'` and `import x = require('x')` are value imports.
  A re-export, such as `export { a } from 'x'`, is no import, so the rule leaves its gaps alone.
- A group of one import gets a blank line between it and each neighbor of another kind, as a longer group does.
- A comment directly above an import moves with it, so the blank line goes above the comment.
- The rule judges the imports of a file and of a `declare module` block, and only the gap between two imports.
  [`separate-import-section`](separate-import-section.md) owns the gap between the last leading import and the first statement.
- With `@ianvs/prettier-plugin-sort-imports`, [set a separator](../Relation-to-Prettier.md) in `importOrder`
  so the sorter keeps the blank line beside a side-effect import.
- The plugin keeps a type import with the value imports of its group unless `importOrder` holds a `<TYPES>` group between two `""` entries.
  Without that group it removes the blank line the option writes, so the two never settle.
- Set `typeImports` only when `importOrder` separates the types, or when no import sorter runs.

## Options

| Option | Default | Effect |
| --- | --- | --- |
| `typeImports` | `false` | Also separates `import type` declarations from the value imports beside them. |

## C# counterpart

[ZA0020 - Separate the import groups](../../csharp/rules/ZA0020-Separate-the-import-groups.md).

## Python counterpart

[ZA3020 - separate-import-groups](../../python/rules/ZA3020-separate-import-groups.md).

## Rust counterpart

[`separate-import-groups`](../../rust/rules/separate-import-groups.md).
