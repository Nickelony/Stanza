using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Format.Cli;
using Nickelony.Stanza.Format.Planning;
using Nickelony.Stanza.Format.Running;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Format.Tests;

[TestClass]
public sealed partial class ReportOnlyTests
{
	private const string Bodies = "ZA0301 ZA0302 ZA0303 ZA0304 ZA0305 ZA0306 ZA0307";
	private const string Key = "stanza_format_report_only";

	private static readonly FormatOptions s_write = new(
		All: true,
		Check: false,
		Path: ".",
		Layout: null
	);

	private static readonly FormatOptions s_check = s_write with { All = false, Check = true };

	[TestMethod]
	[DataRow("ZA0099")]
	[DataRow("CA1822, za0099")]
	public void AListedResetStopsTheRunBeforeAnyStep(string ids)
	{
		using TempDirectory directory = WriteProject($"[*.cs]\n{Key} = {ids}\n");
		const string source = "class C\n{\n\n\tint x;\n}\n";
		_ = directory.Write("A/C.cs", source);

		(int exitCode, string output, string error) = Run(directory.Root, "--reset", "--all");

		Assert.AreEqual(2, exitCode, error + output);
		Assert.IsEmpty(output);
		Assert.Contains(Key, error);
		Assert.Contains("ZA0099", error);
		Assert.Contains("--reset", error);
		Assert.AreEqual(source, directory.Read("A/C.cs"));
		Assert.IsFalse(Directory.Exists(Path.Combine(directory.Root, "A", "obj")));
	}

	[TestMethod]
	public void EveryWritePassLeavesTheListedIdsOut()
	{
		ImmutableArray<FormatStep> steps = Plan(
			s_write,
			["ZA0206", "CA1822", "ZA0305"],
			hasMarkup: true
		);

		Assert.AreEqual(
			$"format App.slnx analyzers --severity info --exclude-diagnostics {Bodies} ZA0206 CA1822 --no-restore --include ./",
			Show(steps, "Analyzers, body shapes aside")
		);

		Assert.AreEqual(
			"format App.slnx style --severity info --exclude-diagnostics IDE0130 ZA0206 CA1822 ZA0305 --no-restore --include ./",
			Show(steps, "IDE style fixes")
		);

		Assert.AreEqual(
			"format App.slnx analyzers --severity info --diagnostics ZA0301 ZA0302 ZA0303 ZA0304 ZA0306 ZA0307 --no-restore --include ./",
			Show(steps, "Body shapes")
		);

		Assert.AreEqual(
			"stanza-markup format . --exclude-diagnostics ZA0206,ZA0305",
			Show(steps, "Markup files")
		);

		Assert.AreEqual(
			Show(steps, "Analyzers, body shapes aside"),
			Show(steps, "Analyzers, body shapes aside, again")
		);
	}

	[TestMethod]
	public void ARunWhoseBodyRulesAreAllListedHasNoBodyPass()
	{
		ImmutableArray<FormatStep> steps = Plan(s_write, [.. FormatPlanner.BodyRules]);
		Assert.DoesNotContain("Body shapes", steps.Select(static step => step.Title));
	}

	[TestMethod]
	public void ARunWithNoListHasNoExclusionAndNoReportStep()
	{
		ImmutableArray<FormatStep> steps = Plan(s_check, [], hasMarkup: true);

		Assert.IsFalse(steps.Any(static step => step.Kind == FormatStepKind.ReportOnly));

		Assert.IsFalse(
			steps.Any(static step =>
				step.Commands.Any(static command => command.Contains("ZA0206"))
			)
		);

		Assert.AreEqual("stanza-markup check . --strict", Show(steps, "Markup files"));
	}

	[TestMethod]
	public void ACheckExcludesTheListedIdsAndReportsThemApart()
	{
		ImmutableArray<FormatStep> steps = Plan(
			s_check,
			["ZA0206", "CA1822", "IDE0005", "IDE0130"],
			hasMarkup: true
		);

		Assert.AreEqual(
			"format App.slnx analyzers --verify-no-changes --severity info --exclude-diagnostics ZA0206 CA1822 IDE0005 IDE0130 --no-restore --include ./",
			Show(steps, "Analyzers")
		);

		Assert.AreEqual(
			"format App.slnx style --verify-no-changes --severity info --exclude-diagnostics IDE0130 ZA0206 CA1822 IDE0005 --no-restore --include ./",
			Show(steps, "IDE style rules")
		);

		Assert.AreEqual(
			"stanza-markup check . --strict --exclude-diagnostics ZA0206",
			Show(steps, "Markup files")
		);

		FormatStep rules = steps.Single(static step => step.Title == "Listed rules");

		Assert.AreEqual(FormatStepKind.ReportOnly, rules.Kind);
		Assert.AreSequenceEqual([2], rules.ChangeExitCodes);

		Assert.AreSequenceEqual(
			[
				"format App.slnx analyzers --verify-no-changes --severity info --diagnostics ZA0206 CA1822 --no-restore --include ./",
				"format App.slnx style --verify-no-changes --severity info --diagnostics IDE0005 --no-restore --include ./",
			],

			[.. rules.Commands.Select(static command => string.Join(' ', command))]
		);

		FormatStep markup = steps.Single(static step =>
			step.Title == "Listed rules (markup files)"
		);

		Assert.AreEqual(
			"stanza-markup check . --format msbuild --diagnostics ZA0206",
			Show(steps, markup.Title)
		);

		// Without --strict, stanza-markup exits with 2 only when it fails, so the run ends there.
		Assert.AreSequenceEqual([1], markup.ChangeExitCodes);
	}

