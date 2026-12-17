# Markup configuration

`stanza-markup` reads its keys from `.editorconfig` for each file. The closest file and the last matching section win.
Each key has its own page, such as [`stanza_markup_scope`](../csharp/options/stanza_markup_scope.md),
which lists its values and its default.
The [Markup](Markup.md) page opens the rest of the tool's pages.

## Keys

| Key | Meaning |
| --- | --- |
| [`stanza_markup_enabled`](../csharp/options/stanza_markup_enabled.md) | `false` takes the file out of the run. |
| [`stanza_markup_profile`](../csharp/options/stanza_markup_profile.md) | A profile name instead of the extension. |
| [`stanza_markup_scope`](../csharp/options/stanza_markup_scope.md) | `containers` or `all`: whether a wrapped leaf counts as multi-line. |
| [`stanza_markup_max_blank_lines`](../csharp/options/stanza_markup_max_blank_lines.md) | The most blank lines a gap may keep; the option page says what `0` does. |
| [`stanza_markup_separated_elements`](../csharp/options/stanza_markup_separated_elements.md) | Element names that take the blank lines of a multi-line element, such as `Separator`. |
| [`stanza_markup_doc_reprint`](../csharp/options/stanza_markup_doc_reprint.md) | `members` writes the readable `<member>` bodies with the documentation layout, `cleanup` adds the `stanza` clean-ups, and `off` does neither. |

```ini
[*.{xml,config}]
stanza_markup_enabled = true
stanza_markup_profile = xml
stanza_markup_scope = all
stanza_markup_max_blank_lines = 2

[3rdParty/**]
stanza_markup_enabled = false
```

## How a file resolves its keys

- The search stops at the first file that sets `root = true`.
- A key written above the first `[section]` applies to no file, as in Roslyn.
  The tool reports one it reads as a warning: a `stanza_` key, a `dotnet_diagnostic` line of a Stanza rule,
  `tab_width`, `indent_size` or `max_line_length`. A key of another tool, such as `indent_style`, is not reported.
- `=` and `:` both separate a key from its value, and `unset` removes a value an outer file set.
- A `#` or `;` ends a value or a section header, as it does for Roslyn, so a trailing comment is not part of either.
- A `csharp_` value drops a `:severity` suffix such as `:suggestion`. A `stanza_` value keeps its colon, as the analyzer reads it.
- A section, key or file the tool cannot read is reported as a warning and leaves the other settings in force.
- The tool warns about a value it cannot use and applies the fallback on the option page.
  The analyzer reports an invalid `stanza_` value that reaches a C# file as [ZA1102](../csharp/rules/ZA1102-Use-a-valid-Stanza-value.md).
- A `stanza_` key that no option page names, such as the misspelled `stanza_max_line_lenght`, is reported as a warning and ignored,
  with the known key it most likely means.
  The analyzer reports such a key as [`ZA1101`](../csharp/rules/ZA1101-Use-a-known-Stanza-key.md).
- A key only the analyzers read, such as `stanza_max_parameters` or [`stanza_markup_literals`](../csharp/options/stanza_markup_literals.md),
  is never reported, because the tool does not check its value.
- `stanza_max_line_length`, `tab_width` and `indent_size`, which the [reprint](../Terms.md) also reads,
  have their values checked like a count, and `indent_size` also accepts `tab`.
  A misspelling of `tab_width` or `indent_size` is not reported, because the standard key has no `stanza_` prefix.
- The standard `max_line_length` is never reported, because `off` is a valid value of it that the chain of [`stanza_max_line_length`](../csharp/options/stanza_max_line_length.md) skips.
- `stanza_doc_weak_line_end_words` takes any word list, so no value of it is reported.
- `stanza_markup_separated_elements` reports an entry that is not an element name, such as one with a space in it.
- `stanza_doc_langwords` takes `null`, `true`, `false` and `default`, and a word it cannot name is reported and skipped.
- `stanza_doc_lowercase_words` skips an entry that is no run of letters, digits and underscores opening on a lowercase letter,
  and reports the first such entry.
- The tool reads no `.globalconfig`, so a setting made there reaches the analyzers alone.
  An `.editorconfig` that sets `is_global` is read like any other, though Roslyn reads it as a global config.

## Limits of one file

- The tool reads at most 1 MiB and 500 sections of one `.editorconfig`, far more than a real file holds.
- A file past the byte limit is read up to its last whole line within it, and a file past the section limit up to the 501st header.
- A file cut this way gets one warning that says what was ignored.
- A file whose first line is longer than the byte limit is ignored whole, and the warning says so.
- One `.editorconfig` reports at most 100 problems, the first in line order, and one more warning counts the rest.

## Section globs

A section header matches a path as Roslyn matches it, so a section reaches the same files in the tool as in the build.
The command line keeps a dialect of its own, which [Markup globs](Markup-globs.md) describes.
A header reads the path below the directory that holds the `.editorconfig`:

- A header without a `/` matches a file name in any directory below, and a header with one matches the path from that directory.
  A leading `/` changes nothing more.
- Letter case counts, so `[*.XML]` passes over a file whose extension is written in lowercase.
  The tool matches and writes names in the case each directory lists, including link names.
  Reports keep the argument's spelling.
- `*` matches inside one directory and `**` across directories, and `?` matches any one character, `/` included.
- `**/`, as in `[src/**/x.xml]`, takes at least one directory, so it does not reach `src/x.xml`.
- `{a,b}` matches either alternative, `{a}` and `{}` are an alternation of one and of none,
  and `{1..3}` matches a whole number from 1 to 3.
- `[ab]`, `[a-c]` and `[!a]` match one character, and `[!a]` matches `/` too. `[^a]` is a class that holds `^` and `a`.
- A backslash escapes the character after it, so `[src\*.xml]` names a file whose name holds a star.
  The tool warns when a backslash escapes a wildcard, because it is usually meant as a separator.

A header Roslyn does not read as a glob matches no file in the build, and the tool reports it as a warning.
Such a header holds a `,` or `}` outside braces, leaves a `{` or `[` open, ends on a backslash,
or holds a range such as `{1..99999999999}` whose bound is no 32-bit whole number.

A header such as `[[]]`, `[[!]]`, `[{[]}.xml]`, `[[z-a].xml]` or `[[\p].xml]` holds a class that Roslyn turns into a regex .NET cannot parse.
Roslyn fails to read the file then, and the tool reports the header and reads the rest of the file.

A header that nests braces more than 64 deep is refused too, though the build would read it.
A header of more than about 200 literal characters or wildcards gets one second to match a path.
One that runs out of time is reported once for each `.editorconfig` that holds it, and that section reaches no file from then on.

## Rules

The tool reads only the `dotnet_diagnostic.<id>.severity` lines of a file's chain,
and [Terms](../Terms.md) says which severity enables or disables a rule.
A value that names no severity is ignored.
The severity sets the label of each finding in [build output](Markup-command-reference.md#build-output).

[Markup behavior](Markup-behavior.md#what-it-changes) says when each rule applies and how the analyzer differs.
