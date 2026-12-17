# Markup command reference

`stanza-markup` runs one command over the paths it is given. The block below is the output of `stanza-markup --help`.
The [Markup](Markup.md) page opens the rest of the tool's pages.

```text
stanza-markup - check or format markup files

Usage:
  stanza-markup <command> [options] <path>...

Commands:
  format   Apply the configured layout and write the files back.
  check    Report files that need formatting without writing. Exits with 1 when there are any.

Paths:
  A file, a directory that is scanned recursively, or a glob such as "src/**/*.xml".

Options:
  --check                With format, report what would change, as check does.
  --profile <name>       Use this profile for named files and glob matches. In a directory
                         scan, take only its extensions. Each file can override the scope.
  --exclude <glob>       Skip the files the glob matches, judged by their path from the working
                         directory. May be repeated.
  --format <name>        With check or format --check, print one line per file (human, the
                         default) or one line per finding (msbuild).
  --exclude-diagnostics <ids>
                         Skip fixes for these comma-separated IDs. May be repeated.
  --diagnostics <ids>    Write or report only fixes for these comma-separated IDs.
                         May be repeated.
  --strict               Treat warnings about files, paths and configuration as errors.
  -h, --help             Show this help.
  --version              Show the tool version.
  --                     Read every later argument as a path or a command.

Profiles: xml (.xml, .config), msbuild (.csproj, .vbproj, .fsproj, .vcxproj, .props, .targets, .proj, .projitems, .shproj), slnx (.slnx), xaml (.xaml, .axaml)

Each file takes its keys from the .editorconfig files that apply to it.

Options in full: https://github.com/Nickelony/Stanza/blob/main/docs/markup/Markup-command-reference.md
Keys:            https://github.com/Nickelony/Stanza/blob/main/docs/markup/Markup-configuration.md
```

## Paths and globs

- A glob is an explicit selection: it collects every match that `.editorconfig` does not disable and a profile claims,
  and `--profile` lays out each match whatever the file is called.
- A directory scan collects only the files a profile or a `stanza_markup_profile` entry claims,
  and with `--profile` only the extensions that profile claims.
- Globs use a dialect of their own - `*` and `?` inside one segment, `**` across segments,
  `{a,b}` and `[abc]`/`[!abc]` - and match without regard to case.
  An `.editorconfig` section header is read as Roslyn reads it instead.
- A glob without a separator matches the file name in every directory.
- `--exclude` takes the same globs, and a directory path or a glob ending in `/**` skips the whole subtree.
- A command-line glob that the dialect refuses, or that matches no file, is an error, as a path that does not exist is.
- An `--exclude` that the dialect refuses is an error too, and the run ends before it reads a file,
  so a typo never lets `format` rewrite the files the exclude was meant to protect.
- A glob whose matches are all excluded, disabled or claimed by no profile is a warning.
- A directory scan or a glob skips every subdirectory named `.git`, `.hg`, `.svn`, `.vs`, `.idea`, `bin`, `obj`, `node_modules`,
  `.venv`, `venv`, `__pycache__` or `dist`, whatever its case. A directory named on the command line is still scanned.