	[TestMethod]
	public void TheSettleCheckKeepsTheReportSteps()
	{
		ImmutableArray<FormatStep> steps = FormatPlanner.PlanSettleCheck(
			s_write,
			BuildFacts(["CA1822"], hasMarkup: false),
			FormatLayout.None
		);

		Assert.Contains("Listed rules", steps.Select(static step => step.Title));
	}

	[TestMethod]
	public void TheListOfTheSolutionDirectoryWinsOverFartherFiles()
	{
		using TempDirectory directory = new();

		_ = directory.Write(".editorconfig", $"root = true\n\n[*.cs]\n{Key} = CA1822\n");
		_ = directory.Write("sln/.editorconfig", $"[*]\n{Key} = ZA0206, CA1822 ZA0206,,\n");

		ImmutableArray<string> nearer = Read(
			Path.Combine(directory.Root, "sln"),
			out string warnings
		);

		Assert.AreSequenceEqual(["ZA0206", "CA1822"], nearer);
		Assert.AreEqual(string.Empty, warnings);
		Assert.AreSequenceEqual(["CA1822"], Read(directory.Root, out _));
	}

	[TestMethod]
	public void AFileBelowTheSolutionDirectoryIsNotReadAndARootFileStopsTheSearch()
	{
		using TempDirectory directory = new();

		_ = directory.Write(".editorconfig", $"[*.cs]\n{Key} = CA1822\n");
		_ = directory.Write("sln/.editorconfig", "root = true\n");
		_ = directory.Write("sln/src/.editorconfig", $"[*.cs]\n{Key} = ZA0206\n");

		Assert.IsEmpty(Read(Path.Combine(directory.Root, "sln"), out _));
	}

	[TestMethod]
	[DataRow("root = true # stop here")]
	[DataRow("root : true # stop here")]
	[DataRow("ROOT = TRUE ; x")]
	public void ARootValueIsReadWithoutItsCommentAndItsCase(string root)
	{
		using TempDirectory directory = new();

		_ = directory.Write(".editorconfig", $"root = true\n[*]\n{Key} = CA1822\n");
		_ = directory.Write("sln/.editorconfig", $"{root}\n[*.cs]\nindent_style = tab\n");

		Assert.IsEmpty(Read(Path.Combine(directory.Root, "sln"), out _));
	}

	[TestMethod]
	public void AHeaderRoslynRejectsStartsNoSection()
	{
		using TempDirectory directory = new();

		_ = directory.Write(
			".editorconfig",
			$"root = true\n[*]\n{Key} = ZA0402\n[*.cs;x]\nstanza_conditional_block_padding = padded\n"
		);

		Assert.Throws<FormatRunException>(() => ReadUnderCSharpier(directory.Root));
	}

	[TestMethod]
	public void AnOptionOfAListedRuleBetweenAProjectAndTheSolutionDirectoryIsWarnedAbout()
	{
		using TempDirectory directory = new();
		const string padded = "[*.cs]\nstanza_conditional_block_padding = padded\n";

		_ = directory.Write(".editorconfig", $"root = true\n[*]\n{Key} = ZA0402\n");
		_ = directory.Write("src/.editorconfig", padded);
		_ = directory.Write("src/A/.editorconfig", padded);
		_ = directory.Write("src/A/Deep/.editorconfig", padded);
		_ = directory.Write("other/.editorconfig", padded);

		string project = directory.Write("src/A/A.csproj", "<Project />\n");

		// A link back to the root and a deep tree cost nothing, as the check never walks down.
		_ = TempDirectory.TryCreateDirectoryLink(
			Path.Combine(path1: directory.Root, path2: "src", path3: "A", path4: "loop"),
			directory.Root
		);

		_ = directory.Write(
			string.Join('/', Enumerable.Repeat("d", 200)) + "/.editorconfig",
			padded
		);

		string[] warnings = ReadWithProjects(directory.Root, [project, project]);

		Assert.HasCount(2, warnings);

		Assert.Contains(
			Path.Combine("src", "A", ".editorconfig")
				+ "(2): stanza-format does not read stanza_conditional_block_padding from this file.",

			warnings[0]
		);

		Assert.Contains(
			Path.Combine("src", ".editorconfig")
				+ "(2): stanza-format does not read stanza_conditional_block_padding from this file.",

			warnings[1]
		);
	}

	[TestMethod]
	public void ARootFileInAProjectEndsTheFilesCheckedForIt()
	{
		using TempDirectory directory = new();

		_ = directory.Write(".editorconfig", $"root = true\n[*]\n{Key} = ZA0402\n");

		_ = directory.Write(
			"src/.editorconfig",
			"[*.cs]\nstanza_conditional_block_padding = padded\n"
		);

		_ = directory.Write("src/A/.editorconfig", "root = true\n");

		string project = directory.Write("src/A/A.csproj", "<Project />\n");

		Assert.IsEmpty(ReadWithProjects(directory.Root, [project]));
	}

	[TestMethod]
	public void AProjectOutsideTheSolutionDirectoryHasOnlyItsOwnDirectoryChecked()
	{
		using TempDirectory directory = new();
		const string padded = "[*.cs]\nstanza_conditional_block_padding = padded\n";

		_ = directory.Write("sln/.editorconfig", $"root = true\n[*]\n{Key} = ZA0402\n");
		_ = directory.Write("lib/.editorconfig", padded);
		_ = directory.Write("lib/A/.editorconfig", padded);

		string project = directory.Write("lib/A/A.csproj", "<Project />\n");

		string warning = Assert.ContainsSingle(
			ReadWithProjects(Path.Combine(directory.Root, "sln"), [project])
		);

		Assert.Contains(
			Path.Combine("lib", "A", ".editorconfig")
				+ "(2): stanza-format does not read stanza_conditional_block_padding from this file.",

			warning
		);
	}

