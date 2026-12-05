using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Format.Planning;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Format.Tests;

[TestClass]
public sealed class FormatPlannerTests
{
	private const string Bodies = "ZA0301 ZA0302 ZA0303 ZA0304 ZA0305 ZA0306 ZA0307";

	private static readonly FormatOptions s_changed = new(
		All: false,
		Check: false,
		Path: ".",
		Layout: null
	);

	private static readonly FormatOptions s_all = s_changed with { All = true };
	private static readonly FormatOptions s_check = s_changed with { Check = true };
	private static readonly FormatOptions s_since = s_changed with { Since = "origin/main" };

	[TestMethod]
	public void AWholeRunFollowsTheRunOrder()
	{
		FormatFacts facts = BuildFacts(compiled: [new("src/A/A.cs", "src/A/A.csproj", "net8.0|")]);
		ImmutableArray<FormatStep> steps = Plan(s_all, facts);

		Assert.AreSequenceEqual(
			[
				"Local tools: tool restore",
				"Restore: restore App.slnx",
				$"Analyzers, body shapes aside: format App.slnx analyzers --severity info --exclude-diagnostics {Bodies} --no-restore --include ./",
				"IDE style fixes: format App.slnx style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./",
				"Merge markers",
				"CSharpier: csharpier format .",
				$"Body shapes: format App.slnx analyzers --severity info --diagnostics {Bodies} --no-restore --include ./",
				"Merge markers",
				"CSharpier again: csharpier format .",
				$"Analyzers, body shapes aside, again: format App.slnx analyzers --severity info --exclude-diagnostics {Bodies} --no-restore --include ./",
				"Merge markers",
			],

			Show(steps)
		);

		Assert.AreSequenceEqual(["src/A/A.cs"], steps[3].Watched);
		Assert.AreSequenceEqual(["src/A/A.cs"], steps[^2].Watched);
	}

	[TestMethod]
	public void AMergeMarkerIsCheckedBeforeEachCSharpierStepThatFollowsDotnetFormat()
	{
		FormatFacts facts = BuildFacts(compiled: [new("src/A/A.cs", "src/A/A.csproj", "net8.0|")]);
		string[] titles = [.. Plan(s_all, facts).Select(static step => step.Title)];

		// CSharpier fails on the syntax error a marker leaves, so no later step could report the marker.
		for (int index = 1; index < titles.Length; index++)
		{
			if (titles[index].StartsWith("CSharpier", StringComparison.Ordinal))
				Assert.AreEqual("Merge markers", titles[index - 1], titles[index]);
		}

		Assert.AreEqual("Merge markers", titles[^1]);
	}

	[TestMethod]
	[TestCategory("Repository")]
	public void TheBodyRulesAreTheOnesTheRunOrderOfTheFormatterPageNames()
	{
		string page = File.ReadAllText(
			RepositoryPaths.Below("docs", "csharp", "Working-with-formatters.md")
		);

		string named = page.ReplaceLineEndings("\n")
			.Split('\n')
			.First(line => line.StartsWith("dotnet format analyzers", StringComparison.Ordinal))
			.Split("--exclude-diagnostics ")[1];

		Assert.AreEqual(named, string.Join(' ', FormatPlanner.BodyRules));
	}

	[TestMethod]
	[TestCategory("Repository")]
	public void TheChangedFilesLaidOutAreTheOnesThePinnedCSharpierFormats()
	{
		// Each file holds text CSharpier would change, so its check names every extension it formats.
		string[] candidates =
		[
			".cs",
			".csx",
			".xaml",
			".axaml",
			".xml",
			".config",
			".csproj",
			".props",
			".targets",
			".slnx",
			".vbproj",
			".nuspec",
			".resx",
			".json",
		];

		using TempDirectory directory = new(editorConfig: false);

		foreach (string extension in candidates)
		{
			File.WriteAllText(
				Path.Combine(directory.Root, $"f{extension}"),
				extension is ".cs" or ".csx" ? "class   C{}\n" : "<a   b=\"1\"><c/></a>\n"
			);
		}

		ProcessStartInfo start = new(DotnetHost.Executable)
		{
			WorkingDirectory = RepositoryPaths.Below("dotnet"),
			RedirectStandardError = true,
			RedirectStandardOutput = true,
			UseShellExecute = false,
		};

		foreach (string argument in (string[])["tool", "run", "csharpier", "check", directory.Root])
			start.ArgumentList.Add(argument);

		RunResult result = ChildProcess.Run(start, "dotnet tool run csharpier check");
		string report = result.Output + result.Error;

		Assert.AreSequenceEqual(
			[.. FormatPlanner.LayoutExtensions.Order(StringComparer.Ordinal)],

			[
				.. candidates
					.Where(extension =>
						report.Contains(
							$"f{extension} - Was not formatted",
							StringComparison.Ordinal
						)
					)
					.Order(StringComparer.Ordinal),
			],

			report
		);
	}

	[TestMethod]
	public void WithoutCSharpierTheWhitespacePassOfDotnetFormatLaysOutTheCode()
	{
		FormatFacts facts = BuildFacts();

		Assert.AreEqual(
			FormatLayout.Whitespace,
			FormatPlanner.ResolveLayout(s_all, hasCSharpier: false)
		);

		Assert.AreSequenceEqual(
			[
				"Restore: restore App.slnx",
				$"Analyzers, body shapes aside: format App.slnx analyzers --severity info --exclude-diagnostics {Bodies} --no-restore --include ./",
				"IDE style fixes: format App.slnx style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./",
				"Whitespace: format App.slnx whitespace --no-restore --include ./",
				$"Body shapes: format App.slnx analyzers --severity info --diagnostics {Bodies} --no-restore --include ./",
				"Whitespace again: format App.slnx whitespace --no-restore --include ./",
				$"Analyzers, body shapes aside, again: format App.slnx analyzers --severity info --exclude-diagnostics {Bodies} --no-restore --include ./",
				"Merge markers",
			],

			Show(Plan(s_all, facts, hasCSharpier: false))
		);
	}

