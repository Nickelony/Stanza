# Nickelony.Stanza.Analyzers

Roslyn analyzers and code fixes for the layout and readability of C#,
from blank lines and braces to argument names, limits, documentation markup and regions.

## Installation

Replace the example `1.0.0-rc.1` with a version published on NuGet.
For the latest stable release, omit `--version 1.0.0-rc.1`.

```text
dotnet add src/MyApp package Nickelony.Stanza.Analyzers --version 1.0.0-rc.1
```

Run the command from the solution root with your project directory in place of `src/MyApp`.
To add the reference by hand, specify the version in the project file.

```xml
<PackageReference Include="Nickelony.Stanza.Analyzers" Version="1.0.0-rc.1" PrivateAssets="all" />
```

The package targets `netstandard2.0` and is compiled against `Microsoft.CodeAnalysis.CSharp` 4.11,
so the host compiler needs Roslyn 4.11 or later, as in the .NET 8.0.400 SDK and Visual Studio 2022 17.11.
The package is a development dependency: it ships the analyzers and their code fixes, no library,
and it adds no dependency to the consuming project.

## Quick start

```text
dotnet format analyzers --severity info
dotnet format analyzers --verify-no-changes --severity info
```

Run both from the solution root:
the first command applies the fixes of every analyzer in the solution, suggestions included,
and the second fails a run that would change a file.
With CSharpier, run the commands of the [run order](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Working-with-formatters.md#run-order) instead,
so each tool lays out what the one before it wrote;
the [`stanza-format`](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Format/README.md) tool runs them in that order.
[Adopting the analyzers](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Adopting-the-analyzers.md) lists the steps in order.

The rules of the default level ship on as suggestions, which a build never reports, so no first build fails on them.
A configuration check reports an unknown key or an invalid value as a warning.
Once the fixes have run, the `warning` severity makes a build enforce the level.
The [presets page](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Presets.md) names the default level and shows the MSBuild properties that pick the level, the formatter and the severity.

Next, read [Severity and enablement](#severity-and-enablement), [Presets](#presets) and [Configuration keys](#configuration-keys), which follow the rule tables.
[Disabling and silencing a rule](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Disabling-and-silencing-a-rule.md) covers a rule that does not fit,
and [Troubleshooting](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Troubleshooting.md) and [Limitations](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Limitations.md)
cover a rule that misbehaves.

## What it does

At the [Stanza level](#presets), [`ZA0004`](https://nickelony.github.io/Stanza/#sel=ZA0004) sets repeated calls apart.

```csharp
// Before
var options = BuildOptions();
logger.LogInformation("Bound {Count} options.", options.Count);
logger.LogInformation("Starting the host.");
return options;

// After
var options = BuildOptions();

logger.LogInformation("Bound {Count} options.", options.Count);
logger.LogInformation("Starting the host.");

return options;
```

The analyzers read C# source only, including the markup inside the raw string literals that [`stanza_markup_literals`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_markup_literals.md) picks.
Markup files take the separate tool [`stanza-markup`](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Markup/README.md).

## Rules

The [configurator](https://nickelony.github.io/Stanza/) shows each rule with its examples,
and the **Gap** text of each row opens the rule there.
The IDE's help link for a diagnostic opens the rule page on GitHub.

The tables group rules by [category](#configuration-keys), then by family.
The **Gap** column says whether a rule adds or removes the blank line at the [gap](https://github.com/Nickelony/Stanza/blob/main/docs/Terms.md) it owns,
or what the rule changes when it works on a keyword, a name, an order or a comment.
The **Ships as** column gives the tier, and [Severity and enablement](#severity-and-enablement) says what each tier does.

The **Level** column names the first [level](#presets) that enables the rule, and *Opt-in* marks a rule that no level enables.
*No level* marks a markup rule, which no level holds: only its own severity line enables it, the line `stanza-markup` reads too.
*Every level* marks a configuration check or survey report, which sits outside the levels.

### Layout

#### Blank lines

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0001` | [Adds a blank line beside a multi-line construct](https://nickelony.github.io/Stanza/#sel=ZA0001) | Suggestion, off by default | Stanza |
| `ZA0012` | [Adds a blank line below the guard clauses that open a block](https://nickelony.github.io/Stanza/#sel=ZA0012) | Suggestion, off by default | Stanza |
| `ZA0013` | [Adds a blank line above a jump according to stanza length and return spacing](https://nickelony.github.io/Stanza/#sel=ZA0013) | Suggestion, off by default | Stanza |
| `ZA0014` | [Adds a blank line below the base call that opens a member body and above the one that closes it](https://nickelony.github.io/Stanza/#sel=ZA0014) | Suggestion, off by default | Stanza |
| `ZA0015` | [Adds a blank line above the documentation comment that leads a single-line declaration](https://nickelony.github.io/Stanza/#sel=ZA0015) | Suggestion | Recommended |
| `ZA0016` | [Adds a blank line above the plain comment that leads a single-line unit](https://nickelony.github.io/Stanza/#sel=ZA0016) | Suggestion, off by default | Stanza |
| `ZA0023` | [Adds blank lines around a guard chain and the bindings it checks](https://nickelony.github.io/Stanza/#sel=ZA0023) | Suggestion, off by default | Opt-in |
| `ZA0024` | [Adds a blank line above a chain of narrowing assertions and the bindings it checks](https://nickelony.github.io/Stanza/#sel=ZA0024) | Suggestion, off by default | Opt-in |
| `ZA0051` | [Removes the blank lines of a run past `stanza_max_blank_lines`](https://nickelony.github.io/Stanza/#sel=ZA0051) | Suggestion | Minimal |

#### Runs

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0002` | [Adds a blank line between a run of declarations and its neighbors](https://nickelony.github.io/Stanza/#sel=ZA0002) | Suggestion, off by default | Stanza |
| `ZA0003` | [Adds a blank line between a run of declarations of the exact same type and its neighbors](https://nickelony.github.io/Stanza/#sel=ZA0003) | Suggestion, off by default | Stanza |
| `ZA0004` | [Adds a blank line between a run of invocations and its neighbors](https://nickelony.github.io/Stanza/#sel=ZA0004) | Suggestion, off by default | Stanza |
| `ZA0005` | [Adds a blank line between a run of assertions and its neighbors](https://nickelony.github.io/Stanza/#sel=ZA0005) | Suggestion, off by default | Stanza |
| `ZA0006` | [Adds a blank line between a run of await statements and its neighbors](https://nickelony.github.io/Stanza/#sel=ZA0006) | Suggestion, off by default | Stanza |
| `ZA0007` | [Adds a blank line between a run of `yield return` statements and its neighbors](https://nickelony.github.io/Stanza/#sel=ZA0007) | Suggestion, off by default | Stanza |
| `ZA0008` | [Adds a blank line between a run of event subscriptions and its neighbors](https://nickelony.github.io/Stanza/#sel=ZA0008) | Suggestion, off by default | Stanza |
| `ZA0009` | [Adds a blank line between a run of assignments and its neighbors](https://nickelony.github.io/Stanza/#sel=ZA0009) | Suggestion, off by default | Stanza |
| `ZA0010` | [Adds blank lines around a group of operations through a selected receiver](https://nickelony.github.io/Stanza/#sel=ZA0010) | Suggestion, off by default | Opt-in |
| `ZA0011` | [Adds a blank line between a run of single-line local functions and its neighbors](https://nickelony.github.io/Stanza/#sel=ZA0011) | Suggestion, off by default | Stanza |
| `ZA0017` | [Adds a blank line between a run of members of one kind and its neighbors](https://nickelony.github.io/Stanza/#sel=ZA0017) | Suggestion, off by default | Stanza |
| `ZA0018` | [Adds a blank line between a run of members that share their access, `static` and `readonly` modifiers and its neighbors](https://nickelony.github.io/Stanza/#sel=ZA0018) | Suggestion, off by default | Stanza |

#### Imports and headers

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0019` | [Adds a blank line between the import section and the first member](https://nickelony.github.io/Stanza/#sel=ZA0019) | Suggestion | Recommended |
| `ZA0020` | [Adds a blank line between import directives of different kinds](https://nickelony.github.io/Stanza/#sel=ZA0020) | Suggestion, off by default | Stanza |
| `ZA0021` | [Adds a blank line between a file-scoped namespace declaration and its first member](https://nickelony.github.io/Stanza/#sel=ZA0021) | Suggestion | Recommended |
| `ZA0022` | [Adds a blank line below the plain comments that open a file, above its first import, namespace or assembly attribute](https://nickelony.github.io/Stanza/#sel=ZA0022) | Suggestion, off by default | Stanza |

#### Keepers

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0052` | [Removes the blank lines between the statements of a loose run that holds more than `stanza_max_loose_run_size` statements](https://nickelony.github.io/Stanza/#sel=ZA0052) | Suggestion, off by default | Stanza |
| `ZA0053` | [Removes the blank lines between the members of a loose run that holds more than `stanza_max_loose_run_size` members](https://nickelony.github.io/Stanza/#sel=ZA0053) | Suggestion, off by default | Stanza |
| `ZA0054` | [Removes the blank line between the only two single-line units of a container](https://nickelony.github.io/Stanza/#sel=ZA0054) | Suggestion, off by default | Stanza |
| `ZA0055` | [Removes the blank lines inside a run of statements that the grouping rules read as one, and adds those they then ask for](https://nickelony.github.io/Stanza/#sel=ZA0055) | Suggestion, off by default | Opt-in |
| `ZA0056` | [Removes the blank lines inside a run of members that the member group rules read as one, and adds those they then ask for](https://nickelony.github.io/Stanza/#sel=ZA0056) | Suggestion, off by default | Opt-in |
| `ZA0057` | [Removes the blank line between two neighboring guard clauses](https://nickelony.github.io/Stanza/#sel=ZA0057) | Suggestion, off by default | Opt-in |
| `ZA0058` | [Removes the blank line between a statement that binds a name and the guard clause below it that tests that name](https://nickelony.github.io/Stanza/#sel=ZA0058) | Suggestion, off by default | Opt-in |
| `ZA0059` | [Removes the blank line between a lone single-line binding and the `return` or `throw` below it that uses what it binds](https://nickelony.github.io/Stanza/#sel=ZA0059) | Suggestion, off by default | Opt-in |
| `ZA0060` | [Removes the blank line between a statement that binds a name and the assertion below it that narrows that name](https://nickelony.github.io/Stanza/#sel=ZA0060) | Suggestion, off by default | Opt-in |
| `ZA0061` | [Removes the blank lines between neighboring single-line bindings that each read the binding above](https://nickelony.github.io/Stanza/#sel=ZA0061) | Suggestion, off by default | Opt-in |
| `ZA0062` | [Removes the blank line between a stanza-opening initialization and its first single-line call or call chain on that local](https://nickelony.github.io/Stanza/#sel=ZA0062) | Suggestion, off by default | Opt-in |
| `ZA0063` | [Removes the blank lines between the single-line seeds of a name and the loop below them that builds it](https://nickelony.github.io/Stanza/#sel=ZA0063) | Suggestion, off by default | Opt-in |
| `ZA0064` | [Removes eligible blank lines within a selected receiver group](https://nickelony.github.io/Stanza/#sel=ZA0064) | Suggestion, off by default | Opt-in |
| `ZA0065` | [Removes the blank line between a private field and the property that alone uses it](https://nickelony.github.io/Stanza/#sel=ZA0065) | Suggestion, off by default | Opt-in |

#### List elements

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0101` | [Adds a blank line between multi-line accessors (`get`, `set`, `init`, `add`, `remove`)](https://nickelony.github.io/Stanza/#sel=ZA0101) | Suggestion, off by default | Opt-in |
| `ZA0102` | [Removes the blank line between multi-line accessors](https://nickelony.github.io/Stanza/#sel=ZA0102) | Suggestion, off by default | Stanza |
| `ZA0103` | [Removes the blank line between single-line accessors](https://nickelony.github.io/Stanza/#sel=ZA0103) | Suggestion, off by default | Stanza |
| `ZA0111` | [Adds a blank line between multi-line `switch` sections](https://nickelony.github.io/Stanza/#sel=ZA0111) | Suggestion, off by default | Stanza |
| `ZA0112` | [Removes the blank line between multi-line `switch` sections](https://nickelony.github.io/Stanza/#sel=ZA0112) | Suggestion, off by default | Opt-in |
| `ZA0113` | [Removes the blank line between single-line `switch` sections](https://nickelony.github.io/Stanza/#sel=ZA0113) | Suggestion, off by default | Stanza |
| `ZA0121` | [Adds a blank line between multi-line `switch` expression arms](https://nickelony.github.io/Stanza/#sel=ZA0121) | Suggestion, off by default | Stanza |
| `ZA0122` | [Removes the blank line between multi-line `switch` expression arms](https://nickelony.github.io/Stanza/#sel=ZA0122) | Suggestion, off by default | Opt-in |
| `ZA0123` | [Removes the blank line between single-line `switch` expression arms](https://nickelony.github.io/Stanza/#sel=ZA0123) | Suggestion, off by default | Stanza |
| `ZA0131` | [Adds a blank line between multi-line initializer members (object, `with`, anonymous object)](https://nickelony.github.io/Stanza/#sel=ZA0131) | Suggestion, off by default | Stanza |
| `ZA0132` | [Removes the blank line between multi-line initializer members](https://nickelony.github.io/Stanza/#sel=ZA0132) | Suggestion, off by default | Opt-in |
| `ZA0133` | [Removes the blank line between single-line initializer members](https://nickelony.github.io/Stanza/#sel=ZA0133) | Suggestion, off by default | Stanza |
| `ZA0141` | [Adds a blank line between multi-line collection elements (arrays, collections, C# 12)](https://nickelony.github.io/Stanza/#sel=ZA0141) | Suggestion, off by default | Stanza |
| `ZA0142` | [Removes the blank line between multi-line collection elements](https://nickelony.github.io/Stanza/#sel=ZA0142) | Suggestion, off by default | Opt-in |
| `ZA0143` | [Removes the blank line between single-line collection elements](https://nickelony.github.io/Stanza/#sel=ZA0143) | Suggestion, off by default | Stanza |
| `ZA0151` | [Adds a blank line between multi-line arguments (calls, `new`, constructor initializers, attributes, indexers, tuple literals)](https://nickelony.github.io/Stanza/#sel=ZA0151) | Suggestion, off by default | Stanza |
| `ZA0152` | [Removes the blank line between multi-line arguments](https://nickelony.github.io/Stanza/#sel=ZA0152) | Suggestion, off by default | Opt-in |
| `ZA0153` | [Removes the blank line between single-line arguments](https://nickelony.github.io/Stanza/#sel=ZA0153) | Suggestion, off by default | Stanza |
| `ZA0161` | [Adds a blank line between multi-line parameters (methods, ctors, delegates, records, indexers, lambdas, tuple types)](https://nickelony.github.io/Stanza/#sel=ZA0161) | Suggestion, off by default | Stanza |
| `ZA0162` | [Removes the blank line between multi-line parameters](https://nickelony.github.io/Stanza/#sel=ZA0162) | Suggestion, off by default | Opt-in |
| `ZA0163` | [Removes the blank line between single-line parameters](https://nickelony.github.io/Stanza/#sel=ZA0163) | Suggestion, off by default | Stanza |
| `ZA0171` | [Adds a blank line between multi-line declarators (`int a = 1, b = 2;`, fields, `for`, `using`)](https://nickelony.github.io/Stanza/#sel=ZA0171) | Suggestion, off by default | Stanza |
| `ZA0172` | [Removes the blank line between multi-line declarators](https://nickelony.github.io/Stanza/#sel=ZA0172) | Suggestion, off by default | Opt-in |
| `ZA0173` | [Removes the blank line between single-line declarators](https://nickelony.github.io/Stanza/#sel=ZA0173) | Suggestion, off by default | Stanza |

#### Clauses and blocks

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0201` | [Adds a blank line between a closing brace and the clause keyword after it](https://nickelony.github.io/Stanza/#sel=ZA0201) | Suggestion, off by default | Opt-in |
| `ZA0202` | [Removes the blank line between a closing brace and the clause keyword after it](https://nickelony.github.io/Stanza/#sel=ZA0202) | Suggestion | Minimal |
| `ZA0203` | [Removes the blank padding beside a brace](https://nickelony.github.io/Stanza/#sel=ZA0203) | Suggestion | Minimal |
| `ZA0204` | [Removes the blank line below a `case` or `default` label](https://nickelony.github.io/Stanza/#sel=ZA0204) | Suggestion | Minimal |
| `ZA0205` | [Joins an empty pair of braces that sit on separate lines](https://nickelony.github.io/Stanza/#sel=ZA0205) | Suggestion, off by default | Stanza |

#### Directives

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0401` | [Adds a blank line on each side of a region marker](https://nickelony.github.io/Stanza/#sel=ZA0401) | Suggestion, off by default | Stanza |
| `ZA0402` | [Adds a blank line above an `#if` and below its `#endif`](https://nickelony.github.io/Stanza/#sel=ZA0402) | Suggestion, off by default | Stanza |
| `ZA0403` | [Adds a blank line above a `#pragma warning disable` and below its `restore`](https://nickelony.github.io/Stanza/#sel=ZA0403) | Suggestion, off by default | Stanza |
| `ZA0404` | [Removes the blank lines inside a region, a conditional block or a suppression block that its key sets to `tight`](https://nickelony.github.io/Stanza/#sel=ZA0404) | Suggestion, off by default | Stanza |
| `ZA0405` | [The closing region marker from the name of its region](https://nickelony.github.io/Stanza/#sel=ZA0405) | Suggestion, off by default | Stanza |
| `ZA0406` | [The closing `#endif` of a long conditional block from the condition of its `#if`](https://nickelony.github.io/Stanza/#sel=ZA0406) | Suggestion, off by default | Stanza |
| `ZA0407` | [An empty region from the two markers that bound it](https://nickelony.github.io/Stanza/#sel=ZA0407) | Suggestion, off by default | Stanza |

#### Attributes and decorators

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0701` | [Removes the blank lines between an attribute list and the next list or the declaration below it](https://nickelony.github.io/Stanza/#sel=ZA0701) | Suggestion | Minimal |
| `ZA0702` | [Neighboring attribute lists of one target, joined into one list within `stanza_max_line_length`](https://nickelony.github.io/Stanza/#sel=ZA0702) | Suggestion, off by default | Opt-in |
| `ZA0703` | [An attribute list of several attributes, split into one list for each](https://nickelony.github.io/Stanza/#sel=ZA0703) | Suggestion, off by default | Opt-in |

#### Documentation comments and docstrings

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0901` | [The line breaks and wrapping of a documentation comment](https://nickelony.github.io/Stanza/#sel=ZA0901) | Suggestion, off by default | Stanza |
| `ZA0902` | [Documentation paragraphs from the break between them](https://nickelony.github.io/Stanza/#sel=ZA0902) | Suggestion, off by default | Stanza |
| `ZA0903` | [Documentation padding from the lines around it](https://nickelony.github.io/Stanza/#sel=ZA0903) | Suggestion, off by default | Stanza |
| `ZA0904` | [The items of a documentation list from its tag](https://nickelony.github.io/Stanza/#sel=ZA0904) | Suggestion, off by default | Stanza |
| `ZA0905` | [A documentation comment from its declaration](https://nickelony.github.io/Stanza/#sel=ZA0905) | Suggestion | Minimal |
| `ZA0906` | [The whitespace inside a tag from the tokens around it](https://nickelony.github.io/Stanza/#sel=ZA0906) | Suggestion | Minimal |
| `ZA0907` | [The slash of a self-closing tag from the tag](https://nickelony.github.io/Stanza/#sel=ZA0907) | Suggestion, off by default | Opt-in |
| `ZA0908` | [The slash of a self-closing tag from the space before it](https://nickelony.github.io/Stanza/#sel=ZA0908) | Suggestion, off by default | Stanza |
| `ZA0909` | [An empty documentation element, written as a self-closing tag](https://nickelony.github.io/Stanza/#sel=ZA0909) | Suggestion, off by default | Stanza |
| `ZA0910` | [A lowercase letter at the start of a documentation element's text](https://nickelony.github.io/Stanza/#sel=ZA0910) | Suggestion, off by default | Stanza |
| `ZA0911` | [A missing period at the end of a documentation element's text](https://nickelony.github.io/Stanza/#sel=ZA0911) | Suggestion, off by default | Stanza |
| `ZA0912` | [A language keyword in documentation prose, written as an element](https://nickelony.github.io/Stanza/#sel=ZA0912) | Suggestion, off by default | Stanza |
| `ZA0913` | [The order of the elements of a documentation comment](https://nickelony.github.io/Stanza/#sel=ZA0913) | Suggestion, off by default | Stanza |
| `ZA0914` | [The order of a documentation list's header, items, terms and descriptions](https://nickelony.github.io/Stanza/#sel=ZA0914) | Suggestion, off by default | Stanza |

#### Plain comments

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0951` | [A single-line comment marker from its text](https://nickelony.github.io/Stanza/#sel=ZA0951) | Suggestion, off by default | Stanza |
| `ZA0952` | [A delimited comment marker from its text](https://nickelony.github.io/Stanza/#sel=ZA0952) | Suggestion, off by default | Stanza |
| `ZA0953` | [A comment that trails code from the code before it](https://nickelony.github.io/Stanza/#sel=ZA0953) | Suggestion | Minimal |

#### Markup rules

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA2001` | [Adds a blank line between multi-line markup elements inside a raw string](https://nickelony.github.io/Stanza/markup/#sel=ZA2001) | Suggestion, off by default | No level |
| `ZA2002` | [Removes the blank line between multi-line markup elements](https://nickelony.github.io/Stanza/markup/#sel=ZA2002) | Suggestion, off by default | No level |
| `ZA2003` | [Removes the blank line between single-line markup elements](https://nickelony.github.io/Stanza/markup/#sel=ZA2003) | Suggestion, off by default | No level |
| `ZA2004` | [Adds a blank line above the comment that leads a single-line markup element](https://nickelony.github.io/Stanza/markup/#sel=ZA2004) | Suggestion, off by default | No level |
| `ZA2005` | [Removes the blank lines between an element's tags and the first and last item inside it](https://nickelony.github.io/Stanza/markup/#sel=ZA2005) | Suggestion, off by default | No level |
| `ZA2006` | [Removes extra blank lines between markup elements](https://nickelony.github.io/Stanza/markup/#sel=ZA2006) | Suggestion, off by default | No level |
| `ZA2007` | [A markup comment marker from its text](https://nickelony.github.io/Stanza/markup/#sel=ZA2007) | Suggestion, off by default | No level |
| `ZA2008` | [The slash of a self-closing markup element from the tag](https://nickelony.github.io/Stanza/markup/#sel=ZA2008) | Suggestion, off by default | No level |
| `ZA2009` | [The slash of a self-closing markup element from the space before it](https://nickelony.github.io/Stanza/markup/#sel=ZA2009) | Suggestion, off by default | No level |
| `ZA2010` | [An empty markup element, written as a self-closing tag](https://nickelony.github.io/Stanza/markup/#sel=ZA2010) | Suggestion, off by default | No level |

### Style

#### Trailing commas

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0196` | [Adds a comma after the last element of a property or list pattern that closes on its own line](https://nickelony.github.io/Stanza/#sel=ZA0196) | Suggestion, off by default | Opt-in |
| `ZA0197` | [Removes the comma after the last element of a property or list pattern that closes on its own line](https://nickelony.github.io/Stanza/#sel=ZA0197) | Suggestion, off by default | Opt-in |
| `ZA0198` | [Adds a comma after the last element of a list that closes on its own line](https://nickelony.github.io/Stanza/#sel=ZA0198) | Suggestion | Recommended |
| `ZA0199` | [Removes the comma after the last element of a list that closes on its own line](https://nickelony.github.io/Stanza/#sel=ZA0199) | Suggestion, off by default | Opt-in |

#### Braces

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0206` | [Braces of a chain or a body](https://nickelony.github.io/Stanza/#sel=ZA0206) | Suggestion | Recommended |
| `ZA0207` | [Redundant braces](https://nickelony.github.io/Stanza/#sel=ZA0207) | Suggestion, off by default | Stanza |

#### Member bodies

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0301` | [A multi-line member from its arrow body](https://nickelony.github.io/Stanza/#sel=ZA0301) | Suggestion, off by default | Stanza |
| `ZA0302` | [A single-line member from its block body](https://nickelony.github.io/Stanza/#sel=ZA0302) | Suggestion, off by default | Stanza |
| `ZA0303` | [A multi-line value member from its arrow body](https://nickelony.github.io/Stanza/#sel=ZA0303) | Suggestion, off by default | Stanza |
| `ZA0304` | [A single-line value member from its block body](https://nickelony.github.io/Stanza/#sel=ZA0304) | Suggestion, off by default | Stanza |
| `ZA0305` | [The expression of an expression body from the arrow line](https://nickelony.github.io/Stanza/#sel=ZA0305) | Suggestion, off by default | Stanza |
| `ZA0306` | [The arrow of an expression body from the line it opens](https://nickelony.github.io/Stanza/#sel=ZA0306) | Suggestion, off by default | Stanza |
| `ZA0307` | [The arrow of an expression body from the signature line](https://nickelony.github.io/Stanza/#sel=ZA0307) | Suggestion, off by default | Opt-in |

#### Argument names

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0501` | [The unnamed arguments of a call that reaches the count threshold](https://nickelony.github.io/Stanza/#sel=ZA0501) | Suggestion, off by default | Stanza |
| `ZA0502` | [The `true`, `false`, `null` and `default` arguments of a call that passes two or more](https://nickelony.github.io/Stanza/#sel=ZA0502) | Suggestion, off by default | Stanza |
| `ZA0503` | [The name of an argument that already carries its parameter's name](https://nickelony.github.io/Stanza/#sel=ZA0503) | Suggestion, off by default | Stanza |

#### Statement simplification

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0601` | [Moves the statements of an `else` after their `if` when the branch of the `if` ends in a jump](https://nickelony.github.io/Stanza/#sel=ZA0601) | Suggestion, off by default | Stanza |
| `ZA0602` | [Merges an `if` that holds only another `if` into one condition, within `stanza_max_logical_operators`](https://nickelony.github.io/Stanza/#sel=ZA0602) | Suggestion, off by default | Stanza |

#### Expression style

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA0651` | [A comparison with `null` through `==` or `!=`, written as `is null` or `is not null`](https://nickelony.github.io/Stanza/#sel=ZA0651) | Suggestion | Recommended |
| `ZA0652` | [A null pattern, written as a comparison through `==` or `!=`](https://nickelony.github.io/Stanza/#sel=ZA0652) | Suggestion, off by default | Opt-in |

### Limits

#### Size and complexity

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA1001` | [Reports a line that runs past `stanza_max_line_length`](https://nickelony.github.io/Stanza/#sel=ZA1001) | Suggestion, off by default | Opt-in |
| `ZA1002` | [Reports a member that holds more statements than `stanza_max_member_statements`](https://nickelony.github.io/Stanza/#sel=ZA1002) | Suggestion, off by default | Stanza |
| `ZA1003` | [Reports a parameter list that holds more parameters than `stanza_max_parameters`](https://nickelony.github.io/Stanza/#sel=ZA1003) | Suggestion, off by default | Stanza |
| `ZA1004` | [Reports a statement that nests deeper than `stanza_max_nesting_depth`](https://nickelony.github.io/Stanza/#sel=ZA1004) | Suggestion, off by default | Stanza |
| `ZA1005` | [Reports a condition that holds more logical operators than `stanza_max_logical_operators`](https://nickelony.github.io/Stanza/#sel=ZA1005) | Suggestion, off by default | Stanza |
| `ZA1006` | [Reports an `if` chain that holds more branches than `stanza_max_else_if_branches`](https://nickelony.github.io/Stanza/#sel=ZA1006) | Suggestion, off by default | Stanza |
| `ZA1007` | [Reports a ternary chain that holds more `?` operators than `stanza_max_ternary_operators`](https://nickelony.github.io/Stanza/#sel=ZA1007) | Suggestion, off by default | Stanza |

### Configuration

#### Keys and survey

| Rule | Gap | Ships as | Level |
| ---- | --- | -------- | ----- |
| `ZA1101` | [Reports a `stanza_` key that no Stanza rule or tool reads](https://nickelony.github.io/Stanza/#sel=ZA1101) | Warning | Every level |
| `ZA1102` | [Reports a value that a known `stanza_` key does not accept](https://nickelony.github.io/Stanza/#sel=ZA1102) | Warning | Every level |
| `ZA1103` | [Reports each file it reads, with its counts of followed places and receiver calls, when `stanza_survey` is true, and each file that turns it off while a global config turns it on](https://nickelony.github.io/Stanza/#sel=ZA1103) | Suggestion | Every level |

Each rule has a code fix that supports Fix All, except a [report-only rule](https://github.com/Nickelony/Stanza/blob/main/docs/Terms.md), whose **Gap** text opens with Reports.
A report-only rule changes no file, so a check fails on its reports.

The markup rules share their IDs with [`stanza-markup`](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Markup/README.md),
which also reports [ZA2901](https://github.com/Nickelony/Stanza/blob/main/docs/markup/tool/ZA2901-Report-a-file-that-could-not-be-read-or-parsed.md) and [ZA2902](https://github.com/Nickelony/Stanza/blob/main/docs/markup/tool/ZA2902-Reprint-the-body-of-a-documentation-member.md).
No analyzer reports those two.

## Severity and enablement

The rules of the Recommended level ship on as suggestions.
A configuration check ships on as a warning, and the survey report as a suggestion, at every level.
The **Ships as** column marks every other rule *off by default*:
it reports nothing until a [level](#presets) or a line [enables](https://github.com/Nickelony/Stanza/blob/main/docs/Terms.md) it.

- A warning appears in the IDE and in a build, and fails the build only under `TreatWarningsAsErrors` or `WarningsAsErrors`.
  A rule raised to a warning fails such a build on unformatted code until the fixes have run.
- A suggestion appears in the IDE, and `dotnet format --severity info` fixes it, but `dotnet build` never reports it.
  Set `StanzaSeverity` to `warning` to have a build report the rules of the level, or raise one rule with its own line.
- A build parses documentation comments only while it writes the documentation file,
  so a build reports the [documentation rules](#documentation-comments-and-docstrings)
  only under `<GenerateDocumentationFile>true</GenerateDocumentationFile>`. `dotnet format` reports them either way.

Some rules carry the IDE's unnecessary tag, so the editor fades the code they flag instead of underlining it.

When a file enables one half of a pair, that half owns the gap.
[Which rule owns which gap](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Which-rule-owns-which-gap.md) lists the owner of each gap.

## Presets

A bulk key never reaches a rule that is off by default,
so the `StanzaLevel`, `StanzaSeverity` and `StanzaFormatter` MSBuild properties pick a level of rules, their severity and the formatter the team runs.
The [presets page](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Presets.md) shows them with their defaults, says which level and formatter to pick,
and says what wins over a level, such as a rule's own `.editorconfig` line.

## Configuration keys

Everything is configured in `.editorconfig`, and the [rule configurator](https://nickelony.github.io/Stanza/) writes the lines for the severities and values you pick.
A rule's `dotnet_diagnostic.<id>.severity` line sets both whether the rule is enabled and how loudly it reports.
It takes `error`, `warning`, `suggestion`, `silent`, `none` or `default`,
and [Terms](https://github.com/Nickelony/Stanza/blob/main/docs/Terms.md) says which of them enable or disable a rule.
[Disabling and silencing a rule](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Disabling-and-silencing-a-rule.md) covers `none`, `silent` and the pragma.

The [rule tables](#rules) give the category after the `Stanza.` prefix.
The categories are `Stanza.Layout`, `Stanza.Style`, `Stanza.Limits` and `Stanza.Configuration`.
For example, `dotnet_analyzer_diagnostic.category-Stanza.Style.severity = warning` raises the style rules that ship on,
including the trailing comma rule, without raising the layout rules.

A valid category severity takes precedence over `dotnet_analyzer_diagnostic.severity`.
Neither bulk key enables a rule that ships off, so neither enables a limit or a markup rule.
A [level file](#presets) sets each rule of the levels, so bulk keys reach only the configuration checks and survey report.
`stanza-markup` reads individual severity lines only.

A rule's own line, even one set to `default`, keeps a bulk key from reaching it.
The sample raises one rule, disables one, and shows how to enable one that is off by default:

```ini
[*.cs]
# On by default as a suggestion, raised so a build reports it.
dotnet_diagnostic.ZA0019.severity = warning

# Disabled: the rule reports nothing, and a bulk key never reaches it.
dotnet_diagnostic.ZA0198.severity = none

# Off by default until a line like this enables it.
# dotnet_diagnostic.ZA0054.severity = warning

stanza_max_line_length = 100
```

Each key links to its own page, which says what the key controls and lists the values it takes.

| Key | Default |
| --- | --- |
| [`stanza_assertion_roots`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_assertion_roots.md) | `Assert`, `Expect`, `Should` |
| [`stanza_base_call_gaps`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_base_call_gaps.md) | `both` |
| [`stanza_return_gaps`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_return_gaps.md) | `multiline` |
| [`stanza_guard_roots`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_guard_roots.md) | `none` |
| [`stanza_assignment_targets`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_assignment_targets.md) | `merge` |
| [`stanza_declaration_shapes`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_declaration_shapes.md) | `split` |
| [`stanza_declaration_typing`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_declaration_typing.md) | `split` |
| [`stanza_local_function_modifiers`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_local_function_modifiers.md) | `merge` |
| [`stanza_receiver_comparison`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_receiver_comparison.md) | `root` |
| [`stanza_receiver_roots`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_receiver_roots.md) | `none` |
| [`stanza_region_padding`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_region_padding.md) | `padded` |
| [`stanza_conditional_block_padding`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_conditional_block_padding.md) | `tight` |
| [`stanza_suppression_block_padding`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_suppression_block_padding.md) | `tight` |
| [`stanza_commented_sibling_scope`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_commented_sibling_scope.md) | `all` |
| [`stanza_survey`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_survey.md) | `false` |
| [`stanza_max_line_length`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_max_line_length.md) | `max_line_length`, then `100` |
| [`stanza_doc_max_line_length`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_doc_max_line_length.md) | `stanza_max_line_length`, then `max_line_length`, then `100` |
| [`stanza_named_argument_min_arguments`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_named_argument_min_arguments.md) | `4` |
| [`stanza_named_argument_match`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_named_argument_match.md) | `allow` |
| [`stanza_named_argument_case`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_named_argument_case.md) | `sensitive` |
| [`stanza_named_argument_literals`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_named_argument_literals.md) | `keywords` |
| [`stanza_max_loose_run_size`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_max_loose_run_size.md) | `3` |
| [`stanza_max_blank_lines`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_max_blank_lines.md) | `1` |
| [`stanza_max_member_statements`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_max_member_statements.md) | `40` |
| [`stanza_max_parameters`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_max_parameters.md) | `7` |
| [`stanza_max_nesting_depth`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_max_nesting_depth.md) | `3` |
| [`stanza_max_logical_operators`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_max_logical_operators.md) | `4` |
| [`stanza_max_else_if_branches`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_max_else_if_branches.md) | `4` |
| [`stanza_max_ternary_operators`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_max_ternary_operators.md) | `2` |
| [`stanza_comment_banner_min_run`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_comment_banner_min_run.md) | `3` |
| [`stanza_min_lines_to_name_endif`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_min_lines_to_name_endif.md) | `10` |
| [`stanza_doc_langwords`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_doc_langwords.md) | `null` |
| [`stanza_doc_lowercase_words`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_doc_lowercase_words.md) | `none` |
| [`stanza_multi_line_member_part`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_multi_line_member_part.md) | `either` |
| [`stanza_markup_scope`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_markup_scope.md) | `all` |
| [`stanza_markup_max_blank_lines`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_markup_max_blank_lines.md) | `1` |
| [`stanza_markup_separated_elements`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_markup_separated_elements.md) | `none` |
| [`stanza_markup_literals`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_markup_literals.md) | `marked` |
| [`stanza_doc_block_elements`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_doc_block_elements.md) | `minimal` |
| [`stanza_doc_min_tail_words`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_doc_min_tail_words.md) | `2` |
| [`stanza_doc_min_line_words`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_doc_min_line_words.md) | `2` |
| [`stanza_doc_max_overflow_columns`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_doc_max_overflow_columns.md) | `4` |
| [`stanza_doc_weak_line_end_words`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_doc_weak_line_end_words.md) | `none` |
| [`stanza_doc_indent_size`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_doc_indent_size.md) | `0` |
| [`stanza_doc_text_indent`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_doc_text_indent.md) | `nested` |

The `stanza_doc_*` keys also lay out the `<member>` bodies that stanza-markup rewrites.
The table omits the keys that only the tools read.
The [markup configuration](https://github.com/Nickelony/Stanza/blob/main/docs/markup/Markup-configuration.md) page lists those of stanza-markup, such as `stanza_markup_enabled`,
and [`stanza_format_report_only`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/options/stanza_format_report_only.md) is read by stanza-format alone.

## See also

- [Documentation index](https://github.com/Nickelony/Stanza/blob/main/docs/README.md) lists the guides of each product.
- [Troubleshooting](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Troubleshooting.md) maps a symptom to the setting or page that decides it.
- [Repository readme](https://github.com/Nickelony/Stanza/blob/main/README.md) lists the products and links the docs of each.
- [Security policy](https://github.com/Nickelony/Stanza/blob/main/SECURITY.md) explains how to report a vulnerability.
- [License](https://github.com/Nickelony/Stanza/blob/main/LICENSE) is the MIT license.
- [Changelog](https://github.com/Nickelony/Stanza/blob/main/CHANGELOG.md) records what changes between releases.
