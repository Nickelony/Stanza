# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- When C# declaration grouping is enabled, deconstruction declarations form separate runs by default.
  Set `stanza_declaration_shapes = merge` to let them share a run with ordinary declarations.

### Fixed

- `ZA0206` indents a body that stands level with its header, so `stanza-format` settles nested loops written on one line in one run.
  One fix adds the braces of every loop in such a nest.
- `ZA0901`, `ZA0902` and the other rules for documentation text leave an element alone when it holds a Markdown list, table or code fence.
  `stanza-markup` copies such an element as written too.
  Those rules leave the whole comment alone when such Markdown stands outside every element.
- `ZA0901` and the other layout rules start no line with a hyphen, a number or another mark that would read as a Markdown list or table.
- `ZA0910` and `ZA0911` leave a `<para>` alone when a `<code>` block stands in the same top-level element.
- `ZA0901`, `ZA0902` and `ZA0904` wait for `ZA0914` to order a list, so every order of the fixes gives the same result.
- `ZA0003` honors `stanza_declaration_shapes = merge` for deconstructions that declare every name with `var`.

- `ZA0401`, `ZA0405` and `ZA0407` preserve region markers inside strings and block comments
  even when a conditional directive inside the text appears to activate them.
- `ZA0601` and `ZA0602` preserve spaces inside strings after the Unicode line breaks U+0085, U+2028 and U+2029.
- The C# argument rules, `ZA0602`, `ZA0651` and `ZA0652` check conditional types in nested calls, computed values and deconstructions.
  They check imports across files, including aliases in namespace imports, static members and implicit calls to extension methods.
- The C# checks follow parenthesized conditional access chains without repeatedly visiting the same receivers.
- The argument rules and `ZA0651` check whether a query can require an expression tree in another build, including when its source is another query.
- The argument rules avoid rebinding independent calls that initialize unused locals
  in a parameterless lambda outside other lambdas.
- `ZA0651` and `ZA0652` skip null checks split across conditional branches
  and guard against equality operators in disabled partial declarations.
- `ZA0651` and `ZA0652` keep null checks that can call a derived record's `Equals`.
  `ZA0651` also checks for conditional declarations and overload choices that can give a lambda an expression tree as its target.
- `ZA0602` leaves nested conditions alone when they need the target type supplied by `if`
  or a conditional declaration can change either type.
- `ZA0601` and `ZA0602` recognize escaped identifiers in disabled code before moving a declaration.
- `ZA0601` and `ZA0602` keep a captured variable in its scope when a `goto` could revisit its declaration.
- `ZA0651` and `ZA0652` check which overload a lambda or query would select after a fix.
  `ZA0651` can rewrite safe comparisons in overloaded calls and checks a chain of calls together.
- `ZA0651` and `ZA0652` handle lambdas in exception filters and report null checks in statement headers even when the body contains a call.
  They limit how often they bind a long predicate and check the actual edits before applying a fix.
- The C# argument rules and `ZA0651` recognize expression trees in the final `select` of a left join.
  The argument rules also check query overloads when Fix All edits several calls together.
- The C# argument and null check rules handle long call chains in compilations without directives.
- `ZA0501` and `ZA0502` write `@await:` so a named argument compiles in an async method or lambda.
- `ZA0501` and `ZA0502` skip calls in queries when a new argument name would read as a query keyword.
- `ZA0302` and `ZA0304` keep the block when a `throw` needs parentheses to become an expression.
- `ZA0301` keeps the arrow when a conditional return type or `async` modifier could change whether the block needs a `return`.
- `stanza-markup` skips member reprints that would change preserved XML text, XAML property elements or literal code lines.
  The depth limit also applies inside code samples.
- `stanza-markup` rejects an empty `--diagnostics` or `--exclude-diagnostics` list before it reads any files.
- `stanza-markup` and the C# documentation rules skip paragraph edits that would lose attributes or change namespace bindings.
  `stanza-markup` checks the reprinted XML before writing the file.
- `stanza-markup` matches `.editorconfig` sections against names as listed on disk,
  so changing the case of a Windows path cannot enable a disabled file.