	[TestMethod]
	public void WithNoLayoutTheRulePassesRunAlone()
	{
		FormatOptions options = s_all with { Layout = FormatLayout.None };

		Assert.AreSequenceEqual(
			[
				"Restore",
				"Analyzers, body shapes aside",
				"IDE style fixes",
				"Body shapes",
				"Analyzers, body shapes aside, again",
				"Merge markers",
			],

			[.. Plan(options, BuildFacts()).Select(static step => step.Title)]
		);
	}

	[TestMethod]
	public void ACheckReadsTheWholeSolutionWithoutWriting()
	{
		FormatFacts facts = BuildFacts(hasMarkup: true);

		Assert.AreSequenceEqual(
			[
				"Local tools: tool restore",
				"Restore: restore App.slnx",
				"Analyzers: format App.slnx analyzers --verify-no-changes --severity info --no-restore --include ./",
				"IDE style rules: format App.slnx style --verify-no-changes --severity info --exclude-diagnostics IDE0130 --no-restore --include ./",
				"Source layout (CSharpier, blank lines aside): csharpier check . --log-format MsBuild",
				"Markup files: stanza-markup check . --strict",
				"Line endings",
				"Merge markers",
			],

			Show(Plan(s_check, facts))
		);
	}

	[TestMethod]
	public void AWholeRunLaysOutTheDirectoryOfASolutionBelowTheRoot()
	{
		FormatFacts facts = BuildFacts(solution: "src/App.slnx", hasMarkup: true);
		string[] shown = Show(Plan(s_all, facts));

		Assert.Contains("CSharpier: csharpier format .", shown);
		Assert.Contains("Markup files: stanza-markup format .", shown);
	}

	[TestMethod]
	public void AFileOfTwoViewsIsHeldOutOfTheSolutionAndFormattedThroughEachView()
	{
		FormatFacts facts = BuildFacts(
			compiled:
			[
				new("src/Wpf/View.cs", "src/Wpf/Wpf.csproj", "net8.0|WPF"),
				new("shared/Editor.cs", "src/Wpf/Wpf.csproj", "net8.0|WPF"),
				new("shared/Editor.cs", "src/Avalonia/Avalonia.csproj", "net8.0|AVALONIA"),
				new("shared/Editor.cs", "tests/Avalonia/Tests.csproj", "net8.0|AVALONIA"),
			]
		);

		Assert.AreSequenceEqual(
			[
				"format App.slnx style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./ --exclude ./shared",
				"format src/Wpf/Wpf.csproj style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./",
				"format src/Avalonia/Avalonia.csproj style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./",
			],

			ShowCommands(Plan(s_all, facts), "IDE style fixes")
		);
	}

	[TestMethod]
	public void ADirectoryThatHoldsAFileOfOneViewIsNotExcludedWhole()
	{
		FormatFacts facts = BuildFacts(
			compiled:
			[
				new("shared/Own.cs", "src/A/A.csproj", "net8.0|A"),
				new("shared/Both.cs", "src/A/A.csproj", "net8.0|A"),
				new("shared/Both.cs", "src/B/B.csproj", "net8.0|B"),
			]
		);

		Assert.AreSequenceEqual(
			[
				"format App.slnx style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./ --exclude ./shared/Both.cs",
				"format src/A/A.csproj style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./",
				"format src/B/B.csproj style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./",
			],

			ShowCommands(Plan(s_all, facts), "IDE style fixes")
		);
	}

	[TestMethod]
	public void ProjectsOfOneViewShareTheSolutionPass()
	{
		FormatFacts facts = BuildFacts(
			compiled:
			[
				new("tests/Shared/Paths.cs", "tests/A/A.csproj", "net8.0|"),
				new("tests/Shared/Paths.cs", "tests/B/B.csproj", "net8.0|"),
			]
		);

		Assert.AreSequenceEqual(
			[
				"format App.slnx style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./",
			],

			ShowCommands(Plan(s_all, facts), "IDE style fixes")
		);
	}

	[TestMethod]
	public void AnExclusionListTooLongForOneCommandFormatsEachProjectInTurn()
	{
		string directory = new('f', 200);

		CompiledFile[] compiled =
		[
			.. Enumerable
				.Range(0, 200)
				.SelectMany(index =>
					new CompiledFile[]
					{
						new($"{directory}{index}/Own.cs", "src/A/A.csproj", "net8.0|A"),
						new($"{directory}{index}/Both.cs", "src/A/A.csproj", "net8.0|A"),
						new($"{directory}{index}/Both.cs", "src/B/B.csproj", "net8.0|B"),
					}
				),
		];

		Assert.AreSequenceEqual(
			[
				"format src/A/A.csproj style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./",
				"format src/B/B.csproj style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./",
			],

			ShowCommands(Plan(s_all, BuildFacts(compiled: compiled)), "IDE style fixes")
		);
	}

