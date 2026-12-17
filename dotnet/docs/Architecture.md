# Architecture

The `dotnet/` directory holds the C# analyzers, the `stanza-markup` and `stanza-format` tools,
and the markup engine that the analyzers and `stanza-markup` share, and each path below starts there.
This page maps which code does what, for a contributor who changes a rule or a tool.

## Projects

- `src/Nickelony.Stanza.Analyzers` holds the Roslyn analyzers and the descriptors.
  Its project compiles the `Markup.Core` sources into its own assembly,
  so the analyzer and the tool share one documentation-comment layout.
- `src/Nickelony.Stanza.Analyzers.CodeFixes` holds the code fixes.
  They sit in an assembly of their own because they need Roslyn Workspaces, which the compiler does not provide to analyzers.
  They hold the providers and what the providers share; a family's builders, such as `BraceEdits`, stay beside its analyzers.
- `src/Nickelony.Stanza.Analyzers.Package` holds no code and builds no assembly.
  It packs the analyzer and code fix assemblies into the `Nickelony.Stanza.Analyzers` package,
  with the `build/` targets and presets a consumer's build imports, and the `build/reset.globalconfig` of `--reset`.
- `src/Nickelony.Stanza.Markup.Core` holds the markup engine. Each layer uses only earlier layers.
  Types have separate files except `DocCleanupTable` and `MarkupRuleTable`, which share theirs with their entry records.
  The root holds the primitives, `DocComments/` lays out documentation comments, `Options/` reads `.editorconfig` values,
  and `Xml/` parses and measures markup.
- `src/Nickelony.Stanza.Markup` holds the `stanza-markup` command line.
  `Formatting/` applies the edits and rewrites documentation member bodies.
  `Cli/` runs commands and reports problems from `Notices/`.
  `Collection/` finds files, `Configuration/` reads `.editorconfig` and selects profiles,
  `Paths/` resolves paths and `Files/` reads and writes files.
- `src/Nickelony.Stanza.Format` holds the `stanza-format` command line, where `FormatPlanner` plans the steps of a run and `FormatRunner` runs them.
  `Planning/` turns the options and the repository's facts into the steps, `Running/` reads the facts and runs the steps,
  and `Cli/` reads the command line and drives a run.
- [CONVENTIONS.md](../CONVENTIONS.md) A11 requires this layer order.
  The engine starts with the root, then `DocComments/`, `Options/` and `Xml/`.
  In `stanza-markup`, `Paths/`, `Notices/`, `Files/` and `Formatting/` are independent.
  `Configuration/` and `Collection/` follow in that order, and only `Cli/` uses `Formatting/`.
  In `stanza-format` the order is `Planning/`, `Running/` and `Cli/`.
- `src/Shared` holds the console host, the argument reader, the file-failure filters, the path helpers, the glob matcher and `ExcludeSet`.
  It also holds the directories a markup scan skips and the extensions the profiles claim.
  Only the tools compile these files, so `stanza-format` ships no engine.
- `tests/` holds the test projects. The guards that read the docs and the release files are tagged `Repository`.
  `Markup.Core.Tests` tests the engine alone, `Format.Tests` tests `stanza-format`,
  and `Markup.Tests` reaches the analyzer's copy of the engine through the `stanza` extern alias, because both copies declare the same types.
