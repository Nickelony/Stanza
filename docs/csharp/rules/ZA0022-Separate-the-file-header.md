# ZA0022 - Separate the file header

**Suggestion, off by default.**
Adds a blank line below the plain comments that open a file,
when an `extern alias`, a `using`, a namespace or an `[assembly:]` or `[module:]` attribute follows them,
so the header describes the file and not the first directive below it.

```csharp
// Before
// Copyright (c) Acme.
// Licensed under the MIT license.
using System;

namespace App;

class Widget { }

// After
// Copyright (c) Acme.
// Licensed under the MIT license.

using System;

namespace App;

class Widget { }
```

With `file_header_template = Copyright (c) Acme.\nLicensed under the MIT license.` in `.editorconfig`:

```csharp
// Before - with a template
// Copyright (c) Acme.
// Licensed under the MIT license.
using System;

// After - with a template
// Copyright (c) Acme.
// Licensed under the MIT license.

using System;

// Unchanged - with a template
// TODO: remove the import.
using System;
```

```csharp
// Unchanged - a comment above a type
// The widget of the dialog.
class Widget { }

// Unchanged - a documentation comment
/// <summary>The widget of the dialog.</summary>
class Widget { }

// Unchanged - a header with its blank line
// Copyright (c) Acme.

using System;
```

- The header is what IDE0073 reads: a run of `//` lines, or one leading `/* */` block.
  A block after the lines or a line after the block is no part of the header and leads the directive below it.
- A blank line ends a run of `//` lines, but a line of only whitespace does not.
- A header with a blank line below it is left alone, and a comment that the blank line sets apart keeps leading the directive below it.
- A directive above the comments, such as `#nullable enable`, `#pragma` or `#if`, is skipped, and the header below it is still found.
- Disabled text or skipped code above the comments stops the search, so no header is found, as IDE0073 reports it missing.
- A `///` documentation comment belongs to its declaration, so it is never part of the header.
- A comment directly above a type or a statement, with nothing else before it in the file, is no header, because it may describe that type.
  The rule reports a comment only above an `extern alias`, a `using`, a namespace or an `[assembly:]` or `[module:]` attribute.
- With `file_header_template` set in `.editorconfig`, the header is that text exactly, as IDE0073 compares it.
  The header has as many lines as the template, and each line is read without the whitespace around it.
- A line comment is read without its `//`.
  A block is the text between `/*` and the last `*/`, trimmed as a whole, then each line loses its leading spaces and stars.
- The `\n` and `\r` written in the template stand for a line feed and a carriage return, and only a line feed or a CRLF pair then breaks a line.
  A lone carriage return is text, and `{fileName}`, the name of the file, is replaced after that.
- The value `unset` and an empty value mean no template, so any plain comment is a header.
- Under a template, any other comment above the code is no header, and IDE0073 reports it.
- A directive, such as `#nullable enable`, `#pragma` or `#region`, or a `///` comment between the header and the code keeps the [gap](../../Terms.md) as written,
  as [Which rule owns which gap](../Which-rule-owns-which-gap.md#a-comment-or-a-directive-in-a-gap) says of every directive in a gap.
  The rule reports nothing there, as [`ZA0021`](ZA0021-Separate-the-file-scoped-namespace.md) does.
- No other rule owns the gap below the header: the [sibling](../../Terms.md) rules judge the gaps between [units](../../Terms.md), and nothing stands above the first one.
- CSharpier keeps the blank line this rule writes, and it writes none itself, so it leaves a header without one as it is.
- A file that holds only a header has nothing to separate.