	[TestMethod]
	public void AChangedFileOfOneViewGoesThroughTheSolutionAndAFileOfTwoThroughEachView()
	{
		FormatFacts facts = BuildFacts(
			changed: ["shared/Editor.cs", "src/Wpf/View.cs"],
			// The second project of the view stands for one that loads rules the first does not,
			// as a self-check project does.

			compiled:
			[
				new("src/Wpf/View.cs", "src/Wpf/Wpf.csproj", "net8.0|WPF"),
				new("src/Wpf/View.cs", "tests/Wpf/SelfCheck.csproj", "net8.0|WPF"),
				new("shared/Editor.cs", "src/Wpf/Wpf.csproj", "net8.0|WPF"),
				new("shared/Editor.cs", "src/Avalonia/Avalonia.csproj", "net8.0|AVALONIA"),
				new("shared/Editor.cs", "tests/Avalonia/Tests.csproj", "net8.0|AVALONIA"),
			]
		);

		ImmutableArray<FormatStep> steps = Plan(s_changed, facts);

		Assert.AreSequenceEqual(
			[
				"format App.slnx style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./src/Wpf/View.cs",
				"format src/Wpf/Wpf.csproj style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./shared/Editor.cs",
				"format src/Avalonia/Avalonia.csproj style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./shared/Editor.cs",
			],

			ShowCommands(steps, "IDE style fixes")
		);

		Assert.AreSequenceEqual(
			["csharpier format ./shared/Editor.cs ./src/Wpf/View.cs"],
			ShowCommands(steps, "CSharpier")
		);
	}

	[TestMethod]
	public void AChangedSourceNoProjectCompilesIsLaidOutAlone()
	{
		FormatFacts facts = BuildFacts(changed: ["tools/Script.cs", "App.slnx", "README.md"]);

		Assert.AreSequenceEqual(
			[
				"Local tools: tool restore",
				"Merge markers",
				"CSharpier: csharpier format ./tools/Script.cs ./App.slnx",
				"Merge markers",
			],

			Show(Plan(s_changed, facts))
		);
	}

	// The second layout step lays out what the body shapes wrote, and a run that formats no project writes none.
	[TestMethod]
	public void AChangedProjectAndMarkupFileLaysOutOnceBecauseNoBodyShapeRuns()
	{
		FormatFacts facts = BuildFacts(
			hasMarkup: true,
			changed: ["App.csproj", "docs/a.md", "ui/A.xaml"]
		);

		Assert.AreSequenceEqual(
			[
				"Local tools: tool restore",
				"Merge markers",
				"CSharpier: csharpier format ./App.csproj ./ui/A.xaml",
				"Markup files: stanza-markup format -- App.csproj ui/A.xaml",
				"Merge markers",
			],

			Show(Plan(s_changed, facts))
		);
	}

	[TestMethod]
	public void AChangedSourceTheProjectsCompileLaysOutTwice()
	{
		FormatFacts facts = BuildFacts(
			changed: ["src/A/A.cs"],
			compiled: [new("src/A/A.cs", "src/A/A.csproj", "net8.0|")]
		);

		Assert.AreSequenceEqual(
			[
				"Local tools: tool restore",
				"Restore: restore App.slnx",
				$"Analyzers, body shapes aside: format App.slnx analyzers --severity info --exclude-diagnostics {Bodies} --no-restore --include ./src/A/A.cs",
				"IDE style fixes: format App.slnx style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./src/A/A.cs",
				"Merge markers",
				"CSharpier: csharpier format ./src/A/A.cs",
				$"Body shapes: format App.slnx analyzers --severity info --diagnostics {Bodies} --no-restore --include ./src/A/A.cs",
				"Merge markers",
				"CSharpier again: csharpier format ./src/A/A.cs",
				$"Analyzers, body shapes aside, again: format App.slnx analyzers --severity info --exclude-diagnostics {Bodies} --no-restore --include ./src/A/A.cs",
				"Merge markers",
			],

			Show(Plan(s_changed, facts))
		);
	}

	[TestMethod]
	public void AChangedMarkupFileGoesToStanzaMarkup()
	{
		FormatFacts facts = BuildFacts(hasMarkup: true, changed: ["App.csproj", "docs/a.md"]);

		Assert.AreSequenceEqual(
			["stanza-markup format -- App.csproj"],
			ShowCommands(Plan(s_changed, facts), "Markup files")
		);
	}

	[TestMethod]
	public void ADefaultRunLaysOutTheSolutionsDirectoryAndFixesACompiledSourceWhereverItLies()
	{
		FormatFacts facts = BuildFacts(
			solution: "app/App.slnx",
			hasMarkup: true,

			changed:
			[
				"app/Tool.cs",
				"app/data.xml",
				"application/B.cs",
				"other/D.cs",
				"other/data.xml",
			],

			compiled:
			[
				new("app/Tool.cs", "app/App.csproj", "net8.0|"),
				new("other/D.cs", "other/Other.csproj", "net8.0|"),
			]
		);

		ImmutableArray<FormatStep> steps = Plan(s_changed, facts);

		Assert.AreSequenceEqual(
			[
				"format app/App.slnx style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./app/Tool.cs ./other/D.cs",
			],

			ShowCommands(steps, "IDE style fixes")
		);

		Assert.AreSequenceEqual(
			["csharpier format ./Tool.cs ./data.xml"],
			ShowCommands(steps, "CSharpier")
		);

		Assert.AreSequenceEqual(
			["stanza-markup format -- data.xml"],
			ShowCommands(steps, "Markup files")
		);
	}

	[TestMethod]
	public void TheChangedFilesOfADefaultRunAreTheSolutionsDirectoryAndEachCompiledSource()
	{
		Assert.AreSequenceEqual(
			["app/data.xml", "other/D.cs"],

			FormatPlanner.CollectInScopeFiles(
				"app/App.slnx",
				["app/data.xml", "other/D.cs", "other/data.xml", "loose/L.cs", "README.md"],
				[new("other/D.cs", "other/Other.csproj", "net8.0|")]
			)
		);
	}