	[TestMethod]
	public void AFileTheRunAlreadyReadIsNotWarnedAboutForAProject()
	{
		using TempDirectory directory = new();

		_ = directory.Write(
			"x/.editorconfig",
			$"root = true\n[*]\n{Key} = ZA0402\nstanza_conditional_block_padding = tight\n"
		);

		_ = directory.Write("x/sln2/App.slnx", "<Solution />\n");

		string project = directory.Write("x/R.csproj", "<Project />\n");

		Assert.IsEmpty(ReadWithProjects(Path.Combine(directory.Root, "x", "sln2"), [project]));

		// The option in a root file above the solution directory, and the list in a nearer file.
		_ = directory.Write(
			"x/.editorconfig",
			"root = true\n[*]\nstanza_conditional_block_padding = tight\n"
		);

		_ = directory.Write("x/sln2/.editorconfig", $"[*]\n{Key} = ZA0402\n");

		Assert.IsEmpty(ReadWithProjects(Path.Combine(directory.Root, "x", "sln2"), [project]));
	}

	[TestMethod]
	public void AnEditorConfigFileThatCannotBeReadAtOrAboveTheSolutionDirectoryEndsTheRun()
	{
		using TempDirectory directory = new(editorConfig: false);

		string path = directory.Write(".editorconfig", $"root = true\n[*]\n{Key} = CA1822\n");

		using FileStream hold = new(
			path,
			mode: FileMode.Open,
			access: FileAccess.Read,
			share: FileShare.None
		);

		FormatRunException exception = Assert.Throws<FormatRunException>(() =>
			ReportOnlyKey.Read(directory.Root, FormatLayout.CSharpier, TextWriter.Null)
		);

		Assert.Contains("could not be read", exception.Message);

		// The same file above the solution's directory ends the run too.
		_ = directory.Write("sln/App.slnx", "<Solution />\n");

		Assert.Throws<FormatRunException>(() =>
			ReportOnlyKey.Read(
				Path.Combine(directory.Root, "sln"),
				FormatLayout.CSharpier,
				TextWriter.Null
			)
		);
	}

	[TestMethod]
	public void ARunThatNeedsTheProjectsReportsAFailedListingOnceBeforeAnyStep()
	{
		using TempDirectory directory = new(editorConfig: false);

		_ = directory.Write(
			".editorconfig",
			$"root = true\n[*]\n{Key} = ZA0402\nstanza_conditional_block_padding = tight\n"
		);

		_ = directory.Write("App.slnx", "<Solution><Project Path=\n");
		WriteCSharpierManifest(directory);
		TestGit.Init(directory.Root);
		TestGit.CommitAll(directory.Root);
		_ = directory.Write("A/Changed.cs", "class Changed;\n");

		(int exitCode, string output, string error) = Run(directory.Root, "App.slnx");

		Assert.AreEqual(2, exitCode, error + output);

		_ = Assert.ContainsSingle(
			error
				.Split('\n')
				.Where(static line => line.Contains("dotnet sln", StringComparison.Ordinal))
		);

		Assert.DoesNotContain("could not be listed", error);
		Assert.DoesNotContain("==>", output);
	}

	[TestMethod]
	public void ASolutionWhoseProjectsCannotBeListedSkipsOnlyTheCheckOfTheirFiles()
	{
		using TempDirectory directory = new();

		_ = directory.Write(".editorconfig", $"root = true\n[*]\n{Key} = ZA0402\n");

		using StringWriter error = new();

		ImmutableArray<string> ids = ReportOnlyKey.Read(
			solutionDirectory: directory.Root,
			layout: FormatLayout.CSharpier,
			error,

			listProjects: static () =>
				throw new FormatRunException("dotnet sln App.slnx list failed with exit code 1")
		);

		Assert.AreSequenceEqual(["ZA0402"], ids);

		Assert.Contains(
			"warning: the projects could not be listed, so their .editorconfig files were not checked",
			error.ToString()
		);

		using StringWriter silent = new();

		_ = ReportOnlyKey.Read(
			solutionDirectory: directory.Root,
			layout: FormatLayout.CSharpier,
			error: silent,
			listProjects: static () => null
		);

		Assert.AreEqual(string.Empty, silent.ToString());
	}

	[TestMethod]
	public void TheRefusalOfAListedRuleDoesNotWaitForTheProjectListing()
	{
		using TempDirectory directory = new();

		// A broken solution hides nothing, as the refusal comes before the listing.
		_ = directory.Write(
			".editorconfig",
			$"root = true\n[*]\n{Key} = ZA0402\nstanza_conditional_block_padding = padded\n"
		);

		Assert.Throws<FormatRunException>(() =>
			ReportOnlyKey.Read(
				solutionDirectory: directory.Root,
				layout: FormatLayout.CSharpier,
				error: TextWriter.Null,
				listProjects: static () => throw new InvalidOperationException()
			)
		);
	}

	[TestMethod]
	public void AFileThatCannotBeReadBelowTheSolutionDirectoryIsWarnedAboutAndTheRunGoesOn()
	{
		using TempDirectory directory = new();

		_ = directory.Write(".editorconfig", $"root = true\n[*]\n{Key} = ZA0402\n");

		string locked = directory.Write(
			"src/A/.editorconfig",
			"[*.cs]\nstanza_conditional_block_padding = padded\n"
		);

		string project = directory.Write("src/A/A.csproj", "<Project />\n");

		using FileStream hold = new(
			path: locked,
			mode: FileMode.Open,
			access: FileAccess.Read,
			share: FileShare.None
		);

		string warning = Assert.ContainsSingle(ReadWithProjects(directory.Root, [project]));
		Assert.Contains(Path.Combine("src", "A", ".editorconfig") + " could not be read", warning);
	}

