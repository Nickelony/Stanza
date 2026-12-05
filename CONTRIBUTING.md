# Contributing

How to build, test and format the repository, and what a rule, an option or a pull request needs.

## Requirements

- Install the .NET SDK that [`global.json`](dotnet/global.json) names, or a later patch in its feature band, which CI builds with too.
- Install the .NET 8 runtime, which the test projects also need.
- Install PowerShell, which runs `dotnet/format.ps1` and `verify.ps1`; Windows PowerShell 5.1 runs them too.
- Install [Vale](https://vale.sh/docs/install), which checks the prose of the pages and the comments.
- Install Node.js 24, the version of [`site/.node-version`](site/.node-version), which builds and tests the [`site/`](site/) configurator
  and, as [`js/.node-version`](js/.node-version) says, the [`js/`](js/) packages.
- Install Python 3.10 or later, only to work on [`py/`](py/); CI tests 3.10 to 3.14.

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
  [`format.ps1`](#formatting) and [`release.ps1`](#releasing) sit beside them.
- `dotnet/src/` holds the projects that ship, the markup engine the analyzers and `stanza-markup` share,
  and in `dotnet/src/Shared` the host code the tools compile in.
- `dotnet/tests/` holds the test projects and the analyzer self-check.
- [`dotnet/docs/Architecture.md`](dotnet/docs/Architecture.md) maps the code to each part,
  and [`dotnet/CONVENTIONS.md`](dotnet/CONVENTIONS.md) states the rules the code follows.
- `js/eslint-plugin/` holds [JS Stanza](js/eslint-plugin/README.md), the ESLint plugin that mirrors the gap rules for JavaScript and TypeScript.
  It builds with npm on its own and shares no code with the C# projects; its rule map and quirks are under `js/eslint-plugin/docs/`.
- `js/stylelint-config/` holds [`stylelint-config-stanza`](js/stylelint-config/README.md), the Stylelint config for the blank lines of CSS, SCSS and Emotion templates.
  It installs, tests and lints with npm on its own, apart from the plugin.
- `js/` itself holds the Node.js version and the git settings that the packages under it share.
- `py/` holds [Python Stanza](py/README.md), the tool and flake8 plugin that mirror the gap rules for Python and name the arguments of its calls.
  It builds with pip on its own and shares no code with the C# projects; its rule map, quirks and architecture are under `py/docs/`.
- `site/` holds the rule configurator, a static page that the [Pages workflow](.github/workflows/pages.yml) publishes.
  Its build reads the rule pages, the option pages and a few other files, so it keeps no list of rules;
  [its readme](site/README.md) lists every file it reads.
- `docs/` holds the guides, the rule pages and the option pages, under `csharp/`, `markup/`, `js/`, `js/stylelint/` and `python/`.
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
It runs the gates of CI and of the release gate in CI's order, in Windows PowerShell 5.1 or PowerShell 7, and stops at the first failure.
Its help lists the parts it runs and what it leaves to the release gate's runners:

```powershell
./dotnet/format.ps1               # write the layout first, which the gates would report
./verify.ps1                      # every part but the soak
./verify.ps1 -Only dotnet,format  # the named parts
Get-Help ./verify.ps1 -Detailed   # the parts and the switches
```

- A narrower command is fine while a change is in progress; CI still runs its gates before the pull request can merge.
- CI and `verify.ps1` build, test and pack in Release so that the tested assemblies are the packed ones.
  A plain `dotnet build` and `dotnet test` use Debug, which runs the same tests with debug assertions on.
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
- The convergence and truncation tests run a sample by default, and the soak runs them on many seeds, on your machine:
  `./verify.ps1 -Only dotnet -Soak 200` builds, tests, and then runs the tests of `TestCategory=Soak` with `STANZA_SOAK_SEEDS` set to 200.
  Each test class says what the count means.
- A soak test starts at a base seed of its own, and `STANZA_SOAK_SEED_OFFSET` moves the first seed that far,
  so a run with a new offset meets seeds no earlier run did; a run without it stays deterministic.
- A failed seed is printed as `seed <n>`, so to repeat it set the count to 1 and `STANZA_SOAK_FIRST_SEED` to `n`,
  which starts at that seed whatever the base of the test and beats the offset.
- The fix-loop fuzz runs only in the soak.
  A soak test has no runner timeout, and `SoakRun` fails it after five minutes plus one for each seed.

### Workflows

- On a pull request and a push to `main`, [CI](.github/workflows/ci.yml) builds and tests the .NET side on Linux,
  checks the skips, the formatting and the markup, and tests the release scripts.
- CI leaves the `Matrix` category, which holds the configuration matrix and takes most of the test time, to the release gate.
- CI skips a change that touches only the code of `js/`, `py/` or `site/`,
  whose own workflows [Site](#site) and [JS and Python](#js-and-python) name.
  It still runs on the few site sources that the Repository guards read, which its path filter names.
- [Prose](.github/workflows/prose.yml) runs Vale on every pull request and push to `main` but a dependency update.
- The [release gate](.github/workflows/verify.yml) adds Windows and macOS, the newest Roslyn, the packages,
  the Roslyn and .NET 8 floors, and the strict audit.
  It runs before a release publishes, and on demand from the Actions tab, as the [release steps](#releasing) ask.

### Skipped tests

- A test that its environment stops, such as one that needs a file link the machine cannot make, ends `Inconclusive` and leaves a local run green,
  but CI fails any skip that a test does not state as a design.
- A test that is meant to skip states it through `ExpectedSkip.Skip`, or through `[OSCondition]` outside `Analyzers.Tests`,
  as [`Assert-ExpectedSkips.ps1`](.github/scripts/Assert-ExpectedSkips.ps1) checks and [T6](dotnet/CONVENTIONS.md#tests) says.
  `./verify.ps1 -Only dotnet` runs that check as CI does.
  To check another run, give it `--logger trx --results-directory <directory>` and pass that directory as `-Results`.

### Packages and Roslyn

- Add the ID of a new package to [`package-ids.txt`](.github/scripts/package-ids.txt),
  which the pack step, the publish job and the `Repository` guards read, and give each issue form's product dropdown an option for it.
- The `roslyn` part of `verify.ps1` and the `newest-roslyn` job of the release gate set `StanzaNewestRoslyn`,
  which runs the analyzer tests on a newer Roslyn than the [floor](dotnet/src/Nickelony.Stanza.Analyzers/README.md#installation) they build against.

### Column widths

Every width rule counts columns as the pinned CSharpier does, through `TextColumns` in `Markup.Core`,
which reads the wide code units from `TextWidthTable.cs` beside it.

The table is generated, so never edit it by hand: when `dotnet/.config/dotnet-tools.json` pins another CSharpier,
run [`Update-TextWidths.ps1`](.github/scripts/Update-TextWidths.ps1), which asks that CSharpier for the width of each code unit,
and commit the table with the CSharpier version in the message.
`ColumnCountGuardTests` runs the pinned CSharpier on lines at its print width and one column past it, so a table that has drifted fails there.

### Site

- A change to `site/` or to a file the build reads, which [its readme](site/README.md) lists, also runs the site gates, in `site/`:
  `npm ci`, `npm run format:check`, `npm run lint`, `npm run typecheck`, `npm test` and `npm run build`.
  The lint loads JS Stanza, so `npm ci` and `npm run build` run in `js/eslint-plugin/` first.
- `npm run format` writes the changes that `npm run format:check` reports;
  [the site readme](site/README.md) says what the formatter and the linter require.
- The site tests read the pages, so a page the site cannot parse fails them.
  The Pages workflow runs the same steps on a pull request.

### JS and Python

- A change under [`js/eslint-plugin/`](js/eslint-plugin/), or to the pages of `docs/js` or the rule pages of `docs/csharp` and `docs/markup` that its tests read,
  also runs the gates of the [JS workflow](.github/workflows/js.yml), in `js/eslint-plugin/`:
  `npm ci`, `npm run build`, `npm run typecheck`, `npm test`, `npm run format:check` and `npm run lint`.
  `npm run format` writes the changes that `npm run format:check` reports.
- A change under [`js/stylelint-config/`](js/stylelint-config/) also runs its gates, which the JS workflow runs after those of the plugin, in that directory:
  `npm ci`, `npm test`, `npm run format:check` and `npm run lint`.
  The lint loads the plugin from `js/eslint-plugin/dist`, so run `npm run build` in `js/eslint-plugin/` first.
- On a push to `main` and on demand, the JS workflow also runs the plugin tests on the newer ESLint major of the peer range,
  in its `eslint-10` job.
  Its pack smoke job installs the tarballs beside the newest ESLint and Stylelint, and lints a `.ts` and a `.scss` file.
- The `eslint-10` and pack smoke jobs install the newest release of a range, which could fail a pull request that changed nothing,
  so a pull request skips them.
- A change under [`py/`](py/), or to the pages of `docs/python` or the rule pages of `docs/csharp` and `docs/js` that its tests read,
  also runs the gates of the [Python workflow](.github/workflows/py.yml) on Python 3.10 to 3.14.
  - They run in `py/`, after `pip install -e ".[dev]"`:
    `pytest`, `ruff check .`, `ruff format --check .`, `mypy`, `stanza-py check src` and `stanza-py check --disable ZA3055 tests`.
- [`py/metadata.json`](py/metadata.json) holds the keys, defaults, bounds, words and rule registrations that the configurator site reads.
  After a change to an option, a default, a bound or a rule registration,
  run `python -m nickelony_stanza.metadata --write` in `py/`;
  a Python test fails until the committed file equals what the tool reports.
- The `dev` extra of [`py/pyproject.toml`](py/pyproject.toml) pins each tool, so a new release cannot fail a CI leg; the comment there says why flake8 has two pins.
  To bump a pin, change it, run `pip install -e ".[dev]"` in a new virtual environment, run the gates above, and fix what the new version reports.
- Neither product has a changelog or a release workflow yet, so the `Unreleased` entries and the releasing steps below are for the C# packages.

## Releasing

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
   - It moves the rule rows of `AnalyzerReleases.Unshipped.md` into a `## Release <x.y.z>` section of `AnalyzerReleases.Shipped.md`.
   - It retitles `## [Unreleased]` in `CHANGELOG.md` with the version and the date, and opens an empty `## [Unreleased]` heading above it.
   - It writes the link references at the bottom of `CHANGELOG.md`:
     `[<x.y.z>]` links its compare range, or its release tag for the first release, and `[Unreleased]` links `compare/v<x.y.z>...HEAD`.
   - A prerelease version, one with a `-` suffix, leaves the two release tracking files alone.
2. Review the diff, commit it and merge it to `main`, because the workflow refuses a tag that is not an ancestor of `origin/main`.
3. Run `./verify.ps1 -Only audit`, then the [release gate](.github/workflows/verify.yml) on `main` from the Actions tab, and wait for both to pass.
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

### What a 1.x release may change

Levels may grow in a minor release: a new rule may join the `moderate` or `strong` level.
A team that builds with warnings as errors and raises `StanzaSeverity` pins the package version, and reads the changelog before it moves it.

## Adding or changing a rule

A rule's ID names its group of the analyzer readme, and each group holds one range,
so a new rule takes the next free number of its own in the range of its group:

| Range | Holds |
| --- | --- |
| `ZA0xxx` | The C# rules with a fix, a hundred to a group, with comments last in `ZA09xx`; `ZA07xx` stays free and `ZA08xx` stays unused, because `ZA38xx` holds the Python-only rules |
| `ZA01xx` | The delimited lists, each list in its own tens |
| `ZA1xxx` | The extension of the C# range, where `ZA10xx` holds the limits and `ZA11xx` the checks of the configuration, which have no fix |
| `ZA2xxx` | The markup rules, which `stanza-markup` shares, and in `ZA29xx` the codes of that tool alone |
| `ZA3xxx` | The Python rules of `py/`, which that tool owns and the steps below leave out: a mirrored rule takes the code of its `ZA0xxx` counterpart plus 3000, and `ZA38xx` holds those with no C# counterpart |

- In `ZA00xx`, a rule that adds a blank line takes a number below `ZA0051`, and one that removes blank lines takes one from `ZA0051`.
- In `ZA06xx`, a rule that simplifies a statement takes a number below `ZA0651`, and one that sets the style of an expression takes one from `ZA0651`.
- In `ZA09xx`, a rule of documentation comments takes a number below `ZA0951`, and one of plain comments takes one from `ZA0951`.
- Within a list's tens in `ZA01xx`, the last digit means the same:
  1 separates a multi-line element, 2 keeps multi-line elements together and 3 keeps single-line elements together.
  `ZA0198` and `ZA0199` add and remove the trailing comma of every list.
- Past `ZA11xx`, the digit of the hundreds holds, so `ZA12xx` continues `ZA02xx`.

1. Add the `DiagnosticDescriptor` to `DiagnosticDescriptors` and the analyzer to its rule family's directory;
   the ID must not already be in use.
   - A rule `stanza-markup` also applies declares its ID and message in `dotnet/src/Nickelony.Stanza.Markup.Core/MarkupDiagnostics.cs`,
     which `DiagnosticDescriptors` reads.
     Its behavior lives in the engine, with any key it reads in `OptionKeys`,
     and it needs parity tests in `dotnet/tests/Nickelony.Stanza.Markup.Tests/*ParityTests`.
   - A rule whose pair, gap fix, node kinds, deferrals or reads shared code reads is also an entry in `StanzaRules`, and so is a rule another names.
   - A rule that leaves a gap or takes a shape for another names it in `DefersTo` and reads it through `GetDeferral`.
     For example, `SeparateInvocationRuns` lists `SeparateDeclarationRuns` in `DefersTo`,
     because it leaves the gap beside a declaration run to that rule.
   - A rule that only reads another's state, such as the gaps it asks for, names it in `Reads` and reads it through `GetReadRule`.
     For example, `SeparateInvocationRuns` lists `SeparateAwaitRuns` in `Reads`,
     because it asks whether the await statements form a run of their own.
   - A new run rule, the rule of a `BlankLineGrouping.RunFamily`, adds its family to that enum
     and its entry to `BlankLineOwnership.s_runRules` at its place in the precedence, the earliest first.
   - A new run rule also goes into each list that names the other run rules,
     or into `s_runRulesLeftOut` of `RuleRegistryTests` with the reason it stays out.
2. Add the rule's page at `docs/csharp/rules/<id>-<title>.md`, headed `# <id> - <title>`.
   In the [analyzer readme](dotnet/src/Nickelony.Stanza.Analyzers/README.md), add its row to the rule table,
   with the severity the descriptor carries and a gap text no other row repeats,
   which leads with Adds or Removes for a rule that changes a blank line.
   - A markup rule's page goes under `docs/markup/rules` instead.
   - The row goes in the table of its group, in ID order.
   - The gap text links the rule on the configurator, as `https://nickelony.github.io/Stanza/#sel=<id>`, or under `markup/` for a markup rule.
   - A group is a `###` heading above a table, and the site takes the groups of its rule list from those headings.
   - The [site](site/README.md) lists the rule from its page and this row, so it needs no step of its own;
     its tests fail when the page and the row disagree on the tier.
3. Add the rule's row to `dotnet/src/Nickelony.Stanza.Analyzers/AnalyzerReleases.Unshipped.md` in the shape the release-tracking analyzers read;
   a rule with no row is a build error.
4. Give the rule exactly one code fix in the `Nickelony.Stanza.Analyzers.CodeFixes` project, unless the rule only reports.
   A rule whose `StanzaRules` entry carries a `GapFix` gets its fix from `BlankLineCodeFixProvider` and needs no provider row;
   every other rule takes a `FixTable` row in the provider named for its directory.
   - A rule that only reports takes no fix and is listed in `TestRuleSets.ReportOnly`, which the test harness and `RuleRegistryTests` read.
   - Its readme gap text opens with Reports, its fixtures drive it with `ReportAsync`, and its page shows a rewrite by hand as the After block.
5. Add fixtures to `<Stem>Tests.cs`, the analyzer's name without its suffix, in its family's test directory:
   one the rule fires on and one it stays quiet on, each driving the rule's own analyzer type.
   A test of two rules goes in the family file of that directory, such as `ArgumentFamilyTests`.
6. Add the rule's row to `RuleSpanTests`, which `EveryRuleHasARow` requires.
7. Give a new set of sibling rules, a separating rule with its multi-line and single-line tight rules, a row in `SiblingRuleSets`.
   `RuleRegistryTests` fails a set the registry pairs that has no row, and a row that names rules it does not pair.
8. Pin the rule to `warning` in `.editorconfig`.
   A rule the repository must not run is pinned to `none` and listed in the `s_disabled` array of `FormatterSettingsGuardTests`.
9. Give the rule its [level](docs/csharp/Presets.md) in `dotnet/src/Nickelony.Stanza.Analyzers.Package/levels.txt`, and the same level in its readme row.
   - A rule of the `minimal` or `moderate` level ships on as a suggestion, and any other rule ships off, apart from a configuration check.
     Set the descriptor's `isEnabledByDefault` and the severity of its `AnalyzerReleases.Unshipped.md` row to match:
     `true` and `Info`, or `false` and `Disabled`.
   - A rule the repository pins to `warning` is `strong`, and one it pins to `none` is `opt-in`, unless `PresetGuardTests` names it,
     as it does for the opt-in rules that Stanza's own code runs.
   - A markup rule of `ZA2xxx` takes no level, because `stanza-markup` has none: a severity line enables it, in the analyzer and in the tool alike.
     Its readme row says `No level` in the Level column, and the level table has no line for it.
   - A configuration check of `ZA11xx` takes no level either, because it ships on as a warning outside the levels.
     Its descriptor and its `AnalyzerReleases.Unshipped.md` row say `Warning`, and its descriptor says `true`.
     Its readme row says `Every level`, and the level table has no line for it.
   - Run `PresetGuardTests` with `STANZA_WRITE_PRESETS=1` to write the files under `build/presets` from the table;
     the guards fail a rule the table skips and a file that differs from what the table writes.
10. Run the [verification](#verification),
    and add an `Unreleased` entry to `CHANGELOG.md` when the change is user visible.

The `Repository` guards in `dotnet/tests/` own the exact contracts;
[`release.ps1`](dotnet/release.ps1) and the [site](site/README.md) each read some of the files above.

## Adding or changing an option

- A split that reads a property cutting across every kind of the base rule is a separate rule, as `ZA0003` and `ZA0018` are.
- A split of one family by a written attribute that some codebases want and others do not is an option on the rule.
  Its default keeps the rule's behavior without the option, or is the coarser value.
- A difference the page can justify as a different job is an always-on kind, as `const`, `using` and the member kinds are.

1. Declare the key as a constant in `OptionKeys.cs` in `dotnet/src/Nickelony.Stanza.Markup.Core/Options`, and add it to `OptionKeys.Known`.
   The analyzers and `stanza-markup` share that file, and a guard fails a `stanza_` key literal in any other file of `dotnet/src`.
2. If the key takes one of a closed set of names, declare them as an `OptionChoice` in `OptionValues`,
   which its reader, its check and its warning read.
3. Add `docs/csharp/options/<key>.md`, which opens with `# <key>`.
   The [site](site/README.md) takes the input type of the key from the first column of the value table, so it needs no step of its own.
4. If the analyzer reads the key, add its row to the option table of the [analyzer readme](dotnet/src/Nickelony.Stanza.Analyzers/README.md),
   with the default the reader resolves.
5. Run the [`Repository` guards](#verification), which check the page names, the readme table and its defaults.
6. Add an `Unreleased` entry to `CHANGELOG.md` when the change is user visible.

## Pull requests

- Keep a change focused: one rule, one fix or one documentation change per pull request.
- A review judges the change against [CONVENTIONS.md](dotnet/CONVENTIONS.md).
- The [pull request template](.github/PULL_REQUEST_TEMPLATE.md) asks the author to confirm that the [verification](#verification) gates pass.