	[TestMethod]
	public void ARunWithNothingChangedPlansNoStep() =>
		Assert.IsEmpty(Plan(s_changed, BuildFacts()));

	[TestMethod]
	public void ARunThatFormatsNoChangedFileStillReadsTheirMergeMarkers()
	{
		FormatFacts facts = BuildFacts(changed: ["README.md"]);

		FormatStep step = Plan(s_changed, facts).Single();

		Assert.AreEqual(FormatStepKind.Markers, step.Kind);
		Assert.AreSequenceEqual(facts.SelectedFiles, step.Scope);
	}

	[TestMethod]
	public void ACheckSinceARefReadsOnlyTheChangedFilesWithoutWriting()
	{
		FormatFacts facts = BuildFacts(
			hasMarkup: true,
			changed: ["src/A/A.cs", "src/A/A.csproj", "Notes.md", "docs/Page.xaml"],
			compiled: [new("src/A/A.cs", "src/A/A.csproj", "net8.0|")]
		);

		ImmutableArray<FormatStep> steps = Plan(s_since with { Check = true }, facts);

		Assert.AreSequenceEqual(
			[
				"Local tools: tool restore",
				"Restore: restore App.slnx",
				"Analyzers: format App.slnx analyzers --verify-no-changes --severity info --no-restore --include ./src/A/A.cs",
				"IDE style rules: format App.slnx style --verify-no-changes --severity info --exclude-diagnostics IDE0130 --no-restore --include ./src/A/A.cs",
				"Source layout (CSharpier, blank lines aside): csharpier check ./src/A/A.cs ./src/A/A.csproj ./docs/Page.xaml --log-format MsBuild",
				"Markup files: stanza-markup check --strict -- src/A/A.csproj docs/Page.xaml",
				"Line endings",
				"Merge markers",
			],

			Show(steps)
		);

		Assert.AreEqual(FormatStepKind.Diagnostics, steps[2].Kind);
		Assert.AreSequenceEqual([2], steps[2].ChangeExitCodes);
		Assert.AreEqual(FormatStepKind.SourceLayout, steps[4].Kind);
		Assert.AreSequenceEqual([1], steps[4].ChangeExitCodes);
		Assert.AreEqual(FormatStepKind.Markup, steps[5].Kind);
		Assert.AreSequenceEqual([1, 2], steps[5].ChangeExitCodes);

		// CSharpier ignores a file it is named, and the layout check passes when all of them are ignored.
		Assert.AreSequenceEqual(facts.SelectedFiles, steps[4].Scope);

		// The two git checks read the repository whole, so each keeps the entries of the changed files.
		Assert.AreSequenceEqual(facts.SelectedFiles, steps[^2].Scope);
		Assert.AreSequenceEqual(facts.SelectedFiles, steps[^1].Scope);
	}

	[TestMethod]
	public void AScopedRunFormatsTheFilesInScopeAndScopesItsChecksToTheWholeSelection()
	{
		ImmutableArray<string> selected =
		[
			"src/A/A.cs",
			"src/A/A.csproj",
			"tools/Loose.cs",
			"tools/Page.xaml",
		];

		ImmutableArray<CompiledFile> compiled = [new("src/A/A.cs", "src/A/A.csproj", "net8.0|")];

		ImmutableArray<string> inScope = FormatPlanner.CollectInScopeFiles(
			"src/App.slnx",
			selected,
			compiled
		);

		FormatFacts facts = new(
			Solution: "src/App.slnx",
			HasMarkup: true,
			SelectedFiles: selected,
			InScopeFiles: inScope,
			SkippedSources: FormatPlanner.CollectSkippedSources(selected, inScope),
			CompiledFiles: compiled
		);

		Assert.AreSequenceEqual(["src/A/A.cs", "src/A/A.csproj"], facts.InScopeFiles);

		ImmutableArray<FormatStep> check = Plan(s_since with { Check = true }, facts);

		Assert.AreSequenceEqual(
			[
				"Local tools: tool restore",
				"Restore: restore src/App.slnx",
				"Analyzers: format src/App.slnx analyzers --verify-no-changes --severity info --no-restore --include ./src/A/A.cs",
				"IDE style rules: format src/App.slnx style --verify-no-changes --severity info --exclude-diagnostics IDE0130 --no-restore --include ./src/A/A.cs",
				"Source layout (CSharpier, blank lines aside): csharpier check ./A/A.cs ./A/A.csproj --log-format MsBuild",
				"Markup files: stanza-markup check --strict -- A/A.csproj",
				"Line endings",
				"Merge markers",
			],

			Show(check)
		);

		// The layout check and the git checks read the whole selection, the files out of scope among them.
		FormatStepKind[] scoped =
		[
			FormatStepKind.SourceLayout,
			FormatStepKind.LineEndings,
			FormatStepKind.Markers,
		];

		foreach (FormatStepKind kind in scoped)
			Assert.AreSequenceEqual(selected, check.Single(step => step.Kind == kind).Scope);

		ImmutableArray<FormatStep> write = Plan(s_since, facts);

		Assert.AreSequenceEqual(
			["csharpier format ./A/A.cs ./A/A.csproj"],
			ShowCommands(write, "CSharpier")
		);

		Assert.AreSequenceEqual(
			["stanza-markup format -- A/A.csproj"],
			ShowCommands(write, "Markup files")
		);

		foreach (FormatStep marker in write.Where(static step => step.Kind == FormatStepKind.Markers))
			Assert.AreSequenceEqual(selected, marker.Scope);
	}

