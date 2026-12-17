# Adopting the analyzers

Adopting the analyzers in a codebase that already has code takes a few steps, and their order matters.

1. **Install the package.** Add the reference that the [analyzer readme](../../dotnet/src/Nickelony.Stanza.Analyzers/README.md#installation) shows.
   The package starts at the default level and severity of the [presets page](Presets.md),
   so its rules show as suggestions in the IDE and report nothing in a build, and `TreatWarningsAsErrors` can stay on.
2. **Run CSharpier once.** Check the [run conditions](Working-with-formatters.md#run-order) first.
   CSharpier can rewrite files outside the repository through symbolic links or junctions.
   If the conditions hold, [install CSharpier](https://csharpier.com/docs/Installation) and run `dotnet csharpier format .` before fixing.
   To skip CSharpier, add [`--layout whitespace` or `--layout none`](Format-command-reference.md#layout) to `stanza-format` in steps 5 and 7.
3. **Choose a level and a formatter.** Set `StanzaLevel` and `StanzaFormatter` in the project or in `Directory.Build.props`,
   as the [presets page](Presets.md) says, and leave the severity at `suggestion` for now.
   Tune a rule that does not fit with its own `dotnet_diagnostic.<id>.severity` line, as the [starter `.editorconfig`](#starter-editorconfig) shows.
4. **Resolve the IDE style rules.** The built-in style rules can prefer shapes the analyzers reject.
   The [IDE style rules](Working-with-formatters.md#ide-style-rules) section lists the settings that matter.
5. **Apply the fixes.** Run the commands of the [run order](Working-with-formatters.md#run-order),
   or [`stanza-format --all`](../../dotnet/src/Nickelony.Stanza.Format/README.md),
   which runs them in turn.
   Run them again, because a fix can leave work for a second pass ([details](Working-with-formatters.md#fixes-that-open-work)).
6. **Raise the severity.** Set `<StanzaSeverity>warning</StanzaSeverity>`,
   so a build reports each gap the level finds and fails on it under `TreatWarningsAsErrors`.
   [Severity and enablement](../../dotnet/src/Nickelony.Stanza.Analyzers/README.md#severity-and-enablement) says what a build reports.
   Raise it after step 5, because the level reports every gap the fixes have not yet written.
7. **Gate the result in CI.** [`stanza-format --check`](Format-command-reference.md#check) fails a run when a step would change a file.
   A plain `csharpier check` fails on every run while a rule that CSharpier undoes is enabled, such as
   [`ZA0151`](rules/ZA0151-Separate-multi-line-arguments.md), because each tool rewrites the other's blank lines.
   The `csharpier` formatter value leaves those rules out.
8. **Run the markup tool.** Install it as the [markup readme](../../dotnet/src/Nickelony.Stanza.Markup/README.md#installation) shows,
   run `stanza-markup format .` once, and gate with `stanza-markup check . --strict`.
   The [command reference](../markup/Markup-command-reference.md) lists the options.
   The tool has [its own defaults](../markup/Markup-behavior.md#what-it-changes).
   No analyzer level enables the markup rules. In the analyzer, set each rule's severity to enable it.

`dotnet format analyzers --severity info` applies the fixes of every analyzer in the solution.
To apply only Stanza's, name its rules, as in `dotnet format analyzers --diagnostics ZA0019 ZA0021 --severity info`.

Until the codebase is formatted, [`stanza-format --check --since origin/main`](Format-command-reference.md#since-a-ref)
gates the files a branch changed alone, and the CI checkout needs the history of that ref.

Commit the formatter's changes before the rules' changes, so each diff stays readable.

## Starter `.editorconfig`

The level and the severity belong to the project, so this section holds what the `.editorconfig` of the solution adds:

```ini
[*.cs]
# Match the print width of the formatter, so the rules that measure a width agree with it.
stanza_max_line_length = 100

# Disable one rule of the level for the whole solution.
dotnet_diagnostic.ZA0206.severity = none
```

A rule's own line wins over the level, as the [presets page](Presets.md#what-wins-over-a-level) says.
The [configuration keys](../../dotnet/src/Nickelony.Stanza.Analyzers/README.md#configuration-keys) list the other lines a file can set.
