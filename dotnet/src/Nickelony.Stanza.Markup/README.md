# Nickelony.Stanza.Markup

`stanza-markup` puts a blank line between two neighboring elements of a markup container as soon as either of them is multi-line under its [profile](https://github.com/Nickelony/Stanza/blob/main/docs/markup/Markup-behavior.md#profiles),
and it reports the files that do not follow that layout.

## Installation

The tool needs the .NET 8 runtime or a later one.

Replace the example `1.0.0-rc.1` with a version published on NuGet.
For the latest stable release, omit `--version 1.0.0-rc.1`.

```text
dotnet tool install --global Nickelony.Stanza.Markup --version 1.0.0-rc.1
stanza-markup check . --strict
```

For a local install, skip `dotnet new tool-manifest` if the repository already has a manifest.

```text
dotnet new tool-manifest
dotnet tool install Nickelony.Stanza.Markup --version 1.0.0-rc.1
dotnet stanza-markup check . --strict
```

## Example

Two multi-line siblings get a blank line between them:

```xml
<!-- Before -->
<root>
  <child>
    text
  </child>
  <child>
    text
  </child>
</root>

<!-- After -->
<root>
  <child>
    text
  </child>

  <child>
    text
  </child>
</root>
```

Elements that each fit on one line stay tight:

```xml
<root>
  <add key="a" value="1" />
  <add key="b" value="2" />
</root>
```

## Commands

- `check` and `format --check` report the files that need formatting without writing them and exit with `1` when there are any.
- `format` adds the missing blank lines, caps the gaps that are too long, spaces a comment marker from its text, and writes the files back.

The [command reference](https://github.com/Nickelony/Stanza/blob/main/docs/markup/Markup-command-reference.md) lists the options, the exit codes and the build output.

## Rules

The tool applies the markup rules that the [C# analyzers](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Analyzers/README.md) share.
[Markup behavior](https://github.com/Nickelony/Stanza/blob/main/docs/markup/Markup-behavior.md#what-it-changes) says which apply by default and how a file enables or disables one.

## More

- [Markup](https://github.com/Nickelony/Stanza/blob/main/docs/markup/Markup.md) opens the pages of the tool.
- [Markup behavior](https://github.com/Nickelony/Stanza/blob/main/docs/markup/Markup-behavior.md) covers the profiles, what the tool changes and what it leaves alone.
- [Markup encoding](https://github.com/Nickelony/Stanza/blob/main/docs/markup/Markup-encoding.md) covers how the tool reads and writes each file's encoding.
- [Markup configuration](https://github.com/Nickelony/Stanza/blob/main/docs/markup/Markup-configuration.md) covers the `.editorconfig` keys and how a file resolves them.
- [Troubleshooting](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Troubleshooting.md) maps a symptom, such as a skipped file or exit code `2`, to the setting or page that decides it.
- [Analyzer readme](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Analyzers/README.md) covers the C# analyzers.