	[TestMethod]
	public void AWholeCheckLeavesTheGitChecksUnscoped()
	{
		ImmutableArray<FormatStep> steps = Plan(s_check, BuildFacts());

		Assert.IsTrue(steps[^2].Scope.IsDefault);
		Assert.IsTrue(steps[^1].Scope.IsDefault);
	}

	[TestMethod]
	public void AWriteRunChecksTheMergeMarkersOfTheChangedFilesAndAWholeRunOfTheRepository()
	{
		FormatFacts facts = BuildFacts(
			changed: ["src/A/A.cs"],
			compiled: [new("src/A/A.cs", "src/A/A.csproj", "net8.0|")]
		);

		foreach (FormatOptions options in (FormatOptions[])[s_changed, s_since])
		{
			FormatStep[] markers =
			[
				.. Plan(options, facts).Where(static step => step.Kind == FormatStepKind.Markers),
			];

			Assert.IsNotEmpty(markers);

			foreach (FormatStep marker in markers)
				Assert.AreSequenceEqual(facts.SelectedFiles, marker.Scope);
		}

		foreach (
			FormatStep marker in Plan(s_all, facts)
				.Where(static step => step.Kind == FormatStepKind.Markers)
		)
		{
			Assert.IsTrue(marker.Scope.IsDefault);
		}
	}

	[TestMethod]
	public void AScopedCheckUnderTheWhitespaceLayoutVerifiesTheChangedSourcesThroughTheirProjects()
	{
		FormatFacts facts = BuildFacts(
			changed: ["src/A/A.cs", "Notes.md"],
			compiled: [new("src/A/A.cs", "src/A/A.csproj", "net8.0|")]
		);

		Assert.AreSequenceEqual(
			[
				"Restore: restore App.slnx",
				"Analyzers: format App.slnx analyzers --verify-no-changes --severity info --no-restore --include ./src/A/A.cs",
				"IDE style rules: format App.slnx style --verify-no-changes --severity info --exclude-diagnostics IDE0130 --no-restore --include ./src/A/A.cs",
				"Whitespace: format App.slnx whitespace --verify-no-changes --no-restore --include ./src/A/A.cs",
				"Line endings",
				"Merge markers",
			],

			Show(Plan(s_since with { Check = true }, facts, hasCSharpier: false))
		);
	}

	[TestMethod]
	public void AScopedCheckOfASourceNoProjectCompilesChecksItsLayoutAlone()
	{
		FormatFacts facts = BuildFacts(changed: ["Loose.cs"]);

		Assert.AreSequenceEqual(
			[
				"Local tools: tool restore",
				"Source layout (CSharpier, blank lines aside): csharpier check ./Loose.cs --log-format MsBuild",
				"Line endings",
				"Merge markers",
			],

			Show(Plan(s_since with { Check = true }, facts))
		);
	}

	[TestMethod]
	public void AScopedCheckSendsAFileOfTwoViewsThroughEachViewAndRunsFromTheSolutionsDirectory()
	{
		FormatFacts facts = BuildFacts(
			solution: "src/App.slnx",
			changed: ["src/Shared.cs"],

			compiled:
			[
				new("src/Shared.cs", "src/Wpf/Wpf.csproj", "net8.0|WPF"),
				new("src/Shared.cs", "src/Avalonia/Avalonia.csproj", "net8.0|AVALONIA"),
			]
		);

		ImmutableArray<FormatStep> steps = Plan(s_since with { Check = true }, facts);

		Assert.AreSequenceEqual(
			[
				"format src/Wpf/Wpf.csproj analyzers --verify-no-changes --severity info --no-restore --include ./src/Shared.cs",
				"format src/Avalonia/Avalonia.csproj analyzers --verify-no-changes --severity info --no-restore --include ./src/Shared.cs",
			],

			ShowCommands(steps, "Analyzers")
		);

		Assert.AreSequenceEqual(
			["csharpier check ./Shared.cs --log-format MsBuild"],
			ShowCommands(steps, "Source layout (CSharpier, blank lines aside)")
		);

		Assert.AreEqual(
			"src",
			steps.Single(static step => step.Kind == FormatStepKind.SourceLayout).WorkingDirectory
		);
	}

	[TestMethod]
	public void AScopedCheckOfNothingChangedPlansNoStep() =>
		Assert.IsEmpty(Plan(s_since with { Check = true }, BuildFacts(hasMarkup: true)));

	[TestMethod]
	public void AScopedCheckOfAFileNoToolReadsStillChecksItsEndingsAndMarkers()
	{
		FormatFacts facts = BuildFacts(changed: ["README.md"], hasMarkup: true);

		Assert.AreSequenceEqual(
			["Line endings", "Merge markers"],
			Show(Plan(s_since with { Check = true }, facts))
		);
	}

	[TestMethod]
	public void AScopedCheckSplitsALongListOfChangedFilesIntoCommandsThatFitTheBudget()
	{
		string[] changed =
		[
			.. Enumerable
				.Range(0, 2000)
				.Select(index => $"src/A/Sub/A{index:D4}{new string('x', 40)}.cs"),
		];

		FormatFacts facts = BuildFacts(
			changed: changed,

			compiled:
			[
				.. changed.Select(static path => new CompiledFile(
					path,
					"src/A/A.csproj",
					"net8.0|"
				)),
			]
		);

		ImmutableArray<FormatStep> steps = Plan(s_since with { Check = true }, facts);

		foreach (
			string title in (string[])["Analyzers", "Source layout (CSharpier, blank lines aside)"]
		)
		{
			string[] commands = ShowCommands(steps, title);

			Assert.IsGreaterThan(1, commands.Length, title);

			foreach (string command in commands)
			{
				Assert.IsLessThanOrEqualTo(
					CommandBatches.ArgumentBudget + 200,
					command.Length,
					title
				);
			}

			Assert.AreEqual(
				changed.Length,
				commands.Sum(static command => command.Split("./src/").Length - 1),
				title
			);
		}
	}

