# Presets

MSBuild properties pick the [level](../Terms.md) of analyzer rules, the severity they report at and the formatter the team runs:

```xml
<PropertyGroup>
	<StanzaLevel>stanza</StanzaLevel>
	<StanzaSeverity>warning</StanzaSeverity>
	<StanzaFormatter>csharpier</StanzaFormatter>
</PropertyGroup>
```

Set them in a project file or in `Directory.Build.props`.
A value that names nothing fails the build with `STANZA001`, which lists the values the property takes.

## The properties

| Property | Values | Default |
| --- | --- | --- |
| `StanzaLevel` | `minimal`, `recommended`, `stanza`, `none` | `recommended` |
| `StanzaSeverity` | `suggestion`, `warning`, `error` | `suggestion` |
| `StanzaFormatter` | `stanza-format`, `csharpier` | `stanza-format` |

- A project that sets none of them gets the `recommended` level at `suggestion`, which the analyzers ship, so that setting adds no file.
  The IDE shows the suggestions, and a build reports nothing but a configuration check, which is outside the levels.
- Each level enables its own rules and those of the levels before it, and the **Level** column of the
  [analyzer readme](../../dotnet/src/Nickelony.Stanza.Analyzers/README.md#rules) names the first level of each rule.
  No level alone enables an [opt-in](../Terms.md) rule, but a [formatter setting](#which-formatter-value) can.
- `StanzaSeverity` sets the severity of each rule the level enables. A build reports only `warning` and `error`,
  and under `TreatWarningsAsErrors` a warning fails it, so run the [fixes](Adopting-the-analyzers.md) first.
- A new rule may join the `recommended` or `stanza` level in a minor release, so a team that raises `StanzaSeverity` under `TreatWarningsAsErrors`
  pins the package version, as the [1.x policy](../../CONTRIBUTING.md#what-a-1x-release-may-change) says.
- A configuration check, such as [`ZA1101`](rules/ZA1101-Use-a-known-Stanza-key.md), is outside the levels:
  it reports at warning whatever the level, including `none`, and the severity, until a line of `.editorconfig` changes it.
- No level enables both halves of a [pair](../Terms.md).

## Which level

| Level | Enables | Pick it when |
| --- | --- | --- |
| `minimal` | Widely accepted cleanup, such as removing extra blank lines and brace padding | You want the fewest changes. |
| `recommended` | Adds C# conventions such as the gap after imports, trailing commas and consistent braces | You want the package defaults. |
| `stanza` | Adds Stanza's choices for grouping, splitting lists, restructuring code, documentation and limits | You want the full Stanza style. |
| `none` | No rule of the levels | You enable rules one by one in `.editorconfig`. |

A rule joins `recommended` when published C# guidance and a common formatter such as CSharpier or `dotnet format style` agree on the change.
Each such rule page links the guidance and says where the formatter applies it.
A formatter that leaves either layout as written gives no reason to prefer one.

Start at `recommended`, and raise the level once its suggestions are fixed.
The higher the level, the more a codebase that was not written for it reports, so apply the fixes before the severity becomes `warning`.

At `stanza`, a small share of [containers](../Terms.md) can settle two ways, and the order the fixes run in picks the layout.
A fix of a gather or [grouping rule](../Terms.md) there can change what another rule reads beyond its own gap,
so fixing one diagnostic at a time in the IDE can leave a different layout from a Fix All.
The [settle check](Format-command-reference.md#steps) of `stanza-format` fails a run whose fixes still change such a container after the last pass.

## Which formatter value

The value says how the team formats, and it changes only the `stanza` level, because it turns off only rules of that level.
At `minimal` and `recommended` both values enable the same rules.

`stanza-format` suits a team that formats with [`stanza-format`](../../dotnet/src/Nickelony.Stanza.Format/README.md), CSharpier or not.
The tool runs the Stanza fixes after CSharpier, so they write back the blank lines CSharpier drops,
and its check compares the layout with those blank lines aside.
It asks two things of the team:

- Turn off CSharpier format-on-save, or accept that a save drops the blank lines until the next run.
- Gate CI with `stanza-format --check`, not `csharpier check`, which fails on every run.

`csharpier` suits a team where CSharpier also runs on its own, as format-on-save or as `csharpier check` in CI.
At `stanza` it disables each rule that [CSharpier undoes](Working-with-formatters.md#layout-that-csharpier-undoes) at the default options,
and turns on the tight half of each such pair, so no run of CSharpier reverts a fix.
The overlay leaves `ZA0402` on, so keep [`stanza_conditional_block_padding`](options/stanza_conditional_block_padding.md) at `tight`, its default.
Under `padded`, CSharpier removes some of the blank lines the rule writes.

Some rules can never settle beside CSharpier, such as [`ZA0199`](rules/ZA0199-Remove-the-trailing-comma.md),
because CSharpier writes back what they change or the rule has no fix.
They are in no level under either value, so they report only where a line of yours enables them.

The [pattern comma rules](rules/ZA0196-Add-a-trailing-pattern-comma.md) are opt-in at every level.
The `csharpier` setting leaves both off, even at `stanza`, and does not override a line that enables one.

## What wins over a level

- A rule's own `dotnet_diagnostic` line in an `.editorconfig` wins over the level.
- A half of a [pair](../Terms.md) that your `.editorconfig` enables owns the gap over the half that the level enables,
  as [Which rule owns which gap](Which-rule-owns-which-gap.md#when-a-pair-judges-one-gap) says.
  The top section of a `.globalconfig` of yours ranks with the level, so the default half keeps the gap there.
- A `.globalconfig` of the project that sets no `global_level` wins too, because a level file sits at `global_level = -100`
  and the `csharpier` file at `-99`.
- A global file of your own at `-100` or `-99` ties with a preset file: Roslyn unsets each key the two share
  and reports the warning `MultipleGlobalAnalyzerKeys`, which names both files.
- Without a level file, a [category key](../../dotnet/src/Nickelony.Stanza.Analyzers/README.md#configuration-keys)
  such as `dotnet_analyzer_diagnostic.category-Stanza.Layout.severity` reaches the rules of that category that ship on.
  A level file sets a severity for each rule of the levels, so a bulk key reaches none of them.
- No level file names the configuration checks or the survey report,
  so `dotnet_analyzer_diagnostic.category-Stanza.Configuration.severity` reaches them at every level.

To drop or tune one rule of a level, set its own line:

```ini
[*.cs]
dotnet_diagnostic.ZA0198.severity = none
```

## Which tools read it

- A build and `dotnet format analyzers` read the properties, provided they sit in a project file or in `Directory.Build.props`.
- [`stanza-markup`](../markup/Markup-configuration.md#rules) reads only `.editorconfig`,
  so a level does not reach it.
  No level holds the markup rules it shares with the analyzer, so their own lines there enable them in both.