	[TestMethod]
	public void AnEmptyValueANoneValueAndAnUnsetValueListNothing()
	{
		using TempDirectory directory = new();

		_ = directory.Write(".editorconfig", $"root = true\n[*.cs]\n{Key} =\n");
		Assert.IsEmpty(Read(directory.Root, out _));

		_ = directory.Write(".editorconfig", $"root = true\n[*.cs]\n{Key} =  nOnE  \n");
		Assert.IsEmpty(Read(directory.Root, out _));

		_ = directory.Write(
			".editorconfig",
			$"root = true\n[*.cs]\n{Key} = CA1822\n{Key} = unset\n"
		);

		Assert.IsEmpty(Read(directory.Root, out _));
	}

	[TestMethod]
	public void AnIdIsReadWithoutCaseAndListedInUppercase()
	{
		using TempDirectory directory = new();

		_ = directory.Write(
			".editorconfig",
			$"root = true\n[*.cs]\n{Key} = za0201, Ca1822 ZA0201\n"
		);

		Assert.AreSequenceEqual(["ZA0201", "CA1822"], Read(directory.Root, out _));
	}

	[TestMethod]
	public void AToolOnlyMarkupIdRunsNoDotnetFormatReportButAMarkupRuleTheAnalyzerReportsDoes()
	{
		ImmutableArray<FormatStep> toolOnly = Plan(s_check, ["ZA2901", "ZA2902"], hasMarkup: true);

		Assert.DoesNotContain("Listed rules", toolOnly.Select(static step => step.Title));

		Assert.AreEqual(
			"stanza-markup check . --format msbuild --diagnostics ZA2901,ZA2902",
			Show(toolOnly, "Listed rules (markup files)")
		);

		// The analyzer reports ZA2001 in a C# string literal of markup, so the dotnet format report reads it too.
		ImmutableArray<FormatStep> both = Plan(s_check, ["ZA2001", "ZA2902"], hasMarkup: true);

		Assert.AreEqual(
			"format App.slnx analyzers --verify-no-changes --severity info --diagnostics ZA2001 --no-restore --include ./",
			Show(both, "Listed rules")
		);
	}

	[TestMethod]
	[TestCategory("Repository")]
	public void TheToolOnlyMarkupIdsAreTheMarkupIdsNoAnalyzerDescriptorHas()
	{
		string descriptors = File.ReadAllText(
			RepositoryPaths.Below(
				"dotnet",
				"src",
				"Nickelony.Stanza.Analyzers",
				"DiagnosticDescriptors.cs"
			)
		);

		string[] withoutDescriptor =
		[
			.. typeof(FormatPlanner)
				.Assembly.GetType(
					"Nickelony.Stanza.Markup.Core.MarkupDiagnostics",
					throwOnError: true
				)!
				.GetFields()
				.Where(static field =>
					field.IsLiteral && field.Name.EndsWith("Id", StringComparison.Ordinal)
				)
				.Where(field =>
					!descriptors.Contains(
						$"id: MarkupDiagnostics.{field.Name},",
						StringComparison.Ordinal
					)
				)
				.Select(static field => (string)field.GetRawConstantValue()!)
				.Order(StringComparer.Ordinal),
		];

		Assert.AreSequenceEqual(withoutDescriptor, FormatPlanner.MarkupToolRules);
	}

	[TestMethod]
	[DataRow("--check")]
	[DataRow("--all")]
	public void UnderCSharpierARuleThatCSharpierUndoesCannotBeListed(string mode)
	{
		using TempDirectory directory = WriteProject($"[*.cs]\n{Key} = CA1822, za0201\n");
		WriteCSharpierManifest(directory);

		(int exitCode, string output, string error) = Run(directory.Root, mode, "App.slnx");

		Assert.AreEqual(2, exitCode, error + output);
		Assert.Contains($"lists ZA0201 in {Key}, but CSharpier removes what that rule adds", error);
		Assert.Contains("--layout whitespace", error);
		Assert.AreEqual(string.Empty, output);
	}

	[TestMethod]
	[DataRow("ZA0402", "", false)]
	[DataRow("ZA0402", "stanza_conditional_block_padding = tight\n", false)]
	[DataRow("ZA0402", "stanza_conditional_block_padding = Padded # with a comment\n", true)]
	[DataRow("ZA0016", "", true)]
	[DataRow("ZA0016", "stanza_commented_sibling_scope = blocks\n", true)]
	[DataRow("ZA0020", "", true)]
	[DataRow("ZA0015", "", false)]
	[DataRow("ZA0307", "", true)]
	[DataRow("ZA0305", "", false)]
	[DataRow("ZA1001", "", false)]
	[DataRow("ZA2009", "", true)]
	public void WhetherCSharpierUndoesARuleFollowsTheOptionsThatDecideIt(
		string id,
		string options,
		bool refused
	)
	{
		using TempDirectory directory = new();
		_ = directory.Write(".editorconfig", $"root = true\n[*.cs]\n{options}{Key} = {id}\n");

		if (refused)
		{
			FormatRunException exception = Assert.Throws<FormatRunException>(() =>
				ReadUnderCSharpier(directory.Root)
			);

			Assert.Contains($"lists {id} in {Key}", exception.Message);
		}
		else
		{
			Assert.AreSequenceEqual([id], ReadUnderCSharpier(directory.Root));
		}
	}

