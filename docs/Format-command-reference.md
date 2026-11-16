# Format command reference

`stanza-format` formats a solution in the [run order](https://github.com/Nickelony/Stanza/wiki/Working-with-formatters#run-order) the Stanza rules need.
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
                         Checks the whole solution, or the files --since and --include select.
  --since <ref>          Take the files changed since the current branch left <ref>, such as
                         origin/main, and the untracked ones. Scopes --check too. Not with --all.
  --include <path>       Keep each step to this file, or to the files below this directory: the
                         changed ones, or every one with --all or a --check without --since.
                         Resolved from the working directory. May be repeated.
  --layout <name>        What lays out the code between the rule passes: csharpier, whitespace
                         (the whitespace pass of dotnet format) or none. The default is csharpier
                         when the tool manifest lists it, and whitespace when it does not.
  -h, --help             Show this help.
  --version              Show the tool version.
  --                     Read the next argument as the path.

Options in full: https://github.com/Nickelony/Stanza/wiki/Format-command-reference
```

## Option values

- `--layout`, `--since` and `--include` take their value as the next argument or after an equals sign,
  so `--since main` and `--since=main` are the same.
  An option is never the value, so give a value that starts with a dash after an equals sign, such as `--include=-notes.txt`.
- `--layout` and `--since` each take one value: a second use of either is a command-line error, whichever way it is written.
  `--include` may be repeated, as [Include](#include) says.

## Scope

- The default run formats the changed files: those that differ from `HEAD`, and the untracked ones.
  Before the first commit, each file the index holds counts as changed.
- An untracked file below a directory named `bin` or `obj` is build output, so it never counts as changed.
- A changed C# file goes through the projects that compile it, wherever it lies.
  One outside the solution's directory that no project compiles is left out, and a `Skipped` line names it.
- Under CSharpier, it also lays out each changed file of the solution's directory that CSharpier formats,
  such as a project, `.xml` or `.config` file, and a changed source there that no project compiles goes to CSharpier alone.
- `stanza-markup` formats the changed markup files of the solution's directory, when the tool manifest lists it.
  A changed file counts as markup by an extension a profile claims,
  so a file that only a `stanza_markup_profile` entry maps waits for `--all` without `--include`.
- `--all` formats the whole solution, and CSharpier and `stanza-markup` read the files of the solution's directory.
- `--check` checks the whole solution, with or without `--all`, unless `--since` or `--include` scopes it.
- `--since <ref>` swaps the changed files for those [changed since a ref](#since-a-ref), in a check too, and cannot be combined with `--all`.
- `--include <path>` keeps any of these runs to a file or a directory, as [Include](#include) says.
- The `dotnet restore` and `dotnet format` commands run from the root of the git repository that holds the solution.
  The tool commands, `dotnet tool restore`, CSharpier and `stanza-markup`, run from the solution's directory.
- A run writes and reports no file outside the repository,
  though a solution's pass would otherwise format each project it references, such as one in a sibling checkout.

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
  A file that only a `stanza_markup_profile` entry maps goes to no markup step, as in a run that reads the changes.

## Steps

A write run runs these steps in turn, and leaves out a step with nothing to format:

1. **Local tools**: `dotnet tool restore`, when the run uses CSharpier or `stanza-markup`.
2. **Restore**: `dotnet restore` of the solution, when the run formats a project.
   Each `dotnet format` command of the run, the settle check included, then passes `--no-restore`.
3. **Analyzers, body shapes aside**: every fix at `--severity info` but the body-shape rules.
4. **IDE style fixes**: the fixes of the IDE style rules at `--severity info`,
   but for [`IDE0130`](https://github.com/Nickelony/Stanza/wiki/Working-with-formatters#run-order), whose fix `dotnet format` cannot apply.
   `dotnet format style` can leave a fix for its next run, so the step runs again while it changes a file.
5. **CSharpier** or **Whitespace**: the layout step.
6. **Body shapes**: the body-shape rules, which judge the lines the layout step wrote.
7. **CSharpier again** or **Whitespace again**: the layout step over the bodies the body-shape rules wrote.
   A run leaves it out when no source it selected is compiled by a project.
8. **Analyzers, body shapes aside, again**: the fixes again, which put back the blank lines the layout drops.
   The step runs again while it changes a file.
9. **Markup files**: `stanza-markup format`, when the tool manifest lists it.
10. **Merge markers**: the check that no file has a line that starts with a merge marker.
    A run with `--all` and no `--include` reads every tracked or untracked file of the repository,
    and any other run the files it selected, so a marker elsewhere does not stop it.
11. **Settle check**: the [check](#check) steps of the tools the run used, **Analyzers**, **IDE style rules**,
    the layout check and **Markup files**, over the files it formatted: the whole solution for `--all` without `--include`,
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
- An analyzer pass applies every analyzer's fix at `info` or above,
  so a project sets a rule whose fix it does not want, such as CA1822 on a public API, to `silent` or `none`.
- A diagnostic that no fix can apply, such as CA1041 or the report of a [report-only rule](https://github.com/Nickelony/Stanza/wiki/Terms),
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

A project compiles a file in a [view](https://github.com/Nickelony/Stanza/wiki/Terms).
`dotnet format` merges the views of a file that several projects compile, and writes an unmerged-change marker where they disagree.

- An MSBuild evaluation of each project reads the files it compiles and its view,
  and a project that targets several frameworks takes one more evaluation for each framework.
- A view holds the target framework, the compilation symbols and the analyzers:
  the package references, the `Analyzer` items and the project references that load an analyzer.
- Two projects of one framework that list different packages are two views, so a rule only one of them loads still runs on a file both compile.
- A file of one view goes through the solution, in a default run too, so each project that compiles it applies the rules it loads.
- A file of more than one view is held out of the solution's pass and formatted through the first project of each view, in turn.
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

## Exit codes

| Exit code | Meaning |
| --- | --- |
| `0` | The run formatted the files and its settle check passed, or `--check` found nothing to change. |
| `1` | `--check` found a step that would change a file, or a line ending, merge marker, diagnostic or markup finding to fix by hand. The settle check of a write run found a step that would still change a file, or a diagnostic or markup finding to fix by hand. |
| `2` | A write run stopped at a step or found a merge marker, or a command failed rather than finding a change. Git found no repository or refused it, a `--since` ref cannot be compared with, a tool manifest is not valid JSON or pins a CSharpier the run cannot call, or the command line could not be read. An `--include` path is missing, lies outside the repository or goes through a link. |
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
- A check that finds work lists the steps, then the run that fixes each one.
  That run repeats the `--layout` and the path the check was given,
  and writes `--since <ref>` for a check with `--since` and `--all` for any other.
  Each `--include` of the check follows it.