- `tests/Nickelony.Stanza.Packages.Tests` checks the [packages](../../CONTRIBUTING.md#packages-and-roslyn)
  and builds consumer projects from them.
- `Analyzers.SelfCheck` compiles the analyzer and code fix sources under the analyzer-authoring rules that the shipping projects leave out.
- `Analyzers.Tests` mirrors the analyzer project, so a rule's tests sit in the test directory of its family.
  `Convergence/` fixes corpora until they settle,
  `Guards/` holds the `Repository` guards, named `<Subject>GuardTests`, with what they share and their tests,
  and `Harness/` the harness.
  Tests of several families stay at its root.

## Analyzer pipeline

- Each rule has an analyzer in the directory of its rule family, a descriptor in `DiagnosticDescriptors.cs`,
  and one provider in the `CodeFixes` project that fixes it, unless it is a [report-only rule](../../docs/Terms.md).
  A directory holds the analyzers of one rule family and the helpers only that family uses.
- A provider is `<Family>CodeFixProvider` for the directory of its rules, as `DocumentationCodeFixProvider` is for `Documentation/`,
  and holds a `FixTable` row for each.
- A rule whose `StanzaRules` entry carries a `GapFix` is fixed by `BlankLineCodeFixProvider`, wherever its analyzer stands,
  so it has no row in the provider of its own directory.

| Rule IDs | Directory | Fix provider |
| --- | --- | --- |
| `ZA0001`-`ZA0024`, `ZA0051`-`ZA0065`, `ZA0099`, `ZA0101`-`ZA0173`, `ZA0201`-`ZA0204`, `ZA0701` | `BlankLines/` | `BlankLineCodeFixProvider` |
| `ZA0196`-`ZA0199` | `Commas/` | `CommaCodeFixProvider` |
| `ZA0205`-`ZA0207`, `ZA0601`-`ZA0602` | `Braces/` | `BraceCodeFixProvider` |
| `ZA0301`-`ZA0307` | `Bodies/` | `BodyCodeFixProvider` |
| `ZA0401`-`ZA0407` | `Regions/` | `RegionCodeFixProvider` |
| `ZA0501`-`ZA0503` | `Arguments/` | `ArgumentCodeFixProvider` |
| `ZA0651`-`ZA0652` | `Expressions/` | `ExpressionCodeFixProvider` |
| `ZA0702`-`ZA0703` | `Attributes/` | `AttributeCodeFixProvider` |
| `ZA0901`-`ZA0904`, `ZA0906`-`ZA0914` | `Documentation/` | `DocumentationCodeFixProvider` |
| `ZA0905` | `Documentation/` | `BlankLineCodeFixProvider` |
| `ZA0951`-`ZA0953` | `Comments/` | `CommentCodeFixProvider` |
| `ZA1001`-`ZA1007` | `Limits/` | None, because the rules only report |
| `ZA1101`-`ZA1103` | `Configuration/` | None, because the rules only report |
| `ZA2001`-`ZA2006` | `MarkupLiterals/` | `BlankLineCodeFixProvider` |
| `ZA2007`-`ZA2010` | `MarkupLiterals/` | `MarkupLiteralCodeFixProvider` |

`AnalyzerStructureGuardTests` checks each row against the analyzers and the providers, so a new rule fails it until its row is right.

The [analyzer readme](../src/Nickelony.Stanza.Analyzers/README.md#rules) groups the rules by diagnostic category and family.
A family can span directories, as "Attributes and decorators" spans `BlankLines/` and `Attributes/`.
A directory can also serve several families, as `Braces/` serves "Braces" and "Statement simplification".

- An analyzer derives from a Stanza base, as [CONVENTIONS.md](../CONVENTIONS.md) A4 says;
  each base skips generated code.
- The root of the analyzer project, beside `DiagnosticDescriptors.cs`, holds the bases, the registry and the helpers that several families share,
  and none of them reads a family directory.
- The analyzer sends its decisions to the fix through `FixOptions`.
  For example, a region padding fix uses the edit the diagnostic carries even if the padding setting changes.
  If the edit is missing or falls outside the document, the fix looks up the gap under the current settings.
- The provider runs the `FixRow` of the diagnostic's ID in its `FixTable` on a `FixDocument`.
  A Fix All merges the change sets with `FixMerge`, which drops each set that conflicts with an earlier one.
- `ArgumentCodeFixProvider` checks the merged changes with `ArgumentBatch`
  because edits at separate positions can change the same overload resolution.
- `StanzaRules` holds each rule whose facts shared code reads: its `RulePair`, the half that owns a shared [gap](../../docs/Terms.md) or construct, its fix,
  its node kinds and the rules it defers to or reads.
  A rule deferred to has an entry too, and `StanzaOptions.RulesDisabledUnlessEnabled` answers for each entry.
- `StanzaRuleState` decides which half of a pair owns a gap or construct, and whether a rule is off at a position, including by a pragma.
- `StanzaOptions` reads the `.editorconfig` keys for a file once.
- `ReportSurveyCountsAnalyzer` in `Configuration/` writes the experimental survey report when `stanza_survey` is true.
  It judges the file again with the analyzers of the counted rules, found by their IDs, because a rule that is off is never run.
- A counted rule reports a place it finds followed through the `SurveyOptions` it is given,
  at the funnels of `RequiredBlankLineAnalysis` and `RemovableBlankLineAnalysis` or at its own check.
  A rule joins the report by its ID in the analyzer.
- `MarkupLiteral` reads a raw string for the markup rules, and `XmlLanguageComment` and `XmlStringSyntax` say whether it is marked as XML,
  which the `marked` value of [`stanza_markup_literals`](../../docs/csharp/options/stanza_markup_literals.md) asks for.
- `DocCommentEdits` and the other `DocComment*` classes in `Documentation/` analyze documentation comments.
  The capital, period, keyword, padding and empty-element rules report the positioned changes `DocCleanup` records,
  the clean-ups the tool applies.
  The element order itself is `DocElementOrder.ElementOrder` in `Markup.Core`.

- `BlankLines/` holds the machinery its rules share, and reads a gap as a boundary, the index of the sibling below it.
- `BlankLineGaps` measures a gap and creates the changes that add or remove its blank lines,
  and `BlankLineSurplus` removes the blank lines past a cap and collects the spans of the reset.
- `BlankLineGuards` and `BlankLineJumps` read the guard clauses and jump statements that ask for a blank line above them.
- `RunKeys` classifies each sibling and decides which keys can share a run.
  `BlankLineGrouping` walks those runs, ending them at gaps a rule keeps blank.
  `BlankLineOwnership` decides which rule owns each gap.
- `BlankLineLooseRuns` and `BlankLineKeptRuns` read the [loose and kept runs](../../docs/Terms.md) of single-line siblings.
- `BlankLineKeptPairs` reads the gaps the keep rules claim inside their [kept groups](../../docs/Terms.md),
  `BlankLineCheckedStanzas` the stanzas of `ZA0023` and `ZA0024`
  and `BlankLineReceiverGroups` the groups of `ZA0010` and `ZA0064`, so `BlankLineOwnership` can tell every other rule which gaps are taken.

## Gap ownership

A rule [defers](../../docs/Terms.md#rules-and-pairs) where another rule owns the gap.
A rule that [waits](../../docs/Terms.md#rules-and-pairs) can still own it after the next fix.
[Which rule owns which gap](../../docs/csharp/Which-rule-owns-which-gap.md) shows what the user sees.

### How the rules decide

Read the checks in this order.
A rule can use a later check to settle a tie. The result is independent of which analyzer runs first.

1. **Pair.** `StanzaRuleState.IsTheOwningHalf` picks the half of a pair at the gap.
   `IsOffAt` accounts for the file settings and any pragma at the report position.
2. **Two units.** `BlankLineOwnership.IsGapOwnedByTwoUnitRule` reserves the gap for `ZA0054` when `HoldsTwoKeptUnits` applies.
   `RemovableBlankLineAnalysis.ReportWholeGapBoundaries` reports a blank line only in a whitespace gap between single-line units.
   `KeptPairAnalyzer` still lets `ZA0065` join a backing field to a multi-line property.
3. **Keepers.** `BlankLineKeptPairs.Claims` and `BlankLineCheckedStanzas.ReadConnectedBindingGaps` join the gaps inside a kept group.
   `ReadDisplacedBoundaries` puts a [displaced border](../../docs/Terms.md#rules-and-pairs) above the group where that gap is available.
   `ReportClaimedBoundaries` skips a removal that a run rule already reports.
4. **Fixed owners.** `BlankLineOwnership.IsGapAboveOwnedByAnother` checks the comment owner (`ZA0016` or `ZA0015`),
   the import section (`ZA0019`), the base call (`ZA0014`) and the multi-line rule (`ZA0001`).
   The base call itself yields beside a multi-line unit.
   `BlankLineDirectives.IsDirectiveGapKept` checks the directive blocks when `BlankLineGrouping.IsGapKeptBlank` ends a run.
5. **Checked stanzas.** `BlankLineCheckedStanzas.ReadBoundaries` gives `ZA0023` the edges of a guard stanza
   and `ZA0024` the opening of a narrowing assertion stanza.
   `CheckedStanzaAnalyzer` leaves a shared edge to `ZA0023` and excludes grouping, run removal, guard and jump gaps.
6. **Receiver groups.** `BlankLineReceiverGroups.GetGroups` gives `ZA0064` the joins and `ZA0010` the edges.
   `SeparateReceiverGroupsAnalyzer` excludes the edges that fixed owners, checked stanzas, grouping rules, guards and jumps own.
7. **Guards and jumps.** `BlankLineGuards.FindAskedGuardBoundary` ends the leading guards.
   `BlankLineJumps.ReadAskedJumpBoundaries` judges jumps by stanza length.
   [`stanza_return_gaps`](../../docs/csharp/options/stanza_return_gaps.md) can add a check of shared values or receivers through `BlankLineReturns`.
   Both leave grouping borders alone, and `IsAskedByJumpRule` gives `ZA0013` priority over `ZA0012` where they meet.
8. **Run families.** `BlankLineOwnership.CollectOwnedRunBorders` walks `StanzaRules.RunRules` up to the asking rule.
   Declaration, invocation, assertion, await, yield, event subscription, assignment and local function runs take priority in that order.
   `StanzaRules.BuildRunRule` derives the deferrals and reads from the same table.
9. **Other grouping rules.** `ReadOwnedGroupingBoundaries` adds member groups (`ZA0017`) and then modifier groups (`ZA0018`)
   after the runs. `ZA0003` yields to the other grouping rules.
10. **Run removals.** `BlankLineKeptRuns.ReadRuns` finds joins inside a run for `ZA0055` and `ZA0056`.
    `BlankLineLooseRuns.ReadRuns` gathers loose runs for `ZA0052` and `ZA0053` where no rule asks for the blank lines once gathered.

### When a report waits

- `RequiredBlankLineAnalysis.IsWaitingForAnotherRule` lets the upper gap go first when a run crosses one gap to ask for the other.
  A gap directly below a waiting gap waits too. `IsWaitingForGapAbove` lets the gather rule read the same wait.
- In `ReportGroupingBoundaries`, `IsWaitingForKeptRun` waits where a reported join writes the border
  or touches the run asking for it, as `BlankLineKeptRuns.KeptRuns.Crosses` decides.
- `BlankLineLooseRuns.HasKeptRun` makes the gather rule wait for the keep rule throughout the container
  while that rule reports a run there.

### Shared reads

[Convention A6](../CONVENTIONS.md#architecture) allows reads outside a rule's own entry where the grouping rules or keepers need the same answer.

- `BlankLineOwnership.ReadAskedGroupingBorders` reads all grouping requests to order fixes.
  A deferral would give away the waiting gap.
- `BlankLineKeptPairs`, `BlankLineCheckedStanzas`, `BlankLineReceiverGroups` and `BlankLineDependentBindings`
  read keeper claims outside the registry entries so each rule sees the same groups.

`ContainerContext` distinguishes nested reads that would otherwise ask each other the same question.
`ReadsRuns` takes the gap above a group without asking the runs again.
`ReadsOpenings` checks the opening as written.
`IgnoredOpeningKeepers` combines the flags of the keepers whose run queries must skip their own claims.

### Names in a gap read

The [terms](../../docs/Terms.md#rules-and-pairs) distinguish the report position from the gap and a wait from a deferral.

| Name | Meaning |
| --- | --- |
| anchor | The token a diagnostic reports on. |
| opening | `ZA0059` and `ZA0062` check whether the binding starts a stanza, counting a blank line that a separating rule asks for. |
| displaced | A border that a separating rule asks for above a kept group because its original gap lies inside the group. |
| defer | The rule leaves the gap to another owner where that owner is on. |
| wait | A waiting gap stays unreported in this pass because another fix can change the request. |
| on | The rule can report at the scope being checked, whether by default or by a setting. |
| enabled | A setting explicitly turns the rule on, as [Configuration](../../docs/Terms.md#configuration) defines. |
| asked | Where a rule asks for a blank line whatever is gathered: the held ones, the standing runs and the jump gaps. |
| owned | Where the rules ahead of the asking rule own the gap, so the asker defers. |
| held | Where a rule keeps a blank line whether the runs stand or are gathered, such as the gap below the last import or below the guards. |
| standing | The run borders the grouping rules read from the blank lines as written. |
| gathered | The gaps a read treats as holding no blank line. |
| loose | Between single-line units, where the gap holds a blank line and nothing else. |
| removable | The loose ones whose blank line no rule asks for once tight, which a rule that gathers a loose run removes. |
| kept | The loose ones that are not held and lie inside a run the grouping rules read as one, less the section breaks and the moves the keep rules decline. |

## Markup pipeline

1. `MarkupFileCollector` expands the paths and globs into files, with `MarkupDirectoryWalker` walking each directory,
   and `MarkupConfiguration` resolves each file's keys through `EditorConfigReader` and `EditorConfigChain`.
2. `MarkupSource` reads the bytes, `MarkupEncodings` resolves the encoding from the mark, the declaration or the bytes,
   and `MarkupAtomicWrite` writes back through a temporary file.
3. `MarkupParser` parses the document, and `MarkupProfiles` gives the policy of the file's profile.
4. `MarkupAnalysis` finds the gaps the rules judge, and `MarkupFormatter` applies the edits.
   `MarkupReprint` and `DocCleanup` rewrite `<member>` bodies with the documentation layout.
5. `MarkupTool` runs each command, and a `MarkupReporter` prints the findings for a person or for MSBuild.
   `MarkupCommandLine` parses the options and holds the usage text.

