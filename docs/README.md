# Documentation

This page lists the guides of each Stanza product, each with a line on what it is for.
The [configurator](https://nickelony.github.io/Stanza/) shows each rule and option with its examples.

The guides, rule pages and option pages of each product are in a directory of their own here.
A page for a contributor, such as a rule map or an architecture, stays beside the code it describes.

## C# analyzers

The [analyzer readme](../dotnet/src/Nickelony.Stanza.Analyzers/README.md) installs the package and lists the rules and the keys.
Each rule has a page under [`csharp/rules`](csharp/rules), and each key a page under [`csharp/options`](csharp/options).

- [Adopting the analyzers](csharp/Adopting-the-analyzers.md) brings a codebase that already has code under the rules, in order.
- [Presets](csharp/Presets.md) shows the MSBuild properties that pick the level, the formatter and the severity.
- [Disabling and silencing a rule](csharp/Disabling-and-silencing-a-rule.md) turns a rule off for a set of files or for one region of code.
- [Which rule owns which gap](csharp/Which-rule-owns-which-gap.md) names the rule that decides a gap when two rules could.
- [Working with formatters](csharp/Working-with-formatters.md) gives the run order beside `dotnet format` and CSharpier, and the layout CSharpier undoes.
- [Troubleshooting](csharp/Troubleshooting.md) maps a symptom to the setting or the page that decides it.
- [Limitations](csharp/Limitations.md) lists the syntax the packages do not inspect and the cases they leave unchanged.
- [Terms](Terms.md) defines the words the pages use, such as a gap and a unit.
- [Architecture](../dotnet/docs/Architecture.md) maps the code of the analyzers, the engine and the tools, for a contributor.

## Markup

The [`stanza-markup` readme](../dotnet/src/Nickelony.Stanza.Markup/README.md) installs the tool.
Each markup rule has a page under [`markup/rules`](markup/rules).

- [Markup](markup/Markup.md) runs the tool for the first time and opens the other markup pages.
- [Markup behavior](markup/Markup-behavior.md) says what each profile lets the rules change in a file.
- [Markup configuration](markup/Markup-configuration.md) lists the keys the tool reads from `.editorconfig`.
- [Markup command reference](markup/Markup-command-reference.md) lists the commands and the options of the tool.
- [Markup encoding](markup/Markup-encoding.md) says which encoding the tool reads a file in and writes it back in.
- [Markup globs](markup/Markup-globs.md) describes the glob dialect of the command line; an `.editorconfig` header is read as Roslyn reads it.

## Format

The [`stanza-format` readme](../dotnet/src/Nickelony.Stanza.Format/README.md) installs the tool.

- [Format command reference](csharp/Format-command-reference.md) lists the options and the steps of a run.

## Tool reports

These codes come from `stanza-markup` alone, and no analyzer reports them.

- [ZA2901](markup/tool/ZA2901-Report-a-file-that-could-not-be-read-or-parsed.md) reports a requested file the tool cannot read or parse.
- [ZA2902](markup/tool/ZA2902-Reprint-the-body-of-a-documentation-member.md) reports a documentation body that a reprint would rewrite.

## JS Stanza

The [JS Stanza readme](../js/eslint-plugin/README.md) installs the ESLint plugin and lists its rules,
whose pages are under [`js/rules`](js/rules).

- [Settings](js/Settings.md) lists the keys under `stanza` in the ESLint settings, which two or more rules read.
- [Relation to Prettier](js/Relation-to-Prettier.md) says which blank lines Prettier owns and which the rules write.
- [Rule map](../js/eslint-plugin/docs/Rule-map.md) says which C# rules the plugin mirrors, adapts or leaves out, and why.
- [Quirks](../js/eslint-plugin/docs/Quirks.md) lists the places where a blank line would change a meaning, and what the rules do there.

## Stylelint config

The [`stylelint-config-stanza` readme](../js/stylelint-config/README.md) installs the config,
whose rule pages are under [`js/stylelint/rules`](js/stylelint/rules).

- [Syntax](js/stylelint/Syntax.md) says how the config reads the CSS inside the templates of a script.

## Python Stanza

The [Python Stanza readme](../py/README.md) installs the tool and lists its rules,
whose pages are under [`python/rules`](python/rules).

- [Configuration](python/Configuration.md) lists the keys of the `[tool.stanza]` table.
- [Working with formatters](python/Working-with-formatters.md) says which blank lines Black and `ruff format` leave to the rules.
- [Rule map](../py/docs/Rule-map.md) says which C# rules the tool mirrors, adapts or leaves out, and why.
- [Relationship rationale](../py/docs/Relationship-rationale.md) gives the layouts the relationship rules leave out, and why.
- [Quirks](../py/docs/Quirks.md) lists the places where a blank line or a parameter name would change a meaning.
- [Architecture](../py/docs/Architecture.md) says why the tool reads a file once and gives each gap and call to one rule.

## Rust Stanza and Lua Stanza

Stanza for Rust and Stanza for Lua are tools of their own, with rule pages under [`rust/rules`](rust/rules) and [`lua/rules`](lua/rules).

- [Rust configuration](rust/Configuration.md) and [Lua configuration](lua/Configuration.md) list the keys, levels and silencing comments of `[rust]` and `[lua]`.
- [Rust in the editor and CI](rust/Editor-and-CI.md) and [Lua in the editor and CI](lua/Editor-and-CI.md)
  show how to run the tools from an editor, a pre-commit hook and GitHub Actions.
- [Working with rustfmt](rust/Working-with-rustfmt.md) and [Working with StyLua](lua/Working-with-StyLua.md) say how the `format` command runs the formatter and which files the rules leave out.
- [Rule map](../rust/docs/Rule-map.md) says which C# rules the Rust and Lua tools mirror, at which level, and what differs.
- [Architecture](../rust/docs/Architecture.md) says how the tools read a file into containers, units and gaps and give each gap to one rule, for a contributor.