	[TestMethod]
	public void ASinceRunWritesTheChangedFilesTheFactsHoldLikeADefaultRun()
	{
		FormatFacts facts = BuildFacts(
			changed: ["src/A/A.cs"],
			compiled: [new("src/A/A.cs", "src/A/A.csproj", "net8.0|")]
		);

		Assert.AreSequenceEqual(Show(Plan(s_changed, facts)), Show(Plan(s_since, facts)));
	}

	[TestMethod]
	public void ACheckRunsTheMarkupCheckStrictly()
	{
		FormatFacts facts = BuildFacts(hasMarkup: true);

		Assert.AreSequenceEqual(
			["stanza-markup check . --strict"],
			ShowCommands(Plan(s_check, facts), "Markup files")
		);

		FormatStep markup = Plan(s_check, facts)
			.Single(static step => step.Title == "Markup files");

		Assert.AreEqual(FormatStepKind.Markup, markup.Kind);
		Assert.AreSequenceEqual([1, 2], markup.ChangeExitCodes);
	}

	[TestMethod]
	public void ANameThatStartsWithAnAtSignIsPassedToCSharpierWithADotSlash()
	{
		FormatFacts facts = BuildFacts(changed: ["@a.cs", "src/@b.cs", "-c.cs"]);

		Assert.AreSequenceEqual(
			["csharpier format ./@a.cs ./src/@b.cs ./-c.cs"],
			ShowCommands(Plan(s_changed, facts), "CSharpier")
		);
	}

	[TestMethod]
	public void ANameThatStartsWithAnAtSignIsPassedToDotnetFormatWithADotSlash()
	{
		CompiledFile[] compiled =
		[
			new("@a.cs", "src/A/A.csproj", "net8.0|A"),
			new("@shared/b.cs", "src/A/A.csproj", "net8.0|A"),
			new("@shared/b.cs", "src/B/B.csproj", "net8.0|B"),
		];

		FormatFacts changed = BuildFacts(changed: ["@a.cs", "@shared/b.cs"], compiled: compiled);

		Assert.AreSequenceEqual(
			[
				"format App.slnx style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./@a.cs",
				"format src/A/A.csproj style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./@shared/b.cs",
				"format src/B/B.csproj style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./@shared/b.cs",
			],

			ShowCommands(Plan(s_changed, changed), "IDE style fixes")
		);

		Assert.AreSequenceEqual(
			[
				"format App.slnx style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./ --exclude ./@shared",
				"format src/A/A.csproj style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./",
				"format src/B/B.csproj style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./",
			],

			ShowCommands(Plan(s_all, BuildFacts(compiled: compiled)), "IDE style fixes")
		);

		// The solution and the projects are arguments too, so a name that starts with an at sign takes the dot slash.
		Assert.AreSequenceEqual(
			[
				"format ./@App.slnx style --severity info --exclude-diagnostics IDE0130 --no-restore --include ./",
			],

			ShowCommands(Plan(s_all, BuildFacts(solution: "@App.slnx")), "IDE style fixes")
		);

		Assert.AreSequenceEqual(
			[
				"format ./@App.slnx analyzers --verify-no-changes --severity info --no-restore --include ./",
			],

			ShowCommands(Plan(s_check, BuildFacts(solution: "@App.slnx")), "Analyzers")
		);
	}

	[TestMethod]
	public void TheToolCommandsRunInTheSolutionsDirectoryAndDotnetFormatRunsInTheRoot()
	{
		FormatFacts facts = BuildFacts(
			solution: "app/App.slnx",
			hasMarkup: true,
			changed: ["app/Tool.cs", "app/data.xml"],
			compiled: [new("app/Tool.cs", "app/App.csproj", "net8.0|")]
		);

		string[] expected =
		[
			"Local tools=app",
			"Restore=.",
			"Analyzers, body shapes aside=.",
			"IDE style fixes=.",
			"Merge markers=.",
			"CSharpier=app",
			"Body shapes=.",
			"Merge markers=.",
			"CSharpier again=app",
			"Analyzers, body shapes aside, again=.",
			"Markup files=app",
			"Merge markers=.",
		];

		string[] directories =
		[
			.. Plan(s_changed, facts)
				.Select(static step => $"{step.Title}={step.WorkingDirectory}"),
		];

		Assert.AreSequenceEqual(expected, directories);

		Assert.AreSequenceEqual(
			[
				"Local tools=app",
				"Source layout (CSharpier, blank lines aside)=app",
				"Markup files=app",
			],

			[
				.. Plan(s_check, facts)
					.Where(static step => step.WorkingDirectory != ".")
					.Select(static step => $"{step.Title}={step.WorkingDirectory}"),
			]
		);
	}

	[TestMethod]
	public void TheWhitespaceLayoutRunsInTheRootLikeTheOtherDotnetFormatSteps()
	{
		FormatFacts facts = BuildFacts(solution: "app/App.slnx");

		Assert.IsEmpty(
			Plan(s_all, facts, hasCSharpier: false)
				.Where(static step => step.WorkingDirectory != ".")
		);
	}

	[TestMethod]
	public void ASourceOutsideTheSolutionsDirectoryThatNoProjectCompilesIsSkipped()
	{
		ImmutableArray<string> changed = ["app/A.cs", "other/B.cs", "other/C.cs", "other/data.xml"];

		Assert.AreSequenceEqual(
			["other/C.cs"],
			FormatPlanner.CollectSkippedSources(changed, inScope: ["app/A.cs", "other/B.cs"])
		);
	}

