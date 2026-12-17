# separate-directives

**Level: stanza.**
Adds a blank line below the shebang and the directive prologue of a file or function.

```ts
// Before
#!/usr/bin/env node
'use strict';
run();

// After
#!/usr/bin/env node

'use strict';

run();
```

- A directive is a string statement at the top, such as `'use strict'` or `'use client'`, and the statements of the prologue stay together.
- A function body has a prologue of its own.
- A comment directly above the first statement moves with it, so the blank line goes above the comment.
- A string statement below other code is not a directive and is left alone.
- The comments that open the file belong to [`separate-file-header`](separate-file-header.md), which owns the blank line below them.

## C# counterpart

[ZA0021 - Separate the file-scoped namespace](../../csharp/rules/ZA0021-Separate-the-file-scoped-namespace.md),
the file-scoped namespace that opens a C# file.
