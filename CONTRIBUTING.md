# Contributing

How to build, test and format the repository, and what a rule, an option or a pull request needs.

## Requirements

- Install the .NET SDK that [`global.json`](dotnet/global.json) names, or a later patch in its feature band, which CI builds with too.
- Install the .NET 8 runtime for the tools and the ordinary test run.
- Install Git and PowerShell. Windows PowerShell 5.1 and PowerShell 7 both run `dotnet/format.ps1` and `verify.ps1`.
- Install [Vale](https://vale.sh/docs/install), which checks the prose of the pages and the comments.
- Install Node.js 24, the version of [`site/.node-version`](site/.node-version), which builds and tests the [`site/`](site/) configurator
  and, as [`js/.node-version`](js/.node-version) says, the [`js/`](js/) packages.
- Install Python 3.10 or later and the [Python development tools](py/README.md#development) to run the default gates or work on [`py/`](py/).
  CI tests Python 3.10 to 3.14.
- Install Rust through rustup, only to work on [`rust/`](rust/), whose `rust-toolchain.toml` pins the toolchain.

## Documentation

- What each product ships is in its readme, beside the product:
  under [`dotnet/src/`](dotnet/src/), in [`js/eslint-plugin/`](js/eslint-plugin/README.md) and [`js/stylelint-config/`](js/stylelint-config/README.md),
  and in [`py/`](py/README.md).
- [`docs/`](docs/) is the reference, read on GitHub, and [its index](docs/README.md) lists the guides of each product.
- Write a doc by [STYLEGUIDE.md](STYLEGUIDE.md), which states the documentation rules and shows them applied.

## Repository layout

Each product has a directory of its own, beside the pages that a user reads under `docs/`.

- `dotnet/` holds the .NET solution and the build files beside it, such as `global.json`, the `Directory.*` files, the NuGet feed settings,
  the CSharpier settings and the tool manifest in `.config/`, so a `dotnet` command runs there.
  [`format.ps1`](#formatting), [`release.ps1`](#releasing) and [`survey.ps1`](dotnet/survey.ps1), which surveys a codebase, sit beside them.
- `dotnet/src/` holds the projects that ship, the markup engine the analyzers and `stanza-markup` share,
  and in `dotnet/src/Shared` the host code the tools compile in.
- `dotnet/tests/` holds the test projects and the analyzer self-check.
- [`dotnet/docs/Architecture.md`](dotnet/docs/Architecture.md) maps the code to each part,
  and [`dotnet/CONVENTIONS.md`](dotnet/CONVENTIONS.md) states the rules the code follows.
- `js/eslint-plugin/` holds [JS Stanza](js/eslint-plugin/README.md), the ESLint plugin that mirrors the gap rules for JavaScript and TypeScript.
  It builds with npm on its own and shares no code with the C# projects; its rule map and quirks are under `js/eslint-plugin/docs/`.
- `js/stylelint-config/` holds [`stylelint-config-stanza`](js/stylelint-config/README.md), the Stylelint config for the blank lines of CSS, SCSS and Emotion templates.
  Its lint and format commands load the built plugin. The [Stylelint gate](js/stylelint-config/README.md#development) builds it first.
- `js/` itself holds the Node.js version and the git settings that the packages under it share.
- `py/` holds [Python Stanza](py/README.md), the tool and flake8 plugin that mirror the gap rules for Python and name the arguments of its calls.
  It builds with pip on its own and shares no code with the C# projects; its rule map, quirks and architecture are under `py/docs/`.
- `rust/` holds a Cargo workspace with Stanza for Rust and Stanza for Lua, which have user docs under `docs/rust/` and `docs/lua/` and no release yet.
  It builds with Cargo on its own and shares no code with the other projects; [`rust/docs/Architecture.md`](rust/docs/Architecture.md) maps its crates.
- `site/` holds the rule configurator, a static page that the [Pages workflow](.github/workflows/pages.yml) publishes.
  Its build reads the rule pages, the option pages and a few other files, so it keeps no list of rules;
  [its readme](site/README.md) lists every file it reads.
- `docs/` holds the guides, the rule pages and the option pages, under `csharp/`, `markup/`, `js/`, `js/stylelint/`, `python/`, `rust/` and `lua/`.
- A rule's page is `docs/csharp/rules/<id>-<title>.md`, or `docs/markup/rules/<id>-<title>.md` for a markup rule;
  a code no descriptor backs has its page under `docs/markup/tool/`.
- `assets/icons/` holds the logos, which the NuGet packages, the configurator and the [readme](README.md) show.
- `.github/` holds the workflows, the setup action and the scripts they share, and the issue and pull request templates.
- The root holds what every product shares: the readme, this guide, the style guide, the changelog, `verify.ps1`,
  `.editorconfig` and the Vale settings.

## Formatting

[`format.ps1`](dotnet/format.ps1) owns the layout of this repository.
It builds [`stanza-format`](docs/csharp/Format-command-reference.md) from its project, which builds the Stanza analyzers in Debug for `dotnet format` to load,
and runs it over the solution, then runs `stanza-markup`, built the same way, over the markup files.
With no switch it formats the files git reports as changed, as the [command reference](docs/csharp/Format-command-reference.md#scope) says, and every markup file:

```powershell
./dotnet/format.ps1            # write the changes, the changed files and every markup file
./dotnet/format.ps1 -All       # write the changes, whole solution
./dotnet/format.ps1 -Check     # report only, whole solution, exit non-zero when something is off
```

JSON, `.editorconfig` and Markdown are hand-kept:
no formatter rewrites them, but `-Check` checks their line endings. CI runs `-Check`.

## Verification

Run [`verify.ps1`](verify.ps1) before you open a pull request.
It follows the order in its help and stops at the first failed gate.
It compares the checkout before and after the run, including local edits and untracked files that Git sees.
A change fails the run and stays on disk. GitHub Actions also requires a clean start.

```powershell
./dotnet/format.ps1               # write the layout first, which the gates would report
./verify.ps1                      # the default gates
./verify.ps1 -Only dotnet,format  # the named parts
./verify.ps1 -Only rust           # the Rust gates, which need cargo
Get-Help ./verify.ps1 -Detailed   # the parts and the switches
```

- The workflows run the shared gates through `-Only`.
  A change to `verify.ps1` runs CI and the JS, Pages, Python, Rust and Prose workflows.
  A pull request that changes it also runs the Survey workflow.
- A narrower command is fine while a change is in progress; CI still runs its gates before the pull request can merge.
- CI and `verify.ps1` build, test and pack in Release so that the tested assemblies are the packed ones.
  A plain `dotnet build` and `dotnet test` use Debug, which enables debug assertions.
  The [package tests](#packages-and-roslyn) run after the pack, outside the solution test run.
- The build is warning-free by policy (`TreatWarningsAsErrors` in `dotnet/Directory.Build.props`),
  except for the NuGet audit codes NU1900 to NU1904, so a new advisory or an unreachable feed fails no build.
- The release gate restores the solution with `-p:StanzaAuditStrict=true`, which turns the audit codes into errors.
  The Dependabot security alerts read the packages the projects name and not their transitive packages,
  so an advisory on a transitive package surfaces only in the audit.
- `dotnet/format.ps1` restores the pinned CSharpier itself.
- `.vale.ini` skips the installed packages, the build output and the tool caches of `js/` and `py/`,
  so a plain `vale .` also passes in a checkout that has built them.
- The `Repository` guards read the pages, the readmes and the release rows, so they need a full checkout.
- The .NET build reads no page or readme, but the site build does, as the [site readme](site/README.md#what-the-build-reads) lists,
  so run Vale and the `Repository` filter after editing one:
  `dotnet test Nickelony.Stanza.slnx --filter TestCategory=Repository` in `dotnet/`.
- `release.ps1`, the changelog check and the release notes meet the real `CHANGELOG.md` only at a release,
  so CI tests their changelog steps on fixtures.
  - [`Test-ReleaseScripts.ps1`](.github/scripts/Test-ReleaseScripts.ps1) turns each changelog of [`fixtures/changelog`](.github/scripts/fixtures/changelog) into its expected release,
    and reads the expected notes from each released one.
  - Run it after you change a script or the shape of `CHANGELOG.md`;
    it runs `release.ps1` only in a throwaway git repository under the temp directory.
  - The scripts and the workflow find a version's heading with the one pattern of
    [`Get-ChangelogHeadingPattern.ps1`](.github/scripts/Get-ChangelogHeadingPattern.ps1) or [`Get-TrackingHeadingPattern.ps1`](.github/scripts/Get-TrackingHeadingPattern.ps1),
    so a heading that one accepts is accepted by all.
- `./verify.ps1 -Only release` runs the changelog fixtures and [tests the gate script](.github/scripts/Test-VerifyScript.ps1)
  on a temporary checkout.
- [`Test-SurveyScript.ps1`](.github/scripts/Test-SurveyScript.ps1) tests [`survey.ps1`](dotnet/survey.ps1) on fixtures: it packs the analyzers into a temporary feed,
  surveys fixture solutions and checks a fixture repository, and removes what it made.
  Run the fixtures alone with `./verify.ps1 -Only survey`.
- On Windows, the workflow also runs `./.github/scripts/Test-SurveyScript.ps1 -UnitOnly`
  under Windows PowerShell 5.1 and PowerShell 7 to check path handling without building the tools.
- The [Survey workflow](.github/workflows/survey.yml) tests pull requests that touch the paths it lists,
  including the survey script, every C# file under `dotnet/src/Nickelony.Stanza.Analyzers/` and the site's survey reader.
- The script copies the [pair table](docs/csharp/Which-rule-owns-which-gap.md#pairs-and-their-default-halves) because it runs from a user's directory.
  `SurveyPairTableGuardTests` is a `Repository` guard that fails when the copy and the page differ.
  A pull request that changes either file runs the guard through [CI](.github/workflows/ci.yml).
- Give each setting that picks a variant a row in the script's variant table.
  Mark it `alone` if another setting changes which gaps its rules judge.
  `SurveyVariantTableGuardTests` checks each default, value and rule against the option page.
- `./verify.ps1 -Only dotnet -Soak 200` builds, tests, then runs `TestCategory=Soak|TestCategory=RuleStates` with `STANZA_SOAK_SEEDS` set to 200.
  Each category needs a passing test, and neither allows skips. The seeded tests use the count.
  The rule matrices run every combination once, and the truncation test cuts every fixture at every offset.
- Each `RuleStates` row names the enabled rules of its set and takes one line ending.
  The sample covers every combination of any three rules and isolates each pair, deferral and read.
  It also runs each reader with the neighbors it consults together. Each row has the ordinary test timeout.
- A soak test starts at a base seed of its own, and `STANZA_SOAK_SEED_OFFSET` moves the first seed that far,
  so a run with a new offset meets seeds no earlier run did; a run without it stays deterministic.
- A failed seed is printed as `seed <n>`, so to repeat it set the count to 1 and `STANZA_SOAK_FIRST_SEED` to `n`,
  which starts at that seed whatever the base of the test and beats the offset.
- The fix-loop fuzz runs only in the soak.
  `SoakRun` allows five minutes plus one per seed for that loop.

### Workflows

- On a pull request and a push to `main`, [CI](.github/workflows/ci.yml) builds and tests the .NET side on Linux,
  checks skips, packages, formatting and markup, and tests the release scripts.
  If a failed step leaves changes behind, the format check still runs and reports the dirty checkout.
- When a push to `main` triggers CI, a separate [Linux job](.github/workflows/matrix.yml) runs the `Matrix` category.
  The release gate runs the same job.
  Run `./verify.ps1 -Only matrix` for that job or `./verify.ps1 -Only dotnet` for the other solution tests.
  The default run includes both.
  The release gate checks formatting on Linux alone.
- Set the repository variable `STANZA_MATRIX_SOAK` to `true` to run every `RuleStates` combination on Sundays.
  Run `./verify.ps1 -Only rule-states` to repeat the scheduled run, which leaves out the seeded tests.
- CI skips a change that touches only the code of `js/`, `py/`, `rust/` or `site/`,
  whose own workflows [Site](#site), [JS and Python](#js-and-python) and [Rust](#rust) name.
  It still runs on the few site sources that the Repository guards read, which its path filter names.
- [Prose](.github/workflows/prose.yml) runs Vale on every pull request and push to `main` but one that changes only an npm, pip or Cargo manifest or lockfile,
  as their dependency updates do.
- The [release gate](.github/workflows/verify.yml) adds Windows and macOS, the newest Roslyn, package smoke tests,
  the Roslyn and .NET 8 floors and the strict audit. It always runs the survey fixtures.
  It runs before a release publishes, and on demand from the Actions tab, as the [release steps](#releasing) ask.

### Skipped tests

- A test that its environment stops, such as one that needs a file link the machine cannot make, ends `Inconclusive` and leaves a local run green,
  but CI fails any skip that a test does not state as a design.
- A test that is meant to skip states it through `ExpectedSkip.Skip`, or through `[OSCondition]` outside `Analyzers.Tests`,
  as [`Assert-ExpectedSkips.ps1`](.github/scripts/Assert-ExpectedSkips.ps1) checks and [T6](dotnet/CONVENTIONS.md#tests) says.
  `./verify.ps1 -Only dotnet` runs that check as CI does.
  To check another run, give it `--logger trx --results-directory <directory>` and pass that directory as `-Results`.
- The analyzer assembly cleanup checks each rule's fixtures after a full run or one that leaves out only `Matrix`.
  The `dotnet` and `roslyn` parts of `verify.ps1` require its verdict.
  A filter that omits other tests, such as one that runs `Matrix` alone, skips this check.
- To require a verdict, pass `--environment "STANZA_RULE_COVERAGE_RESULTS=<absolute directory>"` to `dotnet test`.
  Use a fresh results directory and pass it to [`Assert-RuleCoverage.ps1`](.github/scripts/Assert-RuleCoverage.ps1) as `-Results`.
  The script requires `rule-coverage.txt` to say how many harness runs the guard judged.
  If the guard skips the check, that file names the first unfinished test.

### Packages and Roslyn

- Run `./verify.ps1 -Only pack` to build in Release, pack once into `dotnet/artifacts` and check the packages.
  To check an existing pack from that build, run `../.github/scripts/Test-Packages.ps1 -Directory <path>` from `dotnet/`.
- [Test-Packages.ps1](.github/scripts/Test-Packages.ps1) checks the package set and runs the package tests against that directory.
  The tests inspect the files and metadata and build consumers from the packed analyzer.
  The release gate runs `./verify.ps1 -Only dotnet,pack -Rebuild -Version <x.y.z>` on Windows
  to test and pack the same build before it uploads the packages.
- Add the ID of a new package to [`package-ids.txt`](.github/scripts/package-ids.txt),
  which the pack step, the publish job and the `Repository` guards read, and give each issue form's product dropdown an option for it.
- `./verify.ps1 -Only roslyn` sets `StanzaNewestRoslyn` and runs the analyzer tests outside `Matrix` on .NET 10 for System.Composition support.
  [Find-NewestRoslyn.ps1](.github/scripts/Find-NewestRoslyn.ps1) asks nuget.org for the newest listed stable versions
  of Microsoft.CodeAnalysis.CSharp and System.Composition.
  The gate fails if either lookup fails.
- Add `-PinnedRoslyn` to run the same tests on .NET 10 with the versions in [Directory.Packages.props](dotnet/Directory.Packages.props).

### Column widths

Every width rule counts columns as the pinned CSharpier does, through `TextColumns` in `Markup.Core`,
which reads the wide code units from `TextWidthTable.cs` beside it.

The table is generated, so never edit it by hand: when `dotnet/.config/dotnet-tools.json` pins another CSharpier,
run [`Update-TextWidths.ps1`](.github/scripts/Update-TextWidths.ps1), which asks that CSharpier for the width of each code unit,
and commit the table with the CSharpier version in the message.
`ColumnCountGuardTests` runs the pinned CSharpier on lines at its print width and one column past it, so a table that has drifted fails there.

### Site

- The [Pages workflow](.github/workflows/pages.yml) runs `./verify.ps1 -Only site` on a change to `site/` or a file the build or lint reads.
  It builds JS Stanza and installs the packages of the Stylelint config first.
- `npm run format` writes the changes that `npm run format:check` reports;
  [the site readme](site/README.md) says what the formatter and the linter require.
- The site tests read the pages, so a page the site cannot parse fails them.
  The Pages workflow runs the same steps on a pull request.

### JS and Python

- The [JS workflow](.github/workflows/js.yml) runs `./verify.ps1 -Only js,stylelint` on a change under [`js/`](js/),
  to the pages of `docs/js` or to the rule pages of `docs/csharp` and `docs/markup` that the tests read.
  The Stylelint config loads the built plugin for its lint, so `-Only stylelint` also builds the plugin.
- Stanza keeps the last word over Prettier in the repository's own JS, as it does over Ruff in its Python.
- `npm run format` in each package that has a `format:check` runs [`js/format.mjs`](js/format.mjs):
  Prettier, then the Stanza fix, `eslint --fix --fix-type layout` or `oxlint --fix`,
  round after round until the text settles.
- `npm run format:check` runs the same rounds on a copy in a temporary directory,
  and exits with 1 on a file they change or that does not settle,
  so Prettier still checks quotes, indentation and wrapping.
- The copy links the package's siblings, `node_modules` and `dist`, so it loads what the package loads,
  and no ignore file of the repository hides it.
  The script removes the copy as it exits, but an interrupt can leave it behind.
- The script exits with 2 when a tool is missing or Prettier fails,
  and when the fix exits with anything but 0, or 1 with findings left.
- Both linters exit with 1 for some failures, so the script asks the fix for JSON and reads the report.
  It fails on no JSON and on a report of no file read.
- A message without a rule fails the run too:
  a plugin that threw under oxlint, or under ESLint a file that did not parse or an unused disable directive.
- The fix runs `eslint` or `oxlint` by that bare name, and does not set its own format,
  `--silent`, which empties the report, or `--fix-dry-run`; any other fix command exits with 2.
- The script clears the color, CI and agent variables the tools choose their output by.
- On a push to `main` and on demand, the `eslint-10` job installs the newer ESLint major of the peer range.
  It runs `./verify.ps1 -Only js-compat` alone to keep that version in place.
- The pack smoke job builds the plugin with `-Only js-build` and tests the tarballs with the newest ESLint and Stylelint.
  It also tests the plugin alone on its minimum Node.js version and the plugin with the Stylelint config on the config's minimum.
- ESLint checks a TypeScript file and Stylelint, where installed, checks an SCSS file.
  Each linter must report a missing blank line, fix it and pass on the next run.
- The `eslint-10` and pack smoke jobs install the newest release of a range, which could fail a pull request that changed nothing,
  so a pull request skips them.
- The [Python workflow](.github/workflows/py.yml) tests a change under [`py/`](py/) on Python 3.10 to 3.14.
  It also runs on changes to the Python pages and the C# and JS rule pages the tests read.
- Each Python job installs the wheel and checks `stanza-py` and the opt-in flake8 plugin outside the checkout.
  The job summary gives the time the Python gate took, excluding setup and the wheel checks.
- After [installing the development tools](py/README.md#development), run `./verify.ps1 -Only python` at the root.
  It looks for `py/.venv` first, then `python` on the path. Pass `-Python` to pick another interpreter.
- [`py/metadata.json`](py/metadata.json) holds the keys, defaults, bounds, words and rule registrations that the configurator site reads.
  After a change to an option, a default, a bound or a rule registration,
  run `python -m nickelony_stanza.metadata --write` in `py/`;
  a Python test fails until the committed file equals what the tool reports.
- The `dev` extra of [`py/pyproject.toml`](py/pyproject.toml) pins each tool, so a new release cannot fail a CI leg; the comment there says why flake8 has two pins.
  To bump a pin, change it, run `pip install -e ".[dev]"` in a new virtual environment, run the Python gate, and fix what the new version reports.
- Each product has its own changelog and release tag, as [the other products](#the-other-products) says.

### Rust

- The [Rust workflow](.github/workflows/rust.yml) runs `./verify.ps1 -Only rust` on a change under [`rust/`](rust/).
  The default run leaves out this part so a machine without Rust passes.
  In `rust/`, `cargo fmt` writes the changes that the gate reports.
- Dependabot keeps the pin of [`rust/rust-toolchain.toml`](rust/rust-toolchain.toml) current with a monthly `rust-toolchain` entry, as it does `global.json`.
- CI installs the StyLua version it pins in `STANZA_STYLUA_VERSION` and requires it for the Lua formatter tests.
  On Unix, the tests use stand-ins alone if the variable is unset and StyLua is missing.
- Set `STANZA_RUST_CORPUS` or `STANZA_LUA_CORPUS` to a directory to check it alongside the fixtures.
  At least one file must parse and every file that parses must round trip byte for byte.
  A syntax error fails the Rust test. The Lua test counts refused files separately and skips them.
- `STANZA_WRITE_METADATA=1 cargo test -p stanza-rust --test metadata` rewrites `crates/stanza-rust/metadata.json`,
  and the same command with `stanza-lua` rewrites its file.
  Run it after a change to a rule, a level, a key or a default, because a test holds the stored file equal to the live output.
  `stanza-rs metadata --write FILE` writes the same JSON.

## Survey script

[`dotnet/survey.ps1`](dotnet/survey.ps1) surveys a C# codebase for the configurator and checks the proposal that follows; its help says how each mode works.

- `survey.ps1 -Solution <path>` writes `stanza-survey.json` beside the solution.
  - The survey sets `GeneratePackageOnBuild=false` to skip automatic packing.
    If a project uses `TreatAsLocalProperty` to turn packing back on, the survey stops before compiling it.
  - The survey builds in a temporary directory. If a project redirects output elsewhere, remove the override for the reported path.
    Check directories and files such as `DocumentationFile`, `PdbFile` and `ProjectRuntimeConfigDevFilePath`.
    The survey cannot check arbitrary writes by custom targets.
  - The survey replaces an existing report without changing other hard links to it.
    A symbolic link in its place stops the write.
  - A rule that configuration or `NoWarn` turns off in a project, wholly or in part, is left out with its partner.
    The script reads this from the error logs of its own builds, and names the project.
  - A `#pragma` or a `SuppressMessage` in the source leaves the rule in, because its findings stay in the log and count.
  - If .NET SDK 10.0.404 reports `Unexpected value 'Default'` while writing SARIF 2.1,
    check `.editorconfig` for a setting such as `dotnet_diagnostic.ZA0198.severity = default`.
    Try another SDK or an explicit severity that matches your intent.
    The survey needs the log to tell which rules ran.
  - The file and line counts cover the files the analyzers read, as [`ZA1103`](docs/csharp/rules/ZA1103-Report-the-survey-counts.md) names them,
    so a generated file, a file the report skips and a file that no project compiles are left out, and so are their findings.
  - Where the configuration turns `ZA1103` or `stanza_survey` off for some files, the script warns and names the project.
  - A setting that picks a variant, such as `stanza_region_padding`, has a half for each of its values, which builds after the first two measure.
    The file also holds the counts of the rules it changes under each value, which the proposal uses once it takes the value.
  - A key whose rule is off is left out, as that rule is.
    A key that the `.editorconfig` of the codebase sets counts no place, so the proposal writes no line for it, and the visitor keeps their own.
  - Two keys that change one rule never share a build. A key marked `alone` gets a separate build for each non-default value.
    For example, changing base call spacing could hand a gap to the return rule even when the project fixes [`stanza_return_gaps`](docs/csharp/options/stanza_return_gaps.md).
- `survey.ps1 -Check -Proposal <file>` runs `stanza-format --all` in a git worktree, first at level `none` and then with the proposal,
  and prints the lines one fix run would change.
  - `-Solution <path>` names the solution `stanza-format` runs on, and `-StanzaFormat` names the command that runs it.
    Without that command, the check looks for `stanza-format` on the path, then in tool manifests from the run directory up to the worktree root.
    A manifest with `isRoot` set to `true` stops the search.
  - If another package claims `stanza-format`, the check stops before restoring tools. Use `-StanzaFormat` to select the formatter.
  - Run the check from a directory present in `HEAD`. An ignored directory may exist only in your checkout.
    The check skips Git hooks when it creates the detached worktree and commits the two runs.
    If Git cannot remove the worktree afterwards, the check prints its path.
  - Commit changes to source, project and settings files first. A staged rename counts if either name matches.
  - The result adds the lines Git reports as inserted and deleted. A binary file counts as one file and contributes no lines.
  - `-Level` and `-Formatter` take the values of the `StanzaLevel` and `StanzaFormatter` properties of the package,
    because a proposal holds those two choices in MSBuild properties and not in its `.editorconfig`.
    Without them the run keeps the level and formatter the projects set.
  - Both runs set their level and formatter in a targets file that the SDK imports after a `Directory.Build.targets`,
    through `CustomAfterDirectoryBuildTargets`, so a setting of that file cannot undo them.
- `CustomAfterDirectoryBuildTargets` holds one file and chains nothing.
  Both modes stop if evaluation fails or a project they check sets the property for any target framework.
  - The survey checks with its build properties, including `RunAnalyzers=true`.
    The proposal check uses the project's own settings.
  - Both check the project you name or the projects the solution lists.
    With neither argument, the proposal check looks for solutions in the current directory, then for project files if it finds none.
  - Neither preflight check follows project references, though the build can.
    Check unlisted projects for `CustomAfterDirectoryBuildTargets` yourself.

## Releasing

Each language releases on its own schedule and tag. This section is for the C# packages,
and [the other products](#the-other-products) covers the rest.

A release is a tag, which the [release workflow](.github/workflows/release.yml) verifies, packs and publishes.

The workflow needs this setup, which lives outside the repository:

- A GitHub environment named `release` that requires a reviewer, so the publish job waits for approval.
- A secret `NUGET_USER` in that environment, the nuget.org user name that the login step reads.
- A trusted publishing policy on nuget.org for each ID in [`package-ids.txt`](.github/scripts/package-ids.txt), naming the `release` environment,
  so the publish job holds no long-lived key.
- A policy for a new ID before the first tag that packs it,
  because the login step trades the OIDC token of the run for an API key that lasts an hour.

Release in this order:

1. Run `./dotnet/release.ps1 -Version <x.y.z>` on a clean working tree, which commits and tags nothing.
   - For a stable release with no analyzer rule changes, pass `-AllowNoRules` to accept an empty rule table.
   - It moves the rule rows of `AnalyzerReleases.Unshipped.md` into a `## Release <x.y.z>` section of `AnalyzerReleases.Shipped.md`.
   - It retitles `## [Unreleased]` in `CHANGELOG.md` with the version and the date, and opens an empty `## [Unreleased]` heading above it.
   - It writes the link references at the bottom of `CHANGELOG.md`:
     `[<x.y.z>]` links its compare range, or its release tag for the first release, and `[Unreleased]` links `compare/v<x.y.z>...HEAD`.
   - The version section needs notes even if the heading already exists.
     If only subheadings, link references and whitespace remain, the script restores the changelog and both tracking files.
   - A prerelease such as `1.0.0-rc.1` leaves the two release tracking files alone.
     Numeric version components and numeric prerelease identifiers take no leading zeros.
   - To override today's date, pass `-Date yyyy-MM-dd`.
     If the version heading already exists, the script checks its date before writing the tracking files.
     The release workflow also checks the date before reading the notes.
2. Review the diff, commit it and merge it to `main`, because the workflow refuses a tag that is not an ancestor of `origin/main`.
3. Run `./verify.ps1 -Only audit`, then start the [Release gate](.github/workflows/verify.yml) on `main` from the Actions tab.
   Set `version` to the exact version from step 1, including any prerelease suffix, without the leading `v`.
   Set `cache` to `false` for a fresh restore and wait for both checks to pass.
   - An advisory with a fixed version takes a package update on `main`.
   - An advisory with no fixed version yet takes a `<NuGetAuditSuppress>` item in `dotnet/Directory.Build.props` that names its URL.
   - `NU1900` means the vulnerability data could not be fetched, so rerun what failed.
4. Push the tag `v<x.y.z>`.

The workflow first checks the tag against `main`, the changelog and, for a stable version, the release tracking file.
It then runs the [release gate](.github/workflows/verify.yml) on a fresh restore.

After the reviewer approves, the workflow publishes the packages that the gate built and checked,
and then creates the GitHub release from the changelog section.
Each push skips a file already on nuget.org, so rerunning the failed publish job finishes a partial publish.

The release gate includes the `newest-roslyn` job, which takes the newest Roslyn on nuget.org, and the strict audit,
so a new Roslyn or a new advisory can fail a release that changed nothing.
Such a failure publishes nothing: fix it on `main` and release the next patch version, rather than moving the tag.

The [Pages workflow](.github/workflows/pages.yml) publishes the site on each push to `main` that changes what the site reads.
[The site readme](site/README.md) names the one-time repository setting its first deployment needs.

### The other products

The [package release workflow](.github/workflows/release-packages.yml) runs on these tags.
[`Get-PackageRelease.ps1`](.github/scripts/Get-PackageRelease.ps1) checks the version and the changelog that the tag names.

| Tag | Version in | Changelog | Publishes |
| --- | --- | --- | --- |
| `js-v<x.y.z>` | `package.json` of each package, at one version | [JS](js/CHANGELOG.md) | `eslint-plugin-stanza` and `stylelint-config-stanza` on npm |
| `py-v<x.y.z>` | `__version__` in `py/src/nickelony_stanza/__init__.py` | [Python](py/CHANGELOG.md) | `nickelony-stanza` on PyPI |
| `rust-v<x.y.z>` | `rust/crates/stanza-rust/Cargo.toml` | [Rust](rust/crates/stanza-rust/CHANGELOG.md) | `stanza-rs` for five platforms on GitHub |
| `lua-v<x.y.z>` | `rust/crates/stanza-lua/Cargo.toml` | [Lua](rust/crates/stanza-lua/CHANGELOG.md) | `stanza-lua` for five platforms on GitHub |

The setup outside the repository is the `release` environment above and a trusted publisher for each registry package.
Each publisher names `release-packages.yml` and the `release` environment.

- PyPI takes a pending publisher before the project exists, but reserves the name only at the first publish.
- npm sets a publisher only on a package that exists, so publish the first version of each npm package by hand
  with `npm publish --access public --tag next`, in the directory of the package and after `npm ci`.
  The workflow skips a version that is already on npm and still creates the GitHub release.
- An npm publisher [expires](https://docs.npmjs.com/trusted-publishers) when its first publish does not succeed within two days,
  so create it on the day you push the tag of the second version.
  Allow `npm publish` in it, because a new publisher allows only `npm stage publish`.

Release in this order:

1. Set the version, and for Python write a prerelease such as `1.0.0-rc.1` as `1.0.0rc1`.
   For a tool in `rust/`, run `cargo build` so the lock file takes the version too.
   In an npm package that has another version, run `npm version --no-git-tag-version <x.y.z>`.
   Then run `npm install --package-lock-only` in `site/`, whose lock file records it too.
2. Give the changelog a `## [<x.y.z>] - <yyyy-MM-dd>` heading below an empty `## [Unreleased]`, and the link references of both.
   They are shaped as in the C# changelog, with the prefix of the tag in place of `v`.
3. Before the first release, remove what keeps a package off its registry:
   `"private": true` from each `package.json`, or the `Private :: Do Not Upload` classifier from `py/pyproject.toml`.
   Then update the install steps of the product's readme or its Editor and CI page.
4. Merge to `main`, wait for its workflow to pass, and push the tag.

The shared crate `stanza-core` is built into both tools and is not published, so a change to it needs a release of each tool it affects.
Each archive carries the notices of what it is built with.
`THIRD-PARTY.txt` names each crate, its license and its source, and holds the license files of the crates.
`RUST-LIBRARY.html` is the notice file of the Rust standard library.

To try the builds of a Rust or Lua release without a tag, run the workflow by hand and choose the product.
It builds and packs the version on the chosen branch for every platform, and publishes nothing.

### What a 1.x release may change

Levels may grow in a minor release: a new rule may join the `recommended` or `stanza` level.
An experimental key, whose page opens with **Experimental.**, may change its name, its values and what it reports,
as `stanza_survey` and the report of `ZA1103` may.
A team that builds with warnings as errors and raises `StanzaSeverity` pins the package version, and reads the changelog before it moves it.

## Adding or changing a rule

A new rule takes the next free number for its subject.
A [readme](dotnet/src/Nickelony.Stanza.Analyzers/README.md#rules) family can share an ID range with another family.

| Range | Holds |
| --- | --- |
| `ZA0xxx` | The C# rules with a fix, with comments last in `ZA09xx`; `ZA07xx` holds the attributes and `ZA08xx` stays unused, because `ZA38xx` holds the Python-only rules |
| `ZA01xx` | The delimited lists, each list in its own tens |
| `ZA1xxx` | The extension of the C# range, where `ZA10xx` holds the limits and `ZA11xx` the checks of the configuration and, in `ZA1103`, the experimental survey report, which have no fix |
| `ZA2xxx` | The markup rules, which `stanza-markup` shares, and in `ZA29xx` the codes of that tool alone |
| `ZA3xxx` | The Python rules of `py/`, which that tool owns and the steps below leave out: a mirrored rule takes the code of its `ZA0xxx` counterpart plus 3000, and `ZA38xx` holds those with no C# counterpart |

- In `ZA00xx`, a rule that adds a blank line takes a number below `ZA0051`, and one that removes blank lines takes one from `ZA0051`.
- In `ZA06xx`, a rule that simplifies a statement takes a number below `ZA0651`, and one that sets the style of an expression takes one from `ZA0651`.
- In `ZA09xx`, a rule of documentation comments takes a number below `ZA0951`, and one of plain comments takes one from `ZA0951`.
- Within a list's tens in `ZA01xx`, the last digit means the same:
  1 separates a multi-line element, 2 keeps multi-line elements together and 3 keeps single-line elements together.
  `ZA0196` and `ZA0197` add and remove the trailing comma of a pattern, and `ZA0198` and `ZA0199` do the same for other lists.
- Past `ZA11xx`, the digit of the hundreds holds, so `ZA12xx` continues `ZA02xx`.

1. Set the rule's [level](docs/csharp/Presets.md) in [levels.txt](dotnet/src/Nickelony.Stanza.Analyzers.Package/levels.txt) first.
   MSBuild adds no preset file at the default settings, so the descriptors must give the same result.
   - Use `Info` for the descriptor's severity.
     Set `isEnabledByDefault` to `true` for `minimal` and `recommended`, or `false` for `stanza` and `opt-in`.
     The release row says `Info` for an enabled rule and `Disabled` otherwise.
   - Leave markup rules out of the table. They ship off at `Info` and their readme rows say `No level`.
   - Leave configuration checks out too. They ship on at `Warning`, except for the survey report, which ships on at `Info`.
     Their readme rows say `Every level`.
2. Add the `DiagnosticDescriptor` to `DiagnosticDescriptors` and the analyzer to its rule family's directory;
   the ID must not already be in use.
   - A rule `stanza-markup` also applies declares its ID and message in `dotnet/src/Nickelony.Stanza.Markup.Core/MarkupDiagnostics.cs`,
     which `DiagnosticDescriptors` reads.
     Its behavior lives in the engine, with any key it reads in `OptionKeys`,
     and it needs parity tests in `dotnet/tests/Nickelony.Stanza.Markup.Tests/*ParityTests`.
   - A rule whose pair, gap fix, node kinds, deferrals or reads shared code reads is also an entry in `StanzaRules`, and so is a rule another names.
   - Add each new pair to the [pair table](docs/csharp/Which-rule-owns-which-gap.md#pairs-and-their-default-halves).
     If both IDs appear in [levels.txt](dotnet/src/Nickelony.Stanza.Analyzers.Package/levels.txt), copy the pair to `dotnet/survey.ps1` in the same order.
     [Verification](#verification) explains how the guard checks the copy.
   - Follow [Gap ownership](dotnet/docs/Architecture.md#gap-ownership) when rules share a gap or a construct.
     List a rule this one defers to in `DefersTo` and read it through `GetDeferral`.
     List one it only reads in `Reads` and use `GetReadRule`.
   - For a new run family, add its name to `RunFamily` and its row to `StanzaRules.RunRules` in priority order, earliest first.
     Use `BuildRunRule` for its entry. The earlier families become deferrals, and the rules that defer to all runs pick it up too.
   - If the new family changes how another reads a run, include it in the later rules that `BuildRunRule` reads.
     Check `s_runRulesLeftOut` in `RuleRegistryTests` for the reads that stay out.
3. Add the rule's page at `docs/csharp/rules/<id>-<title>.md`, headed `# <id> - <title>`.
   In the [analyzer readme](dotnet/src/Nickelony.Stanza.Analyzers/README.md), add its row to the rule table,
   with the value from step 1 in **Level** and the descriptor's default in **Ships as**.
   - For a rule that joins `recommended`, link the published C# convention on its page and say which formatter writes that layout.
     Name the cases where the formatter leaves the choice to the author.
   - Give the row a gap text no other row repeats. Lead with Adds or Removes for a rule that changes a blank line.
   - A markup rule's page goes under `docs/markup/rules` instead.
   - Put the row in ID order under its `###` category and `####` family.
     The category heading drops the descriptor's `Stanza.` prefix.
     For example, put the trailing comma rules under **Style** and the gaps between list elements under **Layout**.
   - The gap text links the rule on the configurator, as `https://nickelony.github.io/Stanza/#sel=<id>`, or under `markup/` for a markup rule.
   - The site reads the headings in order and shows each group as category and family.
     Keep `GetFamily` in `RuleDocumentationGuardTests` in step with the ranges each family holds.
   - The [site](site/README.md) lists the rule from its page and this row, so it needs no step of its own;
     its tests fail when the page and the row disagree on the tier.
4. Add the rule's row to `dotnet/src/Nickelony.Stanza.Analyzers/AnalyzerReleases.Unshipped.md` in the shape the release-tracking analyzers read;
   a rule with no row is a build error.
   - For a change to a released rule's severity, add a row under `### Changed Rules` and leave the shipped rows alone.
   - `RuleDocumentationGuardTests` checks the category and severity of the latest tracking row
     and the readme against the descriptor.
5. Give the rule exactly one code fix in the `Nickelony.Stanza.Analyzers.CodeFixes` project, unless the rule only reports.
   A rule whose `StanzaRules` entry carries a `GapFix` gets its fix from `BlankLineCodeFixProvider` and needs no provider row;
   every other rule takes a `FixTable` row in the provider named for its directory.
   - A rule that only reports takes no fix and is listed in `TestRuleSets.ReportOnly`, which the test harness and `RuleRegistryTests` read.
   - Its readme gap text opens with Reports, its fixtures drive it with `ReportAsync`, and its page shows a rewrite by hand as the After block.
6. Add fixtures to `<Stem>Tests.cs`, the analyzer's name without its suffix, in its family's test directory:
   one the rule fires on and one it stays quiet on, each driving the rule's own analyzer type.
   A test of two rules goes in the family file of that directory, such as `ArgumentFamilyTests`.
7. Add the rule's row to `RuleSpanTests`, which `EveryRuleHasARow` requires.
8. Give a new set of sibling rules, a separating rule with its multi-line and single-line tight rules, a row in `SiblingRuleSets`.
   `RuleRegistryTests` fails a set the registry pairs that has no row, and a row that names rules it does not pair.
9. Run `PresetGuardTests` with `STANZA_WRITE_PRESETS=1` to write the files under `build/presets`.
   The guards check the descriptors, the readme's **Level** column and the files against the table.
   `Directory.Build.props` loads the shipped `stanza.warning.globalconfig` for the repository.
   Only exceptions, rules outside the levels and test overrides need a line in `.editorconfig`.
10. Run the [verification](#verification),
    and add an `Unreleased` entry to `CHANGELOG.md` when the change is user visible.

The `Repository` guards in `dotnet/tests/` own the exact contracts;
[`release.ps1`](dotnet/release.ps1) and the [site](site/README.md) each read some of the files above.

### A Rust or Lua rule

A rule of Stanza for Rust or Stanza for Lua lives in [`rust/crates/stanza-rust`](rust/crates/stanza-rust)
or [`rust/crates/stanza-lua`](rust/crates/stanza-lua), takes no ID, and goes through these steps.
The [rule map](rust/docs/Rule-map.md) names its counterparts.
Choose the level for the language and cite the guidance and formatter on the page of a rule that joins at Recommended.

1. Write `src/rules/<name>.rs`, the name in snake case, with a `claim` function and a `RULE` that holds the name, message, role and level.
   The claim reads the units of the gap's container, and a rule about names reads the facts of a statement through `facts_at`.
2. Add the module to `src/rules/mod.rs`, and the rule to `ALL_RULES`, a fixed-length array whose length goes up by one,
   at its place in the owner order: where two rules ask for one gap, the earlier one reports it.
3. Add fixtures under `tests/fixtures/<name>/`: a `=== before ===` text, with an `=== after ===` text when the rule fixes it.
   Give one fixture the rule fires on, and one with a `no-fire-` name it stays quiet on.
   A fixture may open with a header of options, a line such as `=== receiver-roots ===` and its value.
4. Put the fixtures of a rule that reads other rules under `all/`.
   In Lua, fixtures under `all/` run Stanza except for the Minimal and Recommended fixture, which runs Recommended.
   Those under `all-with-opt-in/` add the opt-in rules.
5. In Lua, make the rule fire in the `every-…-rule-in-one-pass` fixture of its level, under `all/` or `all-with-opt-in/`.
   A test fails any rule of a level that reports nothing there.
   The opt-in fixture runs with `remove-block-padding` off, because that rule keeps the gap `separate-clause-keywords` asks for.
6. Run `INSTA_UPDATE=always cargo test -p <crate> --test fixtures` to write the snapshots of the new fixtures, and read them.
   Rewrite `metadata.json` with `STANZA_WRITE_METADATA=1`, as [Rust](#rust) says.
7. Add the page `docs/rust/rules/<name>.md` or `docs/lua/rules/<name>.md`, with its level,
   a block of Before and After, and a section for each counterpart.
   Link to each C# and port counterpart. Link back from other ports only.
   C# rule pages never link to other languages' pages.
8. In the [rule map](rust/docs/Rule-map.md), fill the rule's column of its row,
   and name the rule in [One owner per gap](rust/docs/Rule-map.md#one-owner-per-gap) when its place decides what a file ends up with.
9. Run the gates of the [Rust workflow](#rust). For a Lua rule, also run `stanza-lua format` and then `stylua --check`
   over a project StyLua formats, which reports each fix that StyLua would undo.

## Adding or changing an option

- A split that reads a property cutting across every kind of the base rule is a separate rule, as `ZA0003` and `ZA0018` are.
- A split of one family by a written attribute that some codebases want and others do not is an option on the rule.
  Its default keeps the rule's behavior without the option, or is the coarser value.
- A difference the page can justify as a different job is an always-on kind, as `const`, `using` and the member kinds are.

1. Declare the key as a constant in `OptionKeys.cs` in `dotnet/src/Nickelony.Stanza.Markup.Core/Options`, and add it to `OptionKeys.Known`.
   The analyzers and `stanza-markup` share that file, and a guard fails a `stanza_` key literal in any other file of `dotnet/src`.
2. If the key takes one of a closed set of names, declare them as an `OptionChoice` in `OptionValues`,
   which its reader, its check and its warning read.
   Add the value check to `OptionValueCheck` and read a list through `OptionList`.
   A key that `stanza-markup` also reads belongs in `FindMarkupProblem`.
3. Add `docs/csharp/options/<key>.md`, which opens with `# <key>`.
   The [site](site/README.md) takes the input type from the value table, so it needs no step of its own.
   A key that a minor release may still change opens its page with **Experimental.**,
   and **Every setting** writes it only when changed.
4. If the analyzer reads the key, add its row to the option table of the [analyzer readme](dotnet/src/Nickelony.Stanza.Analyzers/README.md),
   with the default the reader resolves.
5. Run the [`Repository` guards](#verification), which check the page names, the readme table and its defaults.
6. Add an `Unreleased` entry to `CHANGELOG.md` when the change is user visible.

## Pull requests

- Keep a change focused: one rule, one fix or one documentation change per pull request.
- A review judges the change against [CONVENTIONS.md](dotnet/CONVENTIONS.md).
- The [pull request template](.github/PULL_REQUEST_TEMPLATE.md) asks the author to confirm that the [verification](#verification) gates pass.
