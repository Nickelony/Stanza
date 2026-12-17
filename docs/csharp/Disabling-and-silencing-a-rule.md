# Disabling and silencing a rule

A rule is disabled with one line in an `.editorconfig` for a set of files, or silenced with a `#pragma` pair for one region of code.

```ini
# .editorconfig
[tests/**.cs]
dotnet_diagnostic.ZA0203.severity = none
```

```csharp
#pragma warning disable ZA0203
public void Process()
{

	DoWork();

}
#pragma warning restore ZA0203
```

- A `<NoWarn>` entry for the rule in the project file disables it for the whole project, as [Terms](../Terms.md) says.
- A `silent` severity leaves the rule [enabled](../Terms.md), so it still owns its [gap](../Terms.md) in a pair.
- A pragma over the owning half of a pair hands its gap to the other half only when the file enables a half of the pair,
  as [Which rule owns which gap](Which-rule-owns-which-gap.md) describes.
- Disabling or silencing `ZA0001` lets the [grouping rules](Which-rule-owns-which-gap.md#gaps-and-owners) report a gap beside a multi-line unit,
  because they defer that gap to it.
  A `[SuppressMessage]` attribute does not, as [Limitations](Limitations.md) explains.
- A rule listed in [`stanza_format_report_only`](options/stanza_format_report_only.md) keeps its severity in the IDE and the build,
  but `stanza-format` never applies its fix, so a team can apply a rule such as `ZA0206`, or `CA1822` on a public API, by hand.
- Another analyzer can ask for the opposite shape of a gap a Stanza rule owns.
  Disable either the other analyzer's rule or the Stanza rule for the gap, because otherwise each fix undoes the other.
