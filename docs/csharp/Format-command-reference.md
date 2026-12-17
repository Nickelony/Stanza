# Format command reference

`stanza-format` formats a solution in the [run order](Working-with-formatters.md#run-order) the Stanza rules need.
The block below is the output of `stanza-format --help`.

```text
stanza-format - run dotnet format, CSharpier and stanza-markup in the order the Stanza rules need

Usage:
  stanza-format [options] [<path>]

Without --all, --check or --since, formats the files git reports as changed, through the projects that compile them.

Path:
  A solution file, or a directory that holds one solution. The default is the working directory.

Options:
  --all                  Format the whole solution, and lay out the files of its directory.
  --check                Write nothing, and exit with 1 when a step would change a file.
                         Checks the whole solution unless --since, --include or --exclude scopes it.
  --since <ref>          Take the files changed since the current branch left <ref>, such as
                         origin/main, and the untracked ones. Scopes --check too. Not with --all.
  --include <path>       Keep each step to this file, or to the files below this directory: the
                         changed ones, or every one with --all or a --check without --since.
                         Resolved from the working directory. May be repeated.
  --exclude <glob>       Skip each matching file in every step, even under --include. Quote the
                         glob, such as "**/Generated/**". Relative to the working directory.
                         May be repeated.
  --reset                Remove the blank lines of the selected sources first, but keep one
                         beside a line that holds only a comment or between two imports, so the
                         rules add back only the blank lines they ask for. Not with --check.
  --layout <name>        What lays out the code between the rule passes: csharpier, whitespace
                         (the whitespace pass of dotnet format) or none. The default is csharpier
                         when the tool manifest lists it, and whitespace when it does not.
  -h, --help             Show this help.
  --version              Show the tool version.
  --                     Read the next argument as the path.

Options in full: https://github.com/Nickelony/Stanza/blob/main/docs/csharp/Format-command-reference.md
```

## Option values

- `--layout`, `--since`, `--include` and `--exclude` take their value as the next argument or after an equals sign,
  so `--since main` and `--since=main` are the same.
  An option is never the value, so give a value that starts with a dash after an equals sign, such as `--include=-notes.txt`.
- `--layout` and `--since` each take one value: a second use of either is a command-line error, whichever way it is written.
  [`--include`](#include) and [`--exclude`](#exclude) may be repeated.

## Scope

- The default run formats the changed files: those that differ from `HEAD`, and the untracked ones.
  Before the first commit, each file the index holds counts as changed.
- An untracked file below a directory named `bin` or `obj` is build output, so it never counts as changed.
- A changed C# file goes through the projects that compile it, wherever it lies.
  One outside the solution's directory that no project compiles is left out, and a `Skipped` line names it.
- Under CSharpier, it also lays out each changed file of the solution's directory that CSharpier formats,
  such as a project, `.xml` or `.config` file, and a changed source there that no project compiles goes to CSharpier alone.
  CSharpier decides which files its overrides cover, even with `--since` or `--include`.
- `stanza-markup` formats the changed markup files of the solution's directory, when the tool manifest lists it.
  It selects files by extension or [`stanza_markup_profile`](options/stanza_markup_profile.md), even with `--since` or `--include`.
  The command lists the candidates, and the tool silently skips disabled files and files no profile claims.
- `--all` formats the whole solution, and CSharpier and `stanza-markup` read the files of the solution's directory.
- `--check` checks the whole solution, with or without `--all`, unless `--since`, `--include` or `--exclude` scopes it.
- `--since <ref>` swaps the changed files for those [changed since a ref](#since-a-ref), in a check too, and cannot be combined with `--all`.
- `--include <path>` keeps any of these runs to a file or a directory, as [Include](#include) says.
- [`--exclude <glob>`](#exclude) leaves matching files out of any run.
- `--reset` runs the [reset](../Terms.md#reset) over the selected sources first, as [Reset](#reset) says.
- The `dotnet restore` and `dotnet format` commands run from the root of the git repository that holds the solution.
  The tool commands, `dotnet tool restore`, CSharpier and `stanza-markup`, run from the solution's directory.
- A run writes and reports no file outside the repository,
  though a solution's pass would otherwise format each project it references, such as one in a sibling checkout.
- Name the solution by its real path below the git root. A symbolic link or junction in that path stops the run before any step.
- In a whole run, `dotnet format` and CSharpier skip links and files below them.
  `stanza-format` looks for links even in directories git ignores.
  If it finds one, the [selected file passes](#shared-source) apply and CSharpier takes its file list before restore.
- The markup scan skips linked directories.
  It [warns about a file link](../markup/Markup-behavior.md#what-it-leaves-alone) if a profile claims the file and `.editorconfig` enables it.
  That warning fails `--check` and the settle check of `--all`, because both use `--strict`.

### Source paths on Windows

When `stanza-format` matches compiled sources on Windows, it compares paths without regard to case.
If two paths such as `src/A.cs` and `src/a.cs` would match but name distinct files, the run stops before any step with exit code `2`.
Rename one file so their names differ by more than case.

- Repeated references and different spellings of one file are safe. The tool compares Windows file IDs only when spellings differ.
- The source check covers existing sources in the selection that MSBuild lists.
  An unfiltered `--check` passes the solution directly to `dotnet format` and skips this comparison.
- In a case-sensitive directory, `--include` selects only the entry it names, even when two hard links to one file differ only in case.
  When `stanza-markup` replaces the selected file, the other name keeps the original contents.
- If the repository root is `Repo/`, an include under a distinct sibling named `repo/` lies [outside the repository](#include).
- A selected file under `app/` could point a command run from `App/` at the wrong file.
  If those names refer to distinct directories and `App/` holds the solution, the run stops before any step with exit code `2`.
  Narrow the selection or rename one directory.

## Since a ref

`--since <ref>` takes the files that differ from the commit where the current branch left the ref (their merge base),
and the untracked ones.
A pull request gate, such as `stanza-format --check --since origin/main`, then covers the new code alone.
A commit that only the ref holds is no change, and a file the working tree holds is read as it stands.

- The ref is any branch, tag or commit that names a commit, such as `origin/main` or `HEAD~3`, and a ref that starts with a dash is refused.
- A detached HEAD works, and a renamed file counts under its new name.
- A ref that names no commit, and a ref that shares no history with HEAD, end the run with exit code `2`.
  In a shallow clone the error says to fetch more history, such as with `git fetch --unshallow` or a fetch depth of `0` in CI.
- A write run formats the files as the [scope](#scope) says. A run that finds none says so, and exits with `0`.
- A check reads only those files:
  - **Analyzers** and **IDE style rules** include the changed sources, and **Source layout** or **Whitespace** the changed files they format.
  - **Markup files** checks the changed markup files, and runs only when the tool manifest lists it.
  - **Line endings** and **Merge markers** read only the changed files, untracked ones included, wherever they lie in the repository.
  - A step with nothing to read is left out.
- **Source layout** passes when CSharpier ignores every file it was given, as a `.csharpierignore` entry makes it.
- A check that finds work names `--since <ref>` in the run that fixes it.

## Include

`--include <path>` keeps a run to a file, or to the files below a directory,
so one file or one subtree is formatted or checked without a run over the whole solution.

```text
stanza-format --include src/App/Program.cs
stanza-format --all --include src/App
stanza-format --check --since origin/main --include src/App --include docs
```

- The path resolves from the working directory. It names no solution: the path argument still finds that.
- An include keeps the files the mode takes: the changed files by default, those changed since the ref with `--since`,
  and every tracked or untracked file with `--all` or a check without `--since`.
- `--all --include file.cs` therefore reaches a file that has not changed, and no include reaches past the files the mode takes.
- A run with several includes takes every file any of them selects.
- Every step reads the selected files alone, the settle check, **Line endings** and **Merge markers** included.
- A selected file goes to the steps the [scope](#scope) gives it, and a C# file goes through each view of a [shared source](#shared-source).
- An include selects a file by where it lies, so a source that a project links from another directory is selected by its own path.
- A path that does not exist, or that lies outside the git repository of the solution,
  ends the run with exit code `2` before any step.
- A path that is a symbolic link or a junction, or that lies below one, ends the run with exit code `2` before any step too,
  because git lists a link as one entry and a run never follows it. Name the directory or file it points to instead.
- An include that selects no file formats nothing, says so, and exits with `0`, as a run with no change does.
- With `--all` or a check without `--since`, an untracked file below `bin` or `obj` and a file git ignores are never selected.

## Exclude

`--exclude <glob>` skips matching files in every step, even when `--include` names one directly.

```text
stanza-format --all --exclude "**/Generated/**"
stanza-format --check --include src --exclude "*.g.cs" --exclude "src/Archive"
```

- Quote a glob so the shell passes it as one argument. Repeat `--exclude` to skip files that match any of the patterns.
- Relative patterns start at the working directory, even when the solution lies elsewhere.
  A pattern without a separator matches a file name at any depth.
- Matching ignores case and accepts either slash. A directory name or a pattern ending in `/**` skips the subtree.
  The [markup glob reference](../markup/Markup-globs.md) explains roots, wildcards and refused patterns.
- A refused pattern ends the run with exit code `2` before any step. A valid pattern that matches nothing leaves the selection alone.
- CSharpier takes only the files selected before restore.
  The markup step takes its own list or scans with the original patterns, so neither formats an excluded file that restore creates.
- With `--all` or a check without `--since`, an exclusion alone keeps the solution's compiled sources, even those git ignores,
  and the [markup scan](../markup/Markup-command-reference.md#paths-and-globs) still takes files a profile key maps.
- With the same scope, CSharpier still reads files that git ignores through `.git/info/exclude` if its own ignore rules allow them.
  Its overrides can select custom extensions, such as `.custom` mapped to XML.
- Without `--since` or `--include`, a check still fails if no exclusion matches and CSharpier checks no file.
  For example, a directory with only a `.sln` file and the tool manifest has no file CSharpier supports by default.
- The run passes the remaining sources through their [projects](#shared-source).
  Excluding a project file skips its own formatting. MSBuild still reads it to format its sources.
- A run that excludes every file exits with `0` and formats nothing.

## Reset

`--reset` runs the [reset](../Terms.md#reset) over the selected C# sources before the other steps.

```text
stanza-format --reset --all
stanza-format --reset --all --include src
```

- The **Reset blank lines** step resets the sources the run selects, as [Scope](#scope), [Include](#include) and [Exclude](#exclude) choose them,
  so `stanza-format --reset --all --include src` leaves `tests/` as written.
- Without `--all`, the step resets only the changed files.
- The step reaches a source through the projects that compile it, so a source no project compiles keeps its blank lines.
- A blank line inside a verbatim or raw string, a block comment or the disabled text of an `#if` is text, so it stays.
- The blank lines beside directives and region markers go like any other.
- A documentation comment counts as a comment, and the later lines of a block comment that starts after code do not.
- The imports it keeps a blank line between are `using` and `extern alias` directives,
  as [`ZA0020`](rules/ZA0020-Separate-the-import-groups.md) restores the groups of one kind but not those split by namespace.
- The reset keeps the line below U+0085, U+2028 or U+2029 as part of the line ending,
  since some editors show no line break at the separator.
  If CSharpier replaces the separator with LF, the extra blank line can take one more reset to remove.
- A last line that ends in a separator keeps the line below it.
- A file of nothing but whitespace stays as written.
- A region between `// csharpier-ignore-start` and `// csharpier-ignore-end` loses its blank lines too,
  as the Stanza rules read it like any other code.
- `ZA0203` removes a kept blank line beside a brace, and `ZA0905` one below a documentation comment.
- No rule puts back the blank lines of a `#pragma warning disable` span or those between groups of members of one kind.
- The step runs `dotnet format analyzers --diagnostics ZA0099` with `StanzaResetBlankLines=true` in its environment,
  which MSBuild reads as a property, so the package's targets add the file that enables `ZA0099` to that step alone.
- No level, preset or rule page names `ZA0099`, and an `.editorconfig` line that sets its severity overrides that file.
- If [`stanza_format_report_only`](options/stanza_format_report_only.md) lists `ZA0099`,
  `--reset` exits with 2 before the first step.
- `--reset` with `--check` is a command-line error, which exits with 2.

## Steps

A write run runs these steps in turn, and leaves out a step with nothing to format:

1. **Local tools**: `dotnet tool restore`, when the run uses CSharpier or `stanza-markup`.
2. **Restore**: `dotnet restore` of the solution, when the run formats a project.
   Each `dotnet format` command of the run, the settle check included, then passes `--no-restore`.
3. **Reset blank lines**: with [`--reset`](#reset), the removal of every blank line but those it keeps.
4. **Analyzers, body shapes aside**: every fix at `--severity info` but the body-shape rules.
5. **IDE style fixes**: the fixes of the IDE style rules at `--severity info`,
   but for [`IDE0130`](Working-with-formatters.md#run-order), whose fix `dotnet format` cannot apply.
   `dotnet format style` can leave a fix for its next run, so the step runs again while it changes a file.
6. **CSharpier** or **Whitespace**: the layout step.
7. **Body shapes**: the body-shape rules, which judge the lines the layout step wrote.
8. **CSharpier again** or **Whitespace again**: the layout step over the bodies the body-shape rules wrote.
   A run leaves it out when no source it selected is compiled by a project.
9. **Analyzers, body shapes aside, again**: the fixes again, which put back the blank lines the layout drops.
   The step runs again while it changes a file.
10. **Markup files**: `stanza-markup format`, when the tool manifest lists it.
11. **Merge markers**: the check that no file has a line that starts with a merge marker.
    An unfiltered `--all` run reads every tracked or untracked file of the repository.
    Any other run reads only the files it selected, so a marker elsewhere does not stop it.
12. **Settle check**: the [check](#check) steps of the tools the run used, **Analyzers**, **IDE style rules**,
    the layout check and **Markup files**, over the files it formatted: the whole solution for `--all` without a path filter,
    and the selected files otherwise.

A step that runs again stops after three passes, and says so when the third still changed a file.
The first command that fails ends the run.

- Two passes can undo each other's change, as `IDE2001` and CSharpier do with an empty block body,
  so the last pass leaves a file that a check fails on.
- The settle check finds such a file. The run then lists each check step that still finds work and its fix, and exits with `1`.
- The settle check costs one extra check pass.
- A merge marker ends a write run at the check that finds it, with exit code `2` and the fix line of the marker step.
- Under CSharpier the marker check also runs before the layout step, and again before the second one when `dotnet format` ran between them,
  because CSharpier fails on the syntax error a marker leaves.
  The last check catches a marker the final analyzer pass wrote.
- An analyzer pass applies every analyzer's fix at `info` or above.
  A project sets a rule whose fix it does not want, such as CA1822 on a public API, to `silent` or `none`,
  or keeps its severity and lists it in [`stanza_format_report_only`](options/stanza_format_report_only.md).
- A diagnostic that no fix can apply, such as CA1041 or the report of a [report-only rule](../Terms.md),
  does not stop a write run: `dotnet format` prints `Unable to fix <ID>. No associated code fix found.` and the run goes on.
- A check fails on such a diagnostic at `info` or above, and so does the settle check of a write run.
- The check prints each report, and the closing lines tell you to fix them by hand or to set the rule's severity below `info`.

## Layout

- `--layout csharpier` runs `dotnet csharpier format`, and needs CSharpier in the tool manifest.
- `--layout whitespace` runs the whitespace pass of `dotnet format`, which lays out the code as `.editorconfig` asks.
- `--layout none` runs the rule passes alone.
- Without `--layout`, a run uses CSharpier when the tool manifest lists it, and the whitespace pass when it does not.
- A run calls CSharpier 1.1 or later, because 1.0 prints a check report in another shape and 0.x lacks the `format` and `check` commands.
  When the layout would be CSharpier, a run refuses an older version in the tool manifest with exit code `2`;
  update it, or pass `--layout whitespace`.
- A check compares each source that `csharpier check` lists through one `csharpier server`, which it starts only for them and ends with the step.
- The tool manifest is the one `dotnet` reads from the solution's directory:
  each tool comes from the nearest `.config/dotnet-tools.json` or `dotnet-tools.json` that lists it,
  searching up the parent directories to a manifest that sets `isRoot` to `true`.
- A manifest that is not valid JSON ends the run with exit code `2`, and the error names the file.

## Shared source

A project compiles a file in a [view](../Terms.md).
`dotnet format` merges the views of a file that several projects compile, and writes an unmerged-change marker where they disagree.

- An MSBuild evaluation of each project reads the files it compiles and its view,
  and a project that targets several frameworks takes one more evaluation for each framework.
- A view holds the target framework, the compilation symbols and the analyzers:
  the package references, the `Analyzer` items and the project references that load an analyzer.
- Two projects of one framework that list different packages are two views, so a rule only one of them loads still runs on a file both compile.
- A selected file that only one project compiles goes through that project.
  If such files span more than two projects, they go through the solution together.
  Only the selected files take part in either case.
- A selected file that several projects compile in one view goes through the solution,
  because one project can suppress a diagnostic that another reports.
- A selected file of more than one view goes through the first project of each view in solution order.
  Projects that share a view can differ in settings outside the view, such as `NoWarn`, so only the first project's settings apply there.
- A run over selected files passes the solution directory as `SolutionDir` to MSBuild and to each `dotnet format` project pass.
  A project can override this environment variable, so a project pass can still differ from a solution pass.
- An unfiltered `--all` run formats single-view files through the solution and other files through the first project of each view.
  Each project pass names only those shared files.
  If the exclusions exceed the command line limit, the solution pass names the single-view files in batches.
- An unfiltered check reads the whole solution.
- `dotnet format` merges the frameworks of a project that targets several, and it writes a marker where they disagree.
- A rule that reports on one framework only, such as CA1822 on `net8.0` but not on `netstandard2.0`, leaves a marker,
  so set it to `silent` or `none` for such a project.
  A marker written anyway ends the run at the marker check.
- A project that targets several frameworks counts as one view, which holds the view of each framework,
  so a symbol or analyzer that one framework alone adds still sets the project apart.
  Its files are those that any framework compiles.

## Check

`--check` writes nothing.
It first restores the local tools and the solution, as a write run does, and then runs these steps:

1. **Analyzers** and **IDE style rules**: `dotnet format` with `--verify-no-changes`.
   **IDE style rules** leaves out `IDE0130` too, which a build still reports at the severity a project sets.
2. **Source layout (CSharpier, blank lines aside)**: a source matches CSharpier's layout but for its line endings
   and any gap of one blank line or none between two lines, and any other file CSharpier formats matches it exactly.
   Under the whitespace layout, **Whitespace** runs `dotnet format whitespace --verify-no-changes`.
3. **Markup files**: `stanza-markup check --strict`, when the tool manifest lists it.
   A finding of that check, a warning that `--strict` raises included, fails the check like another step, and the steps after it still run.
4. **Line endings**: each tracked or untracked file has the ending its `.gitattributes` entry pins.
   An untracked file below `bin` or `obj` is build output, so the step skips it, as the [scope](#scope) does.
5. **Merge markers**: no line of any tracked or untracked file is `<<<<<<<` or `>>>>>>>`, alone or before whitespace,
   the markers of a conflict and of views `dotnet format` could not merge.

A blank line that no Stanza rule writes back therefore passes the source layout check, and a write still removes it.
A file CSharpier cannot parse ends the check with exit code `2`, though `csharpier check` exits with `1` for it too.

## Listed rules

No step applies the fix of a [listed rule](../Terms.md).
The [`stanza_format_report_only`](options/stanza_format_report_only.md) page says how a run reads the list and what a check prints for it.

- A write run adds the list to `--exclude-diagnostics` for the analyzer and IDE style fixes.
  It removes listed body-shape rules from the `--diagnostics` list of **Body shapes** and skips the pass if none remain.
- **Analyzers** and **IDE style rules** exclude the listed IDs too. The markup steps exclude the listed `ZA` IDs from fixes and the strict check.
- Listing a rule leaves [warnings about the run](../markup/Markup-behavior.md#failures-and-warnings) in force.
  For example, malformed XML still fails **Markup files** under `--strict` even when the list includes `ZA2901`.
- The **Listed rules** step prints the findings of the listed analyzer and IDE style rules,
  and **Listed rules (markup files)** those of the listed `ZA` rules in a markup file.
- A report step runs only when a command has something to read.
  Findings pass, but an unexpected exit code ends the run with exit code `2`.
- The markup report step takes the exit code `1` of `stanza-markup` as findings,
  and its exit code `2`, a failed run, ends the run with exit code `2`.
- `dotnet format` prints the findings to standard error, as it does for a failing step,
  and when a command found any, the step ends by saying they do not fail the check.
- The settle check of a write run includes both steps.
- Under CSharpier, a listed rule with a fix whose layout [CSharpier undoes](Working-with-formatters.md#layout-that-csharpier-undoes) ends the run with exit code `2` before its first step.
  For some of those rules it depends on an option, as the option page says.
- `stanza-markup` takes the list as `--exclude-diagnostics <ids>`, and `--diagnostics <ids>` for the report,
  and [its reference](../markup/Markup-command-reference.md#option-values) says what a listed rule of the documentation reprint leaves out.
- The report step shows no clean-up, as the reprint reports as one `ZA2902` finding.

## Exit codes

| Exit code | Meaning |
| --- | --- |
| `0` | The run formatted the files and its settle check passed, or `--check` found nothing to change. A finding of a [listed rule](options/stanza_format_report_only.md) never changes it. |
| `1` | `--check` found a step that would change a file, or a line ending, merge marker, diagnostic or markup finding to fix by hand. The settle check of a write run found a step that would still change a file, or a diagnostic or markup finding to fix by hand. |
| `2` | A write run stopped at a step or found a merge marker, or a command failed rather than finding a change. Git found no repository or refused it, a `--since` ref cannot be compared with, a tool manifest is not valid JSON or pins a CSharpier the run cannot call, or the command line could not be read. The command line combines `--reset` with `--check`. [`stanza_format_report_only`](options/stanza_format_report_only.md) lists a word that is no diagnostic ID, `ZA0099` with [`--reset`](#reset) or, under CSharpier, a rule with a fix whose layout CSharpier undoes. An `.editorconfig` file at or above the solution's directory cannot be read. An `--include` path is missing, lies outside the repository or goes through a link. An `--exclude` pattern is invalid or the solution path below the git root goes through a link. |
| `130` | Ctrl+C or SIGTERM canceled the run, and the command it was running. |

A tool that is killed hard, such as from Task Manager, ends its commands on Windows too.
On Linux and macOS, `kill -9` leaves those commands running, and `dotnet format` may still write files, so end them by hand.

## Output

- Each step prints `==> <title>`.
  A step that runs commands prints each one and what it printed, and a check step prints each file it finds, relative to the repository root.
- A command's standard output goes to standard output and its standard error to standard error.
- A command longer than 400 characters is cut where it is shown.
- A run that leaves out a source it selected prints a `Skipped` line after its first line, naming the first five.
- An error goes to standard error as an `error: <message>` line.
- A write run prints `Checking the formatted files` before its settle check, and `Formatting finished` when the check passes.
  When it fails, an `error: the run did not settle` line lists the steps and the fix of each.
- A failing check lists the steps and suggests a write command for the ones that can fix a file.
  It repeats the path, `--layout` and every `--include` and `--exclude`.
  It keeps `--since <ref>` when given and uses `--all` otherwise.
- When a shell could interpret an argument differently, the check says how to change the original command.
  For example, a shell could expand `$Generated` in an exclusion pattern as a variable.