	[TestMethod]
	public void ALongListOfChangedFilesIsSplitIntoCommandsThatFitTheBudget()
	{
		string name = new('n', 40);

		string[] changed =
		[
			.. Enumerable.Range(0, 1000).Select(index => $"src/A/{name}{index:D4}.cs"),
		];

		CompiledFile[] compiled =
		[
			.. changed.Select(static path => new CompiledFile(path, "src/A/A.csproj", "net8.0|")),
		];

		FormatFacts facts = BuildFacts(changed: changed, compiled: compiled);

		ImmutableArray<ImmutableArray<string>> commands = Plan(s_changed, facts)
			.Single(static step => step.Title == "IDE style fixes")
			.Commands;

		Assert.IsGreaterThan(1, commands.Length);

		foreach (ImmutableArray<string> command in commands)
		{
			Assert.IsLessThanOrEqualTo(
				CommandBatches.ArgumentBudget + 100,
				string.Join(' ', command).Length
			);
		}

		Assert.AreSequenceEqual(
			[.. changed.Select(static path => $"./{path}")],

			[
				.. commands.SelectMany(static command =>
					command.SkipWhile(static argument => argument != "--include").Skip(1)
				),
			]
		);
	}

	[TestMethod]
	public void EveryDotnetFormatCommandIncludesOnlyTheFilesOfTheRepository()
	{
		// A solution's pass formats each project it loads, so one referenced from outside the repository too.
		CompiledFile[] compiled =
		[
			new("src/A/A.cs", "src/A/A.csproj", "net8.0|A"),
			new("shared/Both.cs", "src/A/A.csproj", "net8.0|A"),
			new("shared/Both.cs", "src/B/B.csproj", "net8.0|B"),
		];

		FormatFacts facts = BuildFacts(compiled: compiled);

		foreach (FormatOptions options in (FormatOptions[])[s_all, s_check])
		{
			foreach (
				FormatLayout layout in (FormatLayout[])
					[FormatLayout.CSharpier, FormatLayout.Whitespace]
			)
			{
				ImmutableArray<ImmutableArray<string>> commands =
				[
					.. FormatPlanner
						.Plan(options, facts, layout)
						.SelectMany(static step => step.Commands)
						.Where(static command => command[0] == "format"),
				];

				Assert.IsNotEmpty(commands);

				foreach (ImmutableArray<string> command in commands)
				{
					string shown = string.Join(' ', command);
					Assert.Contains("--include ./", shown, $"{options} {layout}");
				}
			}
		}
	}

	[TestMethod]
	public void AWholeWriteRunEndsWithTheWholeCheckOfEachToolItRan()
	{
		FormatFacts facts = BuildFacts(
			hasMarkup: true,
			compiled: [new("src/A/A.cs", "src/A/A.csproj", "net8.0|")]
		);

		Assert.AreSequenceEqual(
			[
				"Analyzers: format App.slnx analyzers --verify-no-changes --severity info --no-restore --include ./",
				"IDE style rules: format App.slnx style --verify-no-changes --severity info --exclude-diagnostics IDE0130 --no-restore --include ./",
				"Source layout (CSharpier, blank lines aside): csharpier check . --log-format MsBuild",
				"Markup files: stanza-markup check . --strict",
			],

			Show(FormatPlanner.PlanSettleCheck(s_all, facts, FormatLayout.CSharpier))
		);
	}

	[TestMethod]
	public void ADefaultWriteRunEndsWithACheckOfTheFilesItFormatted()
	{
		FormatFacts facts = BuildFacts(
			hasMarkup: true,
			changed: ["src/A/A.cs", "src/A/A.csproj", "Notes.md"],
			compiled: [new("src/A/A.cs", "src/A/A.csproj", "net8.0|")]
		);

		Assert.AreSequenceEqual(
			[
				"Analyzers: format App.slnx analyzers --verify-no-changes --severity info --no-restore --include ./src/A/A.cs",
				"IDE style rules: format App.slnx style --verify-no-changes --severity info --exclude-diagnostics IDE0130 --no-restore --include ./src/A/A.cs",
				"Whitespace: format App.slnx whitespace --verify-no-changes --no-restore --include ./src/A/A.cs",
				"Markup files: stanza-markup check --strict -- src/A/A.csproj",
			],

			Show(FormatPlanner.PlanSettleCheck(s_changed, facts, FormatLayout.Whitespace))
		);
	}