- `stanza-markup` and `stanza-format` treat the hyphen in `[!-a]` as a literal, as in `[!a-]`.
- `stanza-markup` releases the settings of skipped files as it scans a directory.
- `stanza-markup` and `ZA0912` read `true` and `false` within one paragraph, so cleanup marks them on the first pass.
- With `ZA2003` and `ZA2004` enabled, `ZA2004` keeps a blank line above a leading comment or processing instruction
  between single-line elements. `ZA2003` keeps the other single-line elements together.
- `stanza-markup` checks the original bytes before replacing a file, catching saves that keep its length and timestamp.
- `stanza-markup` counts all excluded matches when a glob selects nothing, including matches in excluded directories.
- The C# markup rules ignore a `// language=xml` comment above an inactive declaration when checking the next declaration after `#endif`.
- `stanza-markup` and the C# markup rules preserve blank lines inside XHTML `<pre>` elements, including between nested tags.
- `stanza-markup` and the C# rules honor spaces around the value of `xml:space`.
  They keep spaces inside backtick spans in inline elements and blank lines inside nested list items.
- A `cleanup` reprint sets the capital and period after marking keywords.
  Marking `null` in `Returns true null values` leaves `true` as prose on every pass.
  The period rule recognizes the `langword` attribute even on a prefixed `see` element.
- C# keep rules close gaps beside multi-line statements even with `ZA0054` on.
  `ZA0060` keeps successive narrowing checks with their bindings, even when a guard follows.
  A join that would leave a section break in a dependent chain waits for `ZA0061` to close the gap first.