- [Markup behavior](Markup-behavior.md#what-it-leaves-alone) says how a scan treats a link.
- [Markup globs](Markup-globs.md) lists the refused forms and limits, escaping, how a root and `./` read,
  how names that differ in case read, and what a plain name excludes.

## Option values

- `--profile`, `--exclude`, `--format`, `--exclude-diagnostics` and `--diagnostics` take their value as the next argument or after an equals sign,
  so `--profile xml` and `--profile=xml` are the same.
  A next argument that starts with a dash is never taken as the value, so write such a value with the equals sign.
- `--exclude`, `--exclude-diagnostics` and `--diagnostics` may be repeated, but `--profile` and `--format` take one value each:
  a second use of either is a command-line error, whichever way it is written.
- No other option takes a value with an equals sign.
- `format --check` reports the same findings as `check` without writing. Only `format` accepts `--check`.
- `--format msbuild` applies only to `check` and `format --check`. An unknown format is a command-line error.
- An unknown `--profile` name is a command-line error that lists the known profiles.
- Each use of `--exclude-diagnostics` or `--diagnostics` needs at least one diagnostic ID.
  Separate IDs with commas, as in `ZA2001,ZA2005`.
  An empty list or an invalid ID, such as `ZA` or `ZA 2001`, is a command-line error.
- An ID that names no markup rule changes nothing, so the tool accepts a list that [`stanza-format`](../csharp/Format-command-reference.md#listed-rules) shares with the analyzers.
- `--exclude-diagnostics` writes no fix of the listed rules, and the rules that own each gap still decide it as they do without the option.
  `ZA2902` is the reprint of a member body, and a listed rule of a [documentation clean-up](Markup-behavior.md#what-it-changes) leaves that clean-up out of it.
- `--diagnostics` keeps only the listed rules' fixes, so `check --diagnostics ZA2001` reports only the gaps `ZA2001` asks for.
  Neither filter hides a [file failure](#build-output).
  A clean-up of the reprint is reported only as `ZA2902`.
- [`stanza_markup_doc_reprint`](../csharp/options/stanza_markup_doc_reprint.md) controls the reprint for every command.
- `--strict` raises [warnings about the run](Markup-behavior.md#failures-and-warnings) to errors.
  It leaves notes and [rule severities](#build-output) alone.
- No argument after `--` is read as an option, even one that starts with a dash,
  and a command the line has not named yet is still read after it.
- `-h`, `--help` and `--version` are honored whatever else the line says, unless the parser cannot read an option:
  that is reported instead, so a mistyped option cannot pass for a request for the usage text.
- A bare `-` is an unknown option, and so is any other option the parser does not know.
  A command line the parser cannot read exits with `2` and points at `--help`.

## Exit codes

`format` writes the files it changes. `check` and `format --check` write nothing and share the exit codes and output below.

| Exit code | Meaning |
| --- | --- |
| `0` | No file needs formatting, or `format` wrote the files that did. Without `--strict`, a run also exits `0` when its only problems are [warnings](Markup-behavior.md#failures-and-warnings). |
| `1` | `check` or `format --check` found a file that needs formatting. |
| `2` | The run failed, or the command line could not be read. [Failures and warnings](Markup-behavior.md#failures-and-warnings) lists the problems that fail a run, and the warnings `--strict` raises to an error. |
| `130` | Ctrl+C or SIGTERM canceled the run. The tool prints `error: canceled.` to standard error and no summary line. |

## Output

- `format` prints `formatted <path>` for each file it writes, then `N file(s) formatted.`
- `check` and `format --check` print `needs formatting: <path>` for each file, then `N file(s) need formatting.`
- A run that finds no file to change prints no count line.
- Paths are relative to the working directory, with forward slashes; a file outside it shows its full path.
  A control, format or separator character in a name, such as a line break or U+2028, is written as its code, `\x0A` or `\x2028`,
  so each report stays on one line.
- A message joins its lines with a space and writes any other control, format or separator character as its code,
  so text it quotes from a file cannot send an escape sequence to the terminal.
- Notes, warnings and errors go to standard error, as `note: <message>`, `warning: <message>` or `error: <message>` lines.
  A note, a warning or an error about a file or a directory reads `warning: <location>: <message>`, and the same with `note` or `error`.
- A location is `<path>`, `<path>(<line>)` or `<path>(<line>,<column>)`, and every report of the tool writes it that way.
  A problem on a line of an `.editorconfig` reads `warning: <path>(<line>): <message>`,
  and a file that cannot be laid out reads `warning: <path>(<line>,<column>): could not be laid out: <reason>`.
- Under `--format msbuild` they go to standard output with the diagnostics, `ZA2901` included.
  A warning reads `stanza-markup : warning : <message>`,
  or `<path> : warning : <message>` when it is about a file or a directory,
  and `<path>(<line>): warning : <message>` for a line of an `.editorconfig`.
- An error reads the same with `error`, and a note stays a `note: <message>` line, or `note: <location>: <message>` about a file,
  which a build logs as a message.
- `--format msbuild` replaces the per-file lines with [one line per finding](#build-output) and prints no summary line.
- `--version` prints the tool version alone, so a script can read the line as it is.

## Build output

`check --format msbuild` and `format --check --format msbuild` report each finding at its file, line and column.
For example, a missing blank line produces this warning by default.

```text
sample.xml(5,1): warning ZA2001: Add a blank line before this element
```

The [markup rule](Markup-behavior.md#what-it-changes) that owns the finding supplies its ID.
The file's [severity line](Markup-configuration.md#rules) for that ID sets the label.

| Severity | Build output |
| --- | --- |
| `error` or `warning` | MSBuild reports an error or a warning that the Error List can open at the finding. |
| `suggestion` | MSBuild logs a message labeled `suggestion`. |
| `silent` or `refactoring` | MSBuild logs a message labeled `silent`. |
| `none` | The rule is disabled. |
| `default`, absent or invalid | A rule the tool applies by default reports a warning. |

Every finding counts toward exit code `1`, even a silent fix. A failure still takes precedence.

The tool's own codes take no severity from a rule.
A file the tool cannot read or parse produces [`ZA2901`](tool/ZA2901-Report-a-file-that-could-not-be-read-or-parsed.md)
even when all the layout rules are disabled.
A [reprint](../Terms.md) of a member body produces a [`ZA2902`](tool/ZA2902-Reprint-the-body-of-a-documentation-member.md) warning.

## Running it in a build

To fail a build on a finding, call the tool from an `Exec` task:

```xml
<Target Name="CheckMarkup" BeforeTargets="Build">
  <Exec Command="dotnet stanza-markup check . --format msbuild --strict" />
</Target>
```

`Exec` fails the build when the tool exits with a nonzero code, and `check` exits with `1` when a file needs formatting.
This example assumes the tool is in the repository's tool manifest.
To ignore the exit code, set `IgnoreExitCode="true"` on the `Exec` task.
MSBuild still logs a finding at `error` as an error.