	[TestMethod]
	public void AnOptionIsReadAsTheListIsFromTheNearestFileAndTheSectionsThatNameEveryCSharpFile()
	{
		using TempDirectory directory = new();

		_ = directory.Write(
			".editorconfig",
			"root = true\n[*.cs]\nstanza_conditional_block_padding = padded\n[src/**.cs]\nstanza_conditional_block_padding = tight\n"
		);

		_ = directory.Write("sln/.editorconfig", $"[*]\n{Key} = ZA0402\n");

		Assert.Throws<FormatRunException>(() =>
			ReadUnderCSharpier(Path.Combine(directory.Root, "sln"))
		);

		_ = directory.Write(
			"sln/.editorconfig",
			$"[*]\n{Key} = ZA0402\nstanza_conditional_block_padding = tight\n"
		);

		Assert.AreSequenceEqual(
			["ZA0402"],
			ReadUnderCSharpier(Path.Combine(directory.Root, "sln"))
		);
	}

	[TestMethod]
	[TestCategory("Repository")]
	public void TheRulesThatCSharpierUndoesAreTheOnesTheFormatterPageLists()
	{
		string[] lines = File.ReadAllText(
				RepositoryPaths.Below("docs", "csharp", "Working-with-formatters.md")
			)
			.ReplaceLineEndings("\n")
			.Split('\n');

		string section = string.Join(
			'\n',

			lines
				.SkipWhile(static line => line != "## Layout that CSharpier undoes")
				.Skip(1)
				.TakeWhile(static line => !line.StartsWith("## ", StringComparison.Ordinal))
		);

		// A rule with no fix adds nothing for CSharpier to remove, so the run lets it be listed.
		string[] listed =
		[
			.. ReadListedRules(section)
				.Where(static entry =>
					!ReadRulePage(entry[..6])
						.Contains("[report-only rule]", StringComparison.Ordinal)
				),
		];

		Assert.AreSequenceEqual(
			listed,

			[
				.. FormatPlanner.CSharpierUndoneRules.Select(static rule =>
					$"{rule.Id} {rule.OptionKey} {rule.Value}".TrimEnd()
				),
			]
		);

		foreach (
			CSharpierUndoneRule rule in FormatPlanner.CSharpierUndoneRules.Where(static rule =>
				rule.OptionKey is not null
			)
		)
		{
			string page = File.ReadAllText(
				RepositoryPaths.Below("docs", "csharp", "options", $"{rule.OptionKey}.md")
			);

			Assert.Contains(
				$"rules/{rule.Id}-",
				page,
				$"The page of {rule.OptionKey} does not name {rule.Id}."
			);

			Assert.Contains(
				$"| `{rule.Value}`",
				page,
				$"The page of {rule.OptionKey} has no value {rule.Value}."
			);
		}
	}

	[TestMethod]
	[DataRow("Intro.\n - `ZA0141`", "ZA0141")]
	[DataRow("Intro.\n\n-\n  `ZA0141`", "ZA0141")]
	[DataRow("- `ZA0141`\n  - `ZA0151`", "ZA0141, ZA0151")]
	[DataRow("- `ZA0141`\n\n  - `ZA0151`", "ZA0141, ZA0151")]
	[DataRow("- `ZA0141`\n\t- `ZA0151`", "ZA0141, ZA0151")]
	[DataRow("- `ZA0141`\n\n  ~~~\n  - `ZA0151`\n  ~~~", "ZA0141")]
	[DataRow("Intro.\n\n```text\n- `ZA0141`\n\t\t+ b;\n```", "")]
	[DataRow("- text\n`ZA0141` as a lazy continuation", "ZA0141")]
	[DataRow("- text\n\n  More text\nand `ZA0141` lazily.", "ZA0141")]
	[DataRow("1. `ZA0141`\n2) `ZA0151`", "ZA0141, ZA0151")]
	[DataRow("-\t`ZA0141`", "ZA0141")]
	[DataRow("Intro `ZA0151`.\n\n- `ZA0141`\n\nAfter `ZA0161`.", "ZA0141")]
	[DataRow("Intro.\n\n    - `ZA0141` in an indented code block", "")]
	[DataRow(
		"- `ZA0402` with [`stanza_conditional_block_padding`](options/stanza_conditional_block_padding.md) set to `padded`",
		"ZA0402 stanza_conditional_block_padding padded"
	)]
	[DataRow("- ZA0141 in plain text", null)]
	[DataRow("> - `ZA0141` in a blockquote", null)]
	[DataRow("<!--\n- `ZA0141` in a comment\n-->", null)]
	[DataRow("```text\na\n```cs\nb\n```\n\n- `ZA0141`\n\n```\nc\n```", "ZA0141")]
	public void TheGuardReadsEveryListItemOfASection(string section, string? expected)
	{
		if (expected is null)
		{
			_ = Assert.Throws<AssertFailedException>(() => ReadListedRules(section));
			return;
		}

		Assert.AreEqual(expected, string.Join(", ", ReadListedRules(section)));
	}

	[TestMethod]
	public void ACommentAfterASectionHeaderEndsTheSectionBeforeIt()
	{
		using TempDirectory directory = new();

		_ = directory.Write(
			".editorconfig",
			$"root = true\n[*.cs]\n[*.md] # docs\n{Key} = CA1822\n"
		);

		Assert.IsEmpty(Read(directory.Root, out string warnings));

		Assert.Contains(
			$".editorconfig(4): stanza-format does not read {Key} in the section [*.md].",
			warnings
		);
	}

