# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- [`Nickelony.Stanza.Analyzers`](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Analyzers/README.md): C# formatting analyzers with code fixes, shipped as a NuGet package.
  The help link of a diagnostic opens its rule in the rule configurator.
- [Presets](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Presets.md): `<StanzaLevel>` picks the `minimal`, `moderate` or `strong` level of analyzer rules,
  or `none`, and `<StanzaSeverity>` sets their severity.
  A project that sets neither gets the `moderate` level as suggestions.
  `<StanzaFormatter>csharpier</StanzaFormatter>` keeps the strong level clear of the layout CSharpier undoes.
- [`Nickelony.Stanza.Markup`](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Markup/README.md): the `stanza-markup` dotnet tool,
  which checks and formats markup documents from the command line and can report its findings as MSBuild diagnostics.
- [`Nickelony.Stanza.Format`](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Format/README.md): the `stanza-format` dotnet tool,
  which runs `dotnet format`, CSharpier and `stanza-markup` in the order the rules need, and checks a working tree without writing.
- [Rule configurator](https://nickelony.github.io/Stanza/): a web page that lists each rule and option with the code before and after.
  It reads an existing `.editorconfig`, has pickers for the level, the formatter and the severity,
  and writes the MSBuild properties and the `.editorconfig` for the rules and values you set.

[Unreleased]: https://github.com/Nickelony/Stanza/commits/main
