# stanza_format_report_only

Controls which diagnostics a run of `stanza-format` reports without ever fixing,
so a [listed rule](../../Terms.md) can stay in the IDE and the build and still be applied by hand.
Default: `none`.
Read by [`stanza-format`](../Format-command-reference.md#listed-rules) alone, which passes the list on to `stanza-markup`.

| Value                                     | Effect                                                                               |
| ----------------------------------------- | ------------------------------------------------------------------------------------ |
| a comma separated list of diagnostic IDs  | no step applies the fix of a listed rule, and a check prints its findings but passes |
| `none`, empty, absent, or only separators | no rule is listed, so each step applies the fixes of the rules it runs               |
| anything else, such as `ZA 0206`          | the run ends with exit code `2` before its first step                                |

```ini
[*.cs]
stanza_format_report_only = ZA0206, CA1822
```

- Any ID counts: a Stanza rule, an IDE style rule such as `IDE0005`, or an analyzer rule such as `CA1822`.
  Commas, spaces and tabs all separate the IDs.
  An ID is compared without case, as Roslyn compares the ID of a `dotnet_diagnostic` key, and the run names it in uppercase.
- The list stops the fix of a rule, not other changes to the same text.
  CSharpier and the whitespace pass of `dotnet format` each add the blank line below a file-scoped namespace,
  where `ZA0021` would report one missing.
  Run with `--layout none` to leave both out.
- A listed rule keeps its severity, so the IDE and the build still report it.
  The C# passes skip rules below `info`.
  [`stanza-markup`](../../markup/Markup-command-reference.md#build-output) run on its own still counts and fixes `silent` findings.
- A run that lists any ID names the IDs after its first line.
- A check prints the findings of the listed rules under a heading of its own and exits with `0` for them,
  and so does the settle check that ends a write run.
- The [format reference](../Format-command-reference.md#listed-rules) names the passes that leave the rules out and the steps that report them.
- A rule can wait for a listed rule's fix, as the [grouping rules](../Which-rule-owns-which-gap.md#one-run-of-statements-several-owners) wait for a gap above.
  It reports nothing there while the listed finding stands, so the run settles.
  The waiting finding appears once you have fixed the listed one by hand.
- Listing `ZA0099` prevents a [reset](../Format-command-reference.md#reset).
  A run with `--reset` then exits with `2` before its first step.
- Under CSharpier, a listed rule with a fix whose layout [CSharpier undoes](../Working-with-formatters.md#layout-that-csharpier-undoes),
  such as `ZA0201`, ends the run with exit code `2` before its first step, since CSharpier would remove a fix applied by hand.
  Take such a rule off the list, or run with `--layout whitespace`.
- For some of those rules the refusal depends on an option, such as `stanza_conditional_block_padding` for `ZA0402`,
  as the formatter page says. The run reads such an option from the same files and sections as this key,
  and warns for one it skips in another section.
- A rule with no fix, such as `ZA1001`, is never refused.
- The list is one per solution: `stanza-format` reads the `.editorconfig` files in the solution's directory and the directories above it,
  up to one that sets `root = true`,
  and the nearest file that sets the key wins. A file below the solution's directory is not read, and neither is a `.globalconfig`.
- Under CSharpier, a file in a project's directory, or between it and the solution's directory,
  that sets an option deciding a listed rule is reported as a warning.
  A file deeper in a project is not checked, nor one above a root file.
- A file the run already read for the list and the options, one at or above the solution's directory up to a root file, is not warned about.
- An `.editorconfig` file at or above the solution's directory that cannot be read ends the run with exit code `2`,
  and any other file the project check reads is reported as a warning and skipped.
- If the solution's projects cannot be listed, the check of their files is skipped with a warning,
  except in a run that needs the projects itself, which ends with exit code `2` for the failed listing.
- A project outside the solution's directory has only its own directory checked.
- Only a section that names every C# file sets the list:
  `[*]`, `[**]`, `[*.cs]`, `[**.cs]`, an extension list that holds `cs`, such as `[*.{cs,vb}]`,
  or a brace list of those, such as `[{*.cs,*.vb}]`.
- `stanza-format` does not read a key in another section, such as `[src/**.cs]` or `[*.c\s]`, and warns for it,
  even where the analyzer applies the section to a C# file.
- A header may end in a comment, as in `[*.cs] # C sharp`.
- The entries of a brace list are not trimmed, so `[*.{ cs,vb}]` names no C# file.
- A header that holds another unescaped `#` or `;`, such as `[*.cs;x]`, starts no section, as in the analyzer.
- The value takes no comment: a `#` or `;` after the IDs is a word that is no ID, so `ZA0206 # keep` ends the run with exit code `2`.
  Roslyn removes that comment before [ZA1102](../rules/ZA1102-Use-a-valid-Stanza-value.md) sees the value, so the analyzer cannot report it.
- An ID that names no rule changes nothing.
- The whole value `none` in any case lists no rule.
  In `none, CA1822`, the first entry is no ID, so the run ends with exit code `2`.
- The value `unset` clears a list that an outer file set.