	[TestMethod]
	public void AColonSeparatesAKeyFromItsValueAsAnEqualsSignDoes()
	{
		using TempDirectory directory = new();

		_ = directory.Write(
			".editorconfig",
			$"root = true\n[*.cs]\nstanza_conditional_block_padding : padded\n{Key} : ZA0402\n"
		);

		Assert.AreSequenceEqual(["ZA0402"], Read(directory.Root, out _));
		Assert.Throws<FormatRunException>(() => ReadUnderCSharpier(directory.Root));
	}

	[TestMethod]
	public void AnOptionOfAListedRuleInANarrowerSectionIsSkippedWithAWarning()
	{
		using TempDirectory directory = new();

		_ = directory.Write(
			".editorconfig",
			$"root = true\n[*.cs]\n{Key} = ZA0402\n[src/**.cs]\nstanza_conditional_block_padding = padded\n"
		);

		using StringWriter error = new();

		Assert.AreSequenceEqual(
			["ZA0402"],
			ReportOnlyKey.Read(directory.Root, FormatLayout.CSharpier, error)
		);

		Assert.Contains(
			".editorconfig(5): stanza-format does not read stanza_conditional_block_padding in the section [src/**.cs]. stanza-format reads it to judge a listed rule",
			error.ToString()
		);
	}

	[TestMethod]
	[DataRow("[src/**.cs]")]
	[DataRow("[*.md]")]
	[DataRow("[*.{vb,fs}]")]
	[DataRow("[{ *.cs,*.vb}]")]
	[DataRow("[*.{ cs,vb}]")]
	[DataRow("[**/*.cs]")]
	[DataRow("[**/*.{cs,vb}]")]
	[DataRow("[*.c\\s]")]
	public void ASectionThatDoesNotNameEveryCSharpFileIsSkippedWithAWarning(string section)
	{
		using TempDirectory directory = new();
		_ = directory.Write(".editorconfig", $"root = true\n{section}\n{Key} = CA1822\n");

		Assert.IsEmpty(Read(directory.Root, out string warnings));
		Assert.Contains("warning: ", warnings);

		Assert.Contains(
			$".editorconfig(3): stanza-format does not read {Key} in the section {section}.",
			warnings
		);

		Assert.Contains("[*] or [*.cs] section", warnings);
	}

	[TestMethod]
	[DataRow("[*.{cs,vb}]")]
	[DataRow("[**]")]
	[DataRow("[**.cs]")]
	[DataRow("[{*.cs,*.vb}]")]
	[DataRow("[*.cs] # C sharp")]
	[DataRow("[*.cs] # see [docs]")]
	public void ASectionThatNamesEveryCSharpFileIsRead(string section)
	{
		using TempDirectory directory = new();
		_ = directory.Write(".editorconfig", $"root = true\n{section}\n{Key} = CA1822\n");

		Assert.AreSequenceEqual(["CA1822"], Read(directory.Root, out string warnings));
		Assert.AreEqual(string.Empty, warnings);
	}

	[TestMethod]
	[DataRow("ZA 0206 x")]
	[DataRow("ZA0206 # keep")]
	[DataRow("0206")]
	[DataRow("ZA")]
	[DataRow("-ZA0206")]
	public void AWordThatIsNoIdEndsTheRun(string value)
	{
		using TempDirectory directory = new();
		_ = directory.Write(".editorconfig", $"root = true\n[*.cs]\n{Key} = {value}\n");

		FormatRunException exception = Assert.Throws<FormatRunException>(() =>
			Read(directory.Root, out _)
		);

		Assert.Contains(
			$".editorconfig(3) sets {Key} to '{value}', which lists '",
			exception.Message
		);

		Assert.Contains("not a diagnostic ID such as ZA0206 or CA1822", exception.Message);
	}

	[TestMethod]
	public void ACheckPrintsAListedFindingApartAndPassesForIt()
	{
		using TempDirectory directory = WriteProject($"[*.cs]\n{Key} = CA1822\n");

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--check",
			"--layout",
			"none",
			"App.slnx"
		);

		Assert.AreEqual(0, exitCode, error + output);
		Assert.Contains("Listed rules, whose fixes no step applies: CA1822.", output);

