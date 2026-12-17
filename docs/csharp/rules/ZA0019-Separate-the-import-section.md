# ZA0019 - Separate the import section

**Suggestion, on by default.**
Adds a blank line between the `extern alias` and `using` directives of a file or namespace and the first member after them.

```csharp
// Before
using System;
using System.Linq;
namespace App;

class Widget
{
	internal int Count;
}

// After
using System;
using System.Linq;

namespace App;

class Widget
{
	internal int Count;
}
```

- The rule fires whether or not a neighbor spans more than one line,
  because the import section is one [unit](../../Terms.md) however its directives are written.
- The rule never writes a blank line inside the section; [`ZA0020`](ZA0020-Separate-the-import-groups.md) owns the [gaps](../../Terms.md) between directives of different kinds.
- The [.NET runtime style guide](https://github.com/dotnet/runtime/blob/main/docs/coding-guidelines/coding-style.md) shows this gap after the `using` directives.
  CSharpier inserts it before the namespace in the example above.