	[TestMethod]
	public void AnIncludedRunWritesChecksAndSettlesTheFilesTheFactsHoldInsteadOfTheWhole()
	{
		FormatFacts facts = BuildFacts(
			hasMarkup: true,
			changed: ["src/A/A.cs", "docs/Page.xaml"],

			compiled:
			[
				new("src/A/A.cs", "src/A/A.csproj", "net8.0|"),
				new("src/A/B.cs", "src/A/A.csproj", "net8.0|"),
			]
		);

		FormatOptions all = s_all with { Includes = ["src/A/A.cs", "docs"] };
		FormatOptions check = s_check with { Includes = ["src/A/A.cs", "docs"] };

		Assert.AreSequenceEqual(
			["csharpier format ./src/A/A.cs ./docs/Page.xaml"],
			ShowCommands(Plan(all, facts), "CSharpier")
		);

		Assert.AreSequenceEqual(
			["stanza-markup format -- docs/Page.xaml"],
			ShowCommands(Plan(all, facts), "Markup files")
		);

		Assert.AreSequenceEqual(
			["src/A/A.cs"],
			Plan(all, facts).Single(step => step.Title == "IDE style fixes").Watched
		);

		string[] scoped =
		[
			"Analyzers: format App.slnx analyzers --verify-no-changes --severity info --no-restore --include ./src/A/A.cs",
			"IDE style rules: format App.slnx style --verify-no-changes --severity info --exclude-diagnostics IDE0130 --no-restore --include ./src/A/A.cs",
			"Source layout (CSharpier, blank lines aside): csharpier check ./src/A/A.cs ./docs/Page.xaml --log-format MsBuild",
			"Markup files: stanza-markup check --strict -- docs/Page.xaml",
		];

		Assert.AreSequenceEqual(
			scoped,
			Show(FormatPlanner.PlanSettleCheck(all, facts, FormatLayout.CSharpier))
		);

		Assert.AreSequenceEqual(
			[
				"Local tools: tool restore",
				"Restore: restore App.slnx",
				.. scoped,
				"Line endings",
				"Merge markers",
			],

			Show(Plan(check, facts))
		);

		Assert.AreSequenceEqual(facts.SelectedFiles, Plan(check, facts)[^1].Scope);
	}

	[TestMethod]
	public void ARunRestoresTheSolutionOnceAndNoDotnetFormatCommandRestoresAgain()
	{
		FormatFacts whole = BuildFacts(compiled: [new("src/A/A.cs", "src/A/A.csproj", "net8.0|")]);

		FormatFacts scoped = BuildFacts(
			changed: ["src/A/A.cs"],
			compiled: [new("src/A/A.cs", "src/A/A.csproj", "net8.0|")]
		);

		FormatOptions included = s_all with { Includes = ["src/A/A.cs"] };

		foreach (
			(FormatOptions options, FormatFacts facts) in ((FormatOptions, FormatFacts)[])
				[
					(s_all, whole),
					(s_check, whole),
					(s_changed, scoped),
					(s_since with { Check = true }, scoped),
					(included, scoped),
					(included with { Check = true }, scoped),
				]
		)
		{
			foreach (
				FormatLayout layout in (FormatLayout[])
					[FormatLayout.CSharpier, FormatLayout.Whitespace, FormatLayout.None]
			)
			{
				ImmutableArray<FormatStep> steps = FormatPlanner.Plan(options, facts, layout);
				string context = $"{options} {layout}";

				int restore = steps.IndexOf(steps.Single(static step => step.Title == "Restore"));

				int firstFormat = steps.IndexOf(
					steps.First(static step =>
						step.Commands.Any(static command => command[0] == "format")
					)
				);

				Assert.AreSequenceEqual(
					["restore", "App.slnx"],
					steps[restore].Commands.Single(),
					context
				);

				Assert.IsLessThan(firstFormat, restore, context);

				foreach (
					ImmutableArray<string> command in steps
						.SelectMany(static step => step.Commands)
						.Where(static command => command[0] == "format")
				)
				{
					Assert.Contains("--no-restore", command, context);
				}

				Assert.IsFalse(
					FormatPlanner
						.PlanSettleCheck(options, facts, layout)
						.Any(static step => step.Title == "Restore"),

					context
				);
			}
		}
	}

	[TestMethod]
	public void ARunThatFormatsNoProjectRestoresNothing()
	{
		FormatFacts facts = BuildFacts(hasMarkup: true, changed: ["docs/Page.xaml"]);

		foreach (
			FormatOptions options in (FormatOptions[])[s_changed, s_since with { Check = true }]
		)
		{
			Assert.IsFalse(
				Plan(options, facts).Any(static step => step.Title == "Restore"),
				options.ToString()
			);
		}
	}

	[TestMethod]
	public void AnIncludeSelectsTheFileItNamesAndEachFileBelowTheDirectoryItNames()
	{
		Assert.AreSequenceEqual(
			["src/A.cs", "docs/a/b.xml", "docs/c.md"],

			FormatPlanner.CollectIncluded(
				[
					"src/A.cs",
					"src/A.csx",
					"src/A.cs.bak",
					"docs/a/b.xml",
					"docs/c.md",
					"docsite/d.md",
					"README.md",
				],

				["src/A.cs", "docs"]
			)
		);

		Assert.AreSequenceEqual(
			["a.cs", "b/c.md"],
			FormatPlanner.CollectIncluded(["a.cs", "b/c.md"], ["."])
		);
	}

	private static ImmutableArray<FormatStep> Plan(
		FormatOptions options,
		FormatFacts facts,
		bool hasCSharpier = true
	) => FormatPlanner.Plan(options, facts, FormatPlanner.ResolveLayout(options, hasCSharpier));

	private static FormatFacts BuildFacts(
		string solution = "App.slnx",
		bool hasMarkup = false,
		string[]? changed = null,
		CompiledFile[]? compiled = null
	)
	{
		return new FormatFacts(
			Solution: solution,
			HasMarkup: hasMarkup,
			SelectedFiles: [.. changed ?? []],
			InScopeFiles: [.. changed ?? []],
			SkippedSources: [],
			CompiledFiles: [.. compiled ?? []]
		);
	}

	private static string[] Show(ImmutableArray<FormatStep> steps)
	{
		return
		[
			.. steps.SelectMany(static step =>
				step.Commands.IsEmpty
					? [step.Title]
					: step.Commands.Select(command => $"{step.Title}: {string.Join(' ', command)}")
			),
		];
	}

	private static string[] ShowCommands(ImmutableArray<FormatStep> steps, string title)
	{
		return
		[
			.. steps
				.Single(step => step.Title == title)
				.Commands.Select(static command => string.Join(' ', command)),
		];
	}
}