		// The tool it runs prints the finding to standard error, after the heading on standard output.
		Assert.Contains("==> Listed rules", output);
		Assert.Contains("Old.cs(5,13): info CA1822", error);
		Assert.DoesNotContain("Old.cs(5,13): info CA1822", output);
		Assert.Contains("do not fail the check", output);
		Assert.Contains("The working tree is formatted.", output);
	}

	[TestMethod]
	public void ACheckStillFailsForAnotherFinding()
	{
		using TempDirectory directory = WriteProject($"[*.cs]\n{Key} = CA1822\n");

		_ = directory.Write(
			"A/Other.cs",
			"namespace A;\n\npublic class Other\n{\n\t[System.Obsolete]\n\tpublic static int Value() => 1;\n}\n"
		);

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--check",
			"--layout",
			"none",
			"App.slnx"
		);

		Assert.AreEqual(1, exitCode, error + output);
		Assert.Contains("Run stanza-format --all --layout none App.slnx", error);
	}

	[TestMethod]
	public void WithNoListTheSameFindingFailsTheCheck()
	{
		using TempDirectory directory = WriteProject(string.Empty);

		(int exitCode, _, string error) = Run(
			directory.Root,
			"--check",
			"--layout",
			"none",
			"App.slnx"
		);

		Assert.AreEqual(1, exitCode, error);
	}

	[TestMethod]
	public void AWriteRunOfOnlyListedFindingsLeavesTheFileAndPasses()
	{
		using TempDirectory directory = WriteProject($"[*.cs]\n{Key} = CA1822 CA1041\n");
		string before = directory.Read("A/Old.cs");

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--all",
			"--layout",
			"none",
			"App.slnx"
		);

		Assert.AreEqual(0, exitCode, error + output);
		Assert.AreEqual(before, directory.Read("A/Old.cs"));
		Assert.Contains("==> Listed rules", output);
		Assert.Contains("Formatting finished", output);
	}

	[TestMethod]
	public void AWriteRunWithoutTheRuleListedAppliesItsFix()
	{
		using TempDirectory directory = WriteProject($"[*.cs]\n{Key} = CA1041\n");

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--all",
			"--layout",
			"none",
			"App.slnx"
		);

		Assert.AreEqual(0, exitCode, error + output);
		Assert.Contains("static int Unused", directory.Read("A/Old.cs"));
	}

	[TestMethod]
	public void AMalformedListEndsTheRunWithExitCodeTwo()
	{
		using TempDirectory directory = WriteProject($"[*.cs]\n{Key} = not an id\n");

		(int exitCode, _, string error) = Run(
			directory.Root,
			"--check",
			"--layout",
			"none",
			"App.slnx"
		);

		Assert.AreEqual(2, exitCode, error);
		Assert.Contains("error: ", error);
		Assert.Contains($"sets {Key} to 'not an id'", error);
	}

	[TestMethod]
	public void AnIdThatNamesNoRuleChangesNothing()
	{
		using TempDirectory directory = WriteProject($"[*.cs]\n{Key} = XX9999\n");

		(int exitCode, string output, string error) = Run(
			directory.Root,
			"--check",
			"--layout",
			"none",
			"App.slnx"
		);

		Assert.AreEqual(1, exitCode, error + output);
	}

	private static void WriteCSharpierManifest(TempDirectory directory)
	{
		_ = directory.Write(
			".config/dotnet-tools.json",

			"""
			{
			  "version": 1,
			  "tools": { "csharpier": { "version": "1.1.2", "commands": ["csharpier"] } }
			}
			"""
		);
	}

	private static string[] ReadWithProjects(string directory, ImmutableArray<string> projects)
	{
		using StringWriter error = new();

		Assert.AreSequenceEqual(
			["ZA0402"],

			ReportOnlyKey.Read(
				solutionDirectory: directory,
				layout: FormatLayout.CSharpier,
				error,
				listProjects: () => projects
			)
		);

		return error
			.ToString()
			.ReplaceLineEndings("\n")
			.Split('\n', StringSplitOptions.RemoveEmptyEntries);
	}

	private static ImmutableArray<string> ReadUnderCSharpier(string directory) =>
		ReportOnlyKey.Read(directory, FormatLayout.CSharpier, TextWriter.Null);

	private static string ReadRulePage(string id)
	{
		string directory = id.StartsWith("ZA20", StringComparison.Ordinal)
			? RepositoryPaths.Below("docs", "markup", "rules")
			: RepositoryPaths.Below("docs", "csharp", "rules");

		return File.ReadAllText(Directory.GetFiles(directory, $"{id}-*.md").Single());
	}

	private static TempDirectory WriteProject(string editorConfig)
	{
		TempDirectory directory = new();

		_ = directory.Write(".editorconfig", "root = true\n\n" + editorConfig);
		_ = directory.Write("App.slnx", """<Solution><Project Path="A/A.csproj" /></Solution>""");

		_ = directory.Write(
			"A/A.csproj",

			"""
			<Project Sdk="Microsoft.NET.Sdk">
				<PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>
			</Project>
			"""
		);

		// CA1822 marks Unused as a member that can be static; its fix writes the keyword.
		_ = directory.Write(
			"A/Old.cs",

			"""
			namespace A;

			public class Old
			{
				public int Unused() => 1;
			}
			"""
		);

		TestGit.Init(directory.Root);

		return directory;
	}

	private static ImmutableArray<string> Read(string directory, out string warnings)
	{
		using StringWriter error = new();
		ImmutableArray<string> ids = ReportOnlyKey.Read(directory, FormatLayout.None, error);

		warnings = error.ToString().ReplaceLineEndings("\n");
		return ids;
	}

	private static FormatFacts BuildFacts(string[] reportOnly, bool hasMarkup)
	{
		return new(
			Solution: "App.slnx",
			HasMarkup: hasMarkup,
			SelectedFiles: [],
			InScopeFiles: [],
			SkippedSources: [],
			CompiledFiles: [new("src/A/A.cs", "src/A/A.csproj", "net8.0|")]
		)
		{
			ReportOnly = [.. reportOnly],
		};
	}

	private static ImmutableArray<FormatStep> Plan(
		FormatOptions options,
		string[] reportOnly,
		bool hasMarkup = false
	)
	{
		return FormatPlanner.Plan(
			options,
			BuildFacts(reportOnly, hasMarkup),
			FormatPlanner.ResolveLayout(options, hasCSharpier: true)
		);
	}

	private static string Show(ImmutableArray<FormatStep> steps, string title)
	{
		return string.Join(
			'\n',

			steps
				.First(step => step.Title == title)
				.Commands.Select(static command => string.Join(' ', command))
		);
	}

	private static (int ExitCode, string Output, string Error) Run(
		string workingDirectory,
		params string[] args
	)
	{
		using StringWriter output = new();
		using StringWriter error = new();

		int exitCode = FormatTool.Run(
			args,
			output,
			error,
			workingDirectory,
			cancellationToken: CancellationToken.None
		);

		return (
			exitCode,
			output.ToString().ReplaceLineEndings("\n"),
			error.ToString().ReplaceLineEndings("\n")
		);
	}

	// The formatters page links a C# rule beside it under rules/, and a markup rule under ../markup/rules/.
	// A rule as a link to its page, as a reference link, or in code ticks without a link.
	[GeneratedRegex(
		@"\[`(?<id>ZA\d{4})`\]\((?:\.\./markup/)?rules/\k<id>-[^)]*\)|\[`(?<id>ZA\d{4})`\]\[[^\]]*\]|(?<!\[)`(?<id>ZA\d{4})`(?!\])",
		RegexOptions.CultureInvariant
	)]
	private static partial Regex NamedRule();

	// A link to another section of the page, whose text may name a rule that the section does not list.
	[GeneratedRegex(@"\[[^\]]*\]\(#[^)]*\)", RegexOptions.CultureInvariant)]
	private static partial Regex AnchorLink();

	[GeneratedRegex(@"^\[[^\]]+\]:.*$", RegexOptions.CultureInvariant | RegexOptions.Multiline)]
	private static partial Regex ReferenceDefinition();

	// A list marker, with its indentation, and the gap after it or the end of the line.
	[GeneratedRegex(
		@"^(?<indent>[ \t]*)(?<marker>\d+[.)]|[-*+])(?:[ \t]+|$)",
		RegexOptions.CultureInvariant
	)]
	private static partial Regex ListMarker();

	/// <summary>Reads the rules a section's list items name, with the value each states.</summary>
	/// <remarks>
	/// It fails on a marker outside its items or a rule it cannot place, so no item goes unread.
	/// </remarks>
	private static string[] ReadListedRules(string text)
	{
		// Fenced code holds no list item, whatever its lines start with.
		string section = FencedCode().Replace(text.ReplaceLineEndings("\n"), "");

		List<string> items = [];
		List<string> outside = [];

		// The column where the open item's text starts, or -1 outside an item.
		int content = -1;
		bool afterBlank = true;

		bool inComment = false;

		foreach (string line in section.Split('\n'))
		{
			if (string.IsNullOrWhiteSpace(line))
			{
				afterBlank = true;
				continue;
			}

			// An HTML comment is outside every item, so a marker in it fails below.
			if (inComment || line.TrimStart().StartsWith("<!--", StringComparison.Ordinal))
			{
				inComment = !line.Contains("-->", StringComparison.Ordinal);
				outside.Add(line);

				content = -1;
				afterBlank = false;

				continue;
			}

			Match marker = ListMarker().Match(line);
			int indent = ReadColumn(line[..(line.Length - line.TrimStart().Length)]);

			// A marker indented less than code, and less than the open item's text, starts a top-level item.
			if (marker.Success && indent <= 3 && (content < 0 || indent < content))
			{
				items.Add(line);

				content =
					ReadColumn(marker.Groups["indent"].Value + marker.Groups["marker"].Value) + 1;
			}
			else if (content >= 0 && (indent >= content || !afterBlank))
			{
				// A line indented to the item's text, or a lazy continuation, belongs to the item.
				items[^1] += "\n" + line;
			}
			else
			{
				outside.Add(line);
				content = -1;
			}

			afterBlank = false;
		}

		Assert.IsEmpty(
			outside.Where(static line =>
				(
					ListMarker().IsMatch(line)
					&& ReadColumn(ListMarker().Match(line).Groups["indent"].Value) <= 3
				) || Blockquote().IsMatch(line)
			),

			"The section holds a list item the guard cannot read."
		);

		// An ID in plain text, or in a form the parse does not read, would leave a rule out unseen.
		string placed = AnchorLink()
			.Replace(ReferenceDefinition().Replace(NamedRule().Replace(section, ""), ""), "");

		Assert.IsEmpty(
			RuleId().Matches(placed).Select(static match => match.Value),
			"The section names a rule the guard cannot read."
		);

		List<string> listed = [];

		foreach (string item in items)
		{
			Match condition = OptionCondition().Match(item);

			string stated = condition.Success
				? $" {condition.Groups["key"].Value} {condition.Groups["value"].Value}"
				: string.Empty;

			listed.AddRange(
				NamedRule().Matches(item).Select(match => match.Groups["id"].Value + stated)
			);
		}

		return [.. listed.Distinct().Order(StringComparer.Ordinal)];
	}

	[GeneratedRegex(
		@"^[ \t]*(```|~~~).*?^[ \t]*\1[`~]*[ \t]*$",
		RegexOptions.CultureInvariant | RegexOptions.Multiline | RegexOptions.Singleline
	)]
	private static partial Regex FencedCode();

	// A blockquote, whose list items the parse does not read.
	[GeneratedRegex(@"^[ \t]{0,3}>", RegexOptions.CultureInvariant)]
	private static partial Regex Blockquote();

	/// <summary>
	/// The column after the text, as Markdown counts a tab to the next multiple of four.
	/// </summary>
	private static int ReadColumn(string text)
	{
		return text.Aggregate(
			0,
			static (column, character) => character == '\t' ? column + 4 - (column % 4) : column + 1
		);
	}

	[GeneratedRegex(@"ZA\d{4}", RegexOptions.CultureInvariant)]
	private static partial Regex RuleId();

	[GeneratedRegex(
		@"\]\(options/(?<key>stanza_\w+)\.md\) set to `(?<value>[^`]+)`",
		RegexOptions.CultureInvariant
	)]
	private static partial Regex OptionCondition();
}