- Documentation layout avoids copying a growing word for each line of punctuation.
- `stanza-format` skips symbolic links and junctions in whole-solution checks and writes, even in directories git ignores.
- `stanza-format` honors CSharpier overrides for custom file extensions in changed files and under `--include`.
- `stanza-format --reset` stops before writing when `stanza_format_report_only` lists `ZA0099`.
- [`stanza-format --all`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md#shared-source)
  limits each project pass to the shared files for which that project comes first in its view.
- `stanza-format` checks for changes between passes with a fixed buffer and distinguishes an empty file from a missing one.
- On Windows, `stanza-format` checks each pair of directory spellings once per run when paths differ only in case.
- `stanza-markup` warns that it ignores an invalid `stanza_markup_profile` even when `--profile` selects a profile.
- [Receiver grouping](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_receiver_roots.md)
  excludes narrowing assertions and calls whose semicolon stands on another line.
  `ZA0055` ignores receiver settings where the receiver rules are off, including where a pragma silences them.
- `ZA0005` and `ZA0012` recognize assertion and guard roots across conditional access, as in `Assert?.True(value)`.
- Receiver groups, return spacing and `ZA1103` recognize direct calls under repeated awaits, such as `await await db.Open();`.
- `survey.ps1` counts files under Windows paths containing `~` and stops on an unreadable file address.
  It checks output directories and individual compiler outputs, including XML documentation.
  Other hard links to the report or proposal settings keep their contents.
- Both survey modes check for conflicting MSBuild targets in each target framework.
  `survey.ps1 -Check` rejects a solution in a sibling directory that shares the repository's name prefix.
- `format.ps1 -Check` reports a failure when either formatter crashes.
- `release.ps1` rejects malformed versions and impossible dates before editing release files.
  The release workflow rejects impossible dates in prepared changelog headings.
- `survey.ps1 -Check` finds the formatter in a nested tool manifest and checks both names of a staged rename.
  Its file and line counts work in any language Git uses for its summary.
- The [survey script](https://github.com/Nickelony/Stanza/blob/main/CONTRIBUTING.md#survey-script)
  counts `Db` and `db` separately and explains the SDK failure when writing a default severity to SARIF.
- `ZA0501`, `ZA0502` and `ZA0503` skip calls with conditional directives in receivers or argument lists.
  They check enclosing overloads through lambda conversions and check edits together in Fix All.
- The [argument rules](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/rules/ZA0501-Name-the-arguments-of-a-call.md)
  check the selected operator when a lambda's arguments change.
  They check direct arguments, receivers and targets for conditional declarations and type aliases,
  including explicit type arguments and the target of `new(out var value)`.
  They look for hidden overloads and local functions in the call's file.
- [`stanza-format`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md#scope)
  includes markup files selected by `stanza_markup_profile` in changed files and under `--include`.
- [`stanza-format` on Windows](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md#source-paths-on-windows)
  stops before formatting when it would treat distinct compiled sources whose paths differ only in case as one file.
  It also keeps `--include` to the named entry, even for hard links, and rejects a selection that could redirect a command to another directory.

### Added

- [`stanza_return_gaps`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_return_gaps.md)
  lets `ZA0013` separate a return from unrelated work on one line or keep it tight after calls on the returned name.
  A value connects to its members, but two different members alone do not connect the lines.
  The default keeps the test of stanza length.

- [`ZA1102`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/rules/ZA1102-Use-a-valid-Stanza-value.md)
  warns at every level when a known `stanza_` key has an invalid value.
  The analyzers and tools read `none` in any case as a whole list value.
  To name an element such as `<None>` on its own, write `None,`.

- [`ZA0024`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/rules/ZA0024-Separate-a-narrowing-assertion-stanza.md)
  adds a blank line above a stanza of narrowing assertions.
  Enable it alongside [`ZA0023`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/rules/ZA0023-Separate-a-checked-stanza.md)
  to keep the same spacing. `ZA0023` now judges only chains that include a guard.
- [`ZA0065`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/rules/ZA0065-Keep-a-backing-field-with-its-property.md)
  keeps a private field directly above the property that alone uses it. The rule is opt-in.
- Experimental [`stanza_survey`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_survey.md) key and the diagnostic
  [`ZA1103`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/rules/ZA1103-Report-the-survey-counts.md):
  with the key on, each file reports how many places already follow each of thirteen single rules and how many calls each receiver has,
  as the input of a survey of a codebase. The key is off by default and in no level.
- [`Nickelony.Stanza.Analyzers`](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Analyzers/README.md): C# formatting analyzers with code fixes, shipped as a NuGet package.
  The help link of each public rule opens its page on GitHub.
- The [rule tables](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Analyzers/README.md#rules) and configurator group C# and markup rules by category and family.
  The analyzer categories `Stanza.Layout`, `Stanza.Style`, `Stanza.Limits` and `Stanza.Configuration`
  let a project set a bulk severity for one category without changing other analyzers' rules.
- [`ZA0015`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/rules/ZA0015-Separate-a-documented-sibling.md) separates the documentation comment of a declaration C# documents, a local function included.
  A `///` or `/** */` comment above an import directive, a namespace, a statement other than a local function or a list element is a plain comment,
  which [`ZA0016`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/rules/ZA0016-Separate-a-commented-sibling.md) separates.
- [Presets](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Presets.md): `<StanzaLevel>` picks the `minimal`, `recommended` or `stanza` level of analyzer rules,
  or `none`, and `<StanzaSeverity>` sets their severity.
  The default `recommended` level suggests trailing commas.
  Choose `stanza` for blank lines around multi-line constructs and groups of statements.
  `<StanzaFormatter>csharpier</StanzaFormatter>` keeps the Stanza level clear of the layout CSharpier undoes.
- [`ZA0196`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/rules/ZA0196-Add-a-trailing-pattern-comma.md) and
  [`ZA0197`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/rules/ZA0197-Remove-the-trailing-pattern-comma.md)
  add and remove trailing commas in property and list patterns. Both rules are opt-in.
  `ZA0198` and `ZA0199` apply only to other lists.
- [`stanza_base_call_gaps`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_base_call_gaps.md)
  lets `ZA0014` separate only an opening or only a closing base call. The survey measures each choice.
- [Pair owners](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Which-rule-owns-which-gap.md#when-a-pair-judges-one-gap):
  a half of a pair that a project's `.editorconfig` enables owns the gap over the half that a level enables.
- [`Nickelony.Stanza.Markup`](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Markup/README.md): the `stanza-markup` dotnet tool,
  which checks and formats markup documents from the command line and can report its findings as MSBuild diagnostics.
  [`format --check`](https://github.com/Nickelony/Stanza/blob/main/docs/markup/Markup-command-reference.md) reports the same findings as `check` without writing.
  The MSBuild report uses each rule's configured severity, and `--profile` respects the file's `stanza_markup_scope`.
  The tool reads `.editorconfig` as the build does: a section header reaches the files Roslyn's matcher reaches, letter case included,
  and a key above the first section applies to no file.
  The tool and the analyzer both keep the colon of a `stanza_` value, so [`stanza_markup_separated_elements`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_markup_separated_elements.md) can list `ui:Separator`.
  [`stanza_markup_doc_reprint = cleanup`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_markup_doc_reprint.md)
  reprints the member bodies with the documentation clean-ups the `stanza` level enables.
  It decides each one as the build does at that level, where a bulk severity key reaches none and its own line set to `none` turns it off.
  A severity of `default` turns a clean-up off, including `ZA0909`.
  `ZA2001` is the default half of its pair in the tool and in the analyzer,
  and the tool applies `ZA2001`, `ZA2006` and `ZA2007` unless a file sets them to `none`.
- [`Nickelony.Stanza.Format`](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Format/README.md): the `stanza-format` dotnet tool,
  which runs `dotnet format`, CSharpier and `stanza-markup` in the order the rules need, and checks a working tree without writing.
  For selected sources that each belong to one project, a `dotnet format` pass can open the
  [projects that compile them](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md#shared-source)
  without loading the whole solution.
- [`stanza-format --exclude <glob>`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md#exclude)
  skips matching files in every step, even when `--include` names them. Repeat it to skip several patterns.
- [`stanza-format --reset`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md#reset):
  removes the blank lines of the selected sources first, but keeps one beside a line that holds only a comment or between two imports,
  so the rules add back only the blank lines they ask for.
  It never pairs with `--check`.
- [`stanza_format_report_only`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_format_report_only.md): an `.editorconfig` key that lists the IDs whose fixes `stanza-format` never applies.
  The rules keep their severity, a check prints their findings under a heading of its own and exits with `0` for them,
  and `stanza-markup` takes the list as `--exclude-diagnostics` and `--diagnostics`.
  Under CSharpier a run refuses a listed rule with a fix whose layout CSharpier undoes, such as `ZA0016`, `ZA0020` or `ZA0307`,
  since CSharpier would remove the fix applied by hand.
- [Rule configurator](https://nickelony.github.io/Stanza/): a web page that lists each rule and option with the code before and after.
  It reads an existing `.editorconfig`, has pickers for the level, the formatter and the severity,
  and writes the MSBuild properties and the `.editorconfig` for the rules and values you set.
- [`stanza_doc_lowercase_words`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_doc_lowercase_words.md): the words `ZA0910` leaves in lowercase
  when one opens a documentation text, such as the brand `npm`; the list is empty by default.
- [`survey.ps1`](https://github.com/Nickelony/Stanza/blob/main/dotnet/survey.ps1): a script that surveys a C# codebase and writes `stanza-survey.json`,
  counts of how the code lays out each gap and construct, from builds at level `none` that touch none of your files.
  A setting that picks a variant, such as `stanza_region_padding`, counts each of its values and the rules it changes under each,
  so code that follows a value other than the default does not read as mixed.
  `survey.ps1 -Check -Proposal <file>` runs `stanza-format --all` in a git worktree, first at level `none` and then with the proposal,
  and reports how many lines one fix run would change; `-Level` and `-Formatter` give the proposal run the level and formatter it names.
  A rule that configuration or `NoWarn` turns off, wholly or in part, is left out of the survey with its partner; a suppression in the source is not.
  The file and line counts cover the files the analyzers read, as the experimental `ZA1103` report names them,
  so a generated file and a file with `#line hidden` are left out.
  A project that sets `CustomAfterDirectoryBuildTargets` stops either mode before it changes anything, because the property holds one file.
- Rule configurator survey: the C# page reads a `stanza-survey.json`, which counts how your code is laid out, and proposes settings from it.
  It picks the level that needs the fewest overrides and opens the proposal in the form.
- [`ZA0702`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/rules/ZA0702-Join-neighboring-attribute-lists.md) joins neighboring attribute lists of one target into one list,
  within `stanza_max_line_length`, and [`ZA0703`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/rules/ZA0703-Split-an-attribute-list.md)
  splits a list into one list for each attribute.
  The pair ships off and in no level, and leaves the lists of a parameter and a type parameter alone.
- Rule configurator survey, variants: the proposal takes the value that the code follows for each setting that picks a variant,
  such as `stanza_region_padding`, and the default when it follows none.
  The page reads survey formats 1 and 2.

[Unreleased]: https://github.com/Nickelony/Stanza/commits/main
