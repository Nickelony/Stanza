# Nickelony.Stanza.Format

`stanza-format` runs `dotnet format`, CSharpier and `stanza-markup` in the [run order](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Working-with-formatters.md#run-order)
that the [Stanza analyzers](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Analyzers/README.md) need,
so no tool undoes the lines another one wrote.

## Installation

The tool needs the .NET 8 runtime or a later one, git, and a .NET SDK that builds the solution.
The SDK must meet the floor in the [analyzer package installation](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Analyzers/README.md#installation), because below it the Stanza rules never load.

Replace the example `1.0.0-rc.1` with a version published on NuGet.
For the latest stable release, omit `--version 1.0.0-rc.1`.

```text
dotnet tool install --global Nickelony.Stanza.Format --version 1.0.0-rc.1
stanza-format
```

For a local install, skip `dotnet new tool-manifest` if the repository already has a manifest.

```text
dotnet new tool-manifest
dotnet tool install Nickelony.Stanza.Format --version 1.0.0-rc.1
dotnet stanza-format
```

The Stanza rules run in the projects that reference the analyzer package.
CSharpier and `stanza-markup` are optional, and a run uses each one the repository's tool manifest lists;
the [command reference](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md#layout) names the oldest CSharpier a run calls:

```text
dotnet tool install csharpier
dotnet tool install Nickelony.Stanza.Markup --version 1.0.0-rc.1
```

## Usage

- `stanza-format` formats the files git reports as changed; the [scope](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md#scope) says which tool takes each one.
- `stanza-format --all` formats the whole solution.
- `stanza-format --check` writes nothing, and exits with `1` when a step would change a file.
- `stanza-format --since origin/main` formats the files changed since the branch left that ref, and `--check --since origin/main` checks them alone;
  the [`--since` section](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md#since-a-ref) says how it reads the ref.
- `stanza-format --include src/App` keeps any of these runs to a file or a directory,
  and `--all --include src/App` formats every file there;
  the [`--include` section](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md#include) says which files it selects.
- `stanza-format --check --exclude "**/Generated/**"` skips directories named `Generated`.
  Repeat [`--exclude`](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md#exclude) for more patterns.

The path is a solution file or a directory that holds one, and the working directory is the default.
The [command reference](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md) lists the steps, the options and the exit codes.

## More

- [Working with formatters](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Working-with-formatters.md) explains why the passes run in this order.
- [Troubleshooting](https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Troubleshooting.md) maps a symptom, such as a refused layout or a step that still changed a file, to the setting or page that decides it.
- [Markup readme](https://github.com/Nickelony/Stanza/blob/main/dotnet/src/Nickelony.Stanza.Markup/README.md) covers `stanza-markup`.
