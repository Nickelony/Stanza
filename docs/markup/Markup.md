# Markup

`stanza-markup` lays out the blank lines of markup files.

Replace the example `1.0.0-rc.1` with a version published on NuGet.
For the latest stable release, omit `--version 1.0.0-rc.1`.

```text
dotnet tool install --global Nickelony.Stanza.Markup --version 1.0.0-rc.1
stanza-markup check . --strict
```

## Pages

- [Markup behavior](Markup-behavior.md) covers the profiles, what the tool changes and what it leaves alone.
- [Markup configuration](Markup-configuration.md) covers the `.editorconfig` keys and how a file resolves them.
- [Markup command reference](Markup-command-reference.md) lists the commands, the options, the exit codes and the build output.
- [Markup encoding](Markup-encoding.md) covers how the tool reads and writes the encoding of a file.
- [Markup globs](Markup-globs.md) lists what the glob dialect refuses and how it reads a path.
