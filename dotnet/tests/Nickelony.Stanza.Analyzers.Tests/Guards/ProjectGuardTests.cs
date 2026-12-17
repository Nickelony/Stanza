using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Guards;

/// <summary>Guards that the project files, the solution and the package agree.</summary>
[TestClass]
[TestCategory("Repository")]
public sealed partial class ProjectGuardTests
{
	private static readonly HashSet<string> s_unanalyzedProjects = new(StringComparer.Ordinal)
	{
		"Nickelony.Stanza.Analyzers",
		"Nickelony.Stanza.Analyzers.CodeFixes",
		"Nickelony.Stanza.Analyzers.Package",
	};

	private static readonly string[] s_attachedProjects =
	[
		"Nickelony.Stanza.Analyzers",
		"Nickelony.Stanza.Analyzers.CodeFixes",
	];

	// A run of the whole suite evaluates a dozen projects at once beside the rest of the tests, so a slow machine needs minutes, and the runner's own timeout is five.
	private static readonly TimeSpan s_evaluationLimit = TimeSpan.FromMinutes(4);

	[GeneratedRegex("<Project Path=\"(?<path>[^\"]+)\"", RegexOptions.CultureInvariant)]
	private static partial Regex SolutionProject();

	[TestMethod]
	public async Task EveryProjectButTheAnalyzersOwnRunsTheAnalyzerAndItsFixes()
	{
		string[] projects =
		[
			.. SolutionProject()
				.Matches(File.ReadAllText(RepositoryPaths.Below("dotnet", "Nickelony.Stanza.slnx")))
				.Select(match => match.Groups["path"].Value),
		];

		string[][] attached = await Task.WhenAll(projects.Select(ReadAttachedAnalyzersAsync));

		Dictionary<string, string[]> byProject = [];

		for (int index = 0; index < projects.Length; index++)
			byProject[Path.GetFileNameWithoutExtension(projects[index])] = attached[index];

		GuardAssert.None(
			FindAttachmentProblems(byProject),
			"The analyzer and its fixes are not attached as Directory.Build.props states"
		);
	}

	[TestMethod]
	public void AProjectThatHoldsThePairAgainstItsPlaceOrLacksItIsFound()
	{
		string[] pair = [.. s_attachedProjects];

		Dictionary<string, string[]> sound = new()
		{
			["Nickelony.Stanza.Analyzers"] = [],
			["Nickelony.Stanza.Analyzers.Package"] = [],
			["Nickelony.Stanza.Markup"] = pair,
		};

		Assert.IsEmpty(FindAttachmentProblems(sound));

		Dictionary<string, string[]> flipped = new()
		{
			["Nickelony.Stanza.Analyzers"] = pair,
			["Nickelony.Stanza.Markup"] = [],
		};

		Assert.HasCount(2, FindAttachmentProblems(flipped));
	}

	[TestMethod]
	public void AProjectThatKeepsOnlyHalfThePairOrTheSameReferenceTwiceIsFound()
	{
		string[] analyzer = ["Nickelony.Stanza.Analyzers"];

		Dictionary<string, string[]> half = new()
		{
			["Nickelony.Stanza.Markup"] = analyzer,
			["Nickelony.Stanza.Format"] = [.. analyzer, .. analyzer],
		};

		Assert.HasCount(2, FindAttachmentProblems(half));
	}

	// The evaluated pair of each project, by name: the props file attaches it, and a project or a targets file can still detach it.
	private static List<string> FindAttachmentProblems(
		IReadOnlyDictionary<string, string[]> attachedByProject
	)
	{
		List<string> problems = [];

		foreach ((string name, string[] attached) in attachedByProject)
		{
			string[] expected = s_unanalyzedProjects.Contains(name) ? [] : s_attachedProjects;

			if (!attached.SequenceEqual(expected))
			{
				problems.Add(
					$"{name} does not attach the analyzer and its fixes as Directory.Build.props does."
				);
			}
		}

		return problems;
	}

	// The self-check runs the analyzers over their own sources, so a source it leaves out is one they never judge.
	[TestMethod]
	public async Task TheSelfCheckCompilesEachSourceOfTheAnalyzersAndTheirFixes()
	{
		string[] compiled = await ReadCompiledFilesAsync(
			Path.Combine(
				"tests",
				"Nickelony.Stanza.Analyzers.SelfCheck",
				"Nickelony.Stanza.Analyzers.SelfCheck.csproj"
			)
		);

		foreach (
			string project in new[]
			{
				"Nickelony.Stanza.Analyzers",
				"Nickelony.Stanza.Analyzers.CodeFixes",
				"Nickelony.Stanza.Markup.Core",
			}
		)
		{
			string directory = RepositoryPaths.Below("dotnet", "src", project);

			string[] missing =
			[
				.. RepositoryFiles
					.Under(directory, "*.cs")
					.Where(source => !compiled.Contains(source, StringComparer.OrdinalIgnoreCase)),
			];

			Assert.IsNotEmpty(
				compiled,
				"The self-check compiles no file, so the check below would pass vacuously."
			);

			GuardAssert.None(missing, $"The self-check leaves out sources of {project}");
		}
	}

	// A loop that never ends in an analyzer would run to the job's limit, since the token of a harness run is only read.
	[TestMethod]
	public async Task EachTestProjectRunsUnderTheSharedTestTimeout()
	{
		string[] projects =
		[
			.. RepositoryFiles.Under(RepositoryPaths.Below("dotnet", "tests"), "*.csproj"),
		];

		string shared = Path.GetFullPath(
			RepositoryPaths.Below("dotnet", "tests", "test.runsettings")
		);

		int testProjects = 0;

		foreach (string project in projects)
		{
			string name = Path.GetFileNameWithoutExtension(project);
			bool isNamedForTests = name.EndsWith(".Tests", StringComparison.Ordinal);

			using JsonDocument document = await EvaluateAsync(
				project,
				"-getProperty:IsTestProject,RunSettingsFilePath"
			);

			JsonElement properties = document.RootElement.GetProperty("Properties");

			Assert.AreEqual(
				isNamedForTests,
				properties.GetProperty("IsTestProject").GetString() == "true",
				$"{name} is a test project exactly when its name ends in .Tests."
			);

			if (isNamedForTests)
			{
				testProjects++;

				Assert.AreEqual(
					shared,
					Path.GetFullPath(properties.GetProperty("RunSettingsFilePath").GetString()!),
					$"{name} does not run under the shared settings."
				);
			}
		}

		Assert.IsGreaterThan(
			0,
			testProjects,
			"No test project is found, so the check above would pass vacuously."
		);

		var settings = XDocument.Load(RepositoryPaths.Below("dotnet", "tests", "test.runsettings"));

		bool isMilliseconds = int.TryParse(
			s: settings.Descendants("TestTimeout").Single().Value,
			style: System.Globalization.NumberStyles.None,
			provider: System.Globalization.CultureInfo.InvariantCulture,
			result: out int timeout
		);

		// Ten minutes is under any job limit, and a timeout of zero would stop no test.
		Assert.IsTrue(
			isMilliseconds && timeout is > 0 and <= 600_000,
			$"TestTimeout is {timeout}."
		);
	}

	// The default of five minutes would stop a soak of many seeds, so each soak test states the timeout it runs under.
	[TestMethod]
	public void EachSoakTestStatesItsTimeoutInsteadOfTakingTheDefaultOfFiveMinutes() =>
		Assert.IsEmpty(SoakRun.FindUntimed(typeof(ProjectGuardTests).Assembly));

	[TestMethod]
	public void TheVersionIsDeclaredOnceAsALiteral()
	{
		var properties = XDocument.Load(RepositoryPaths.Below("dotnet", "Directory.Build.props"));
		var targets = XDocument.Load(RepositoryPaths.Below("dotnet", "Directory.Build.targets"));

		foreach (string name in new[] { "Version", "AssemblyVersion" })
		{
			Assert.DoesNotContain(
				"$(",
				ReadBuildProperty(properties, "Directory.Build.props", name),
				$"{name} is not a literal version."
			);

			Assert.IsEmpty(
				targets.Descendants(name),
				$"Directory.Build.targets sets {name} a second time."
			);
		}
	}

	// An npm tarball and a Python wheel carry the LICENSE at the root of their package.
	[TestMethod]
	public void EachPackageOfAnotherEcosystemCarriesTheLicenseOfTheRepositoryByteForByte()
	{
		byte[] license = File.ReadAllBytes(RepositoryPaths.Below("LICENSE"));

		foreach (
			string package in new[]
			{
				Path.Combine("js", "eslint-plugin"),
				Path.Combine("js", "stylelint-config"),
				"py",
			}
		)
		{
			string path = RepositoryPaths.Below(package, "LICENSE");

			Assert.IsTrue(File.Exists(path), $"{package} has no LICENSE.");

			Assert.IsTrue(
				license.AsSpan().SequenceEqual(File.ReadAllBytes(path)),
				$"{package}/LICENSE differs from the LICENSE of the repository."
			);
		}
	}

	[TestMethod]
	public void TheSolutionListsExactlyTheProjectsOfThisRepository()
	{
		string[] projects =
		[
			.. SolutionProject()
				.Matches(File.ReadAllText(RepositoryPaths.Below("dotnet", "Nickelony.Stanza.slnx")))
				.Select(match => match.Groups["path"].Value)
				.OrderBy(path => path, StringComparer.Ordinal),
		];

		string[] files =
		[
			.. RepositoryFiles
				.Under(RepositoryPaths.Root(), "*.csproj")
				.Select(file =>
					Path.GetRelativePath(RepositoryPaths.Below("dotnet"), file).Replace('\\', '/')
				)
				.OrderBy(path => path, StringComparer.Ordinal),
		];

		Assert.AreSequenceEqual(
			files,
			projects,
			"The solution does not list every project file of this repository."
		);
	}

	[TestMethod]
	[DataRow(false, "net8.0")]
	[DataRow(true, "net10.0")]
	public async Task TheAnalyzerTestsUseTheRuntimeForTheirRoslynLeg(bool newest, string target)
	{
		using JsonDocument document = await EvaluateAsync(
			"tests/Nickelony.Stanza.Analyzers.Tests/Nickelony.Stanza.Analyzers.Tests.csproj",
			$"-p:StanzaNewestRoslyn={newest}",
			"-getProperty:TargetFramework,StanzaRoslynVersion"
		);

		Assert.AreEqual(
			target,

			document
				.RootElement.GetProperty("Properties")
				.GetProperty("TargetFramework")
				.GetString()
		);
	}

	[TestMethod]
	public void TheRoslynVersionFloorMatchesWhatTheAnalyzerReadmeAdvertises()
	{
		var packages = XDocument.Load(RepositoryPaths.Below("dotnet", "Directory.Packages.props"));

		// The analyzers build against the version the unconditioned property names; a test leg may raise it.
		string version = packages
			.Descendants("StanzaRoslynVersion")
			.Single(element => element.Parent?.Attribute("Condition") is null)
			.Value.Trim();

		string[] parts = version.Split('.');

		Assert.IsGreaterThanOrEqualTo(2, parts.Length, $"'{version}' is not a version.");

		string floor = $"{parts[0]}.{parts[1]}";

		string readme = RepositoryPaths.Below(
			"dotnet",
			"src",
			"Nickelony.Stanza.Analyzers",
			"README.md"
		);

		Assert.Contains(
			$"Roslyn {floor}",
			File.ReadAllText(readme),
			"The analyzer readme does not advertise the Roslyn floor the package is built for."
		);
	}

	private static string ReadBuildProperty(XDocument document, string file, string name)
	{
		XElement[] elements = [.. document.Descendants(name)];

		Assert.HasCount(1, elements, $"{file} does not declare {name} exactly once.");

		return elements[0].Value.Trim();
	}

	private static async Task<string[]> ReadCompiledFilesAsync(string project)
	{
		using JsonDocument document = await EvaluateAsync(project, "-getItem:Compile");

		return
		[
			.. document
				.RootElement.GetProperty("Items")
				.GetProperty("Compile")
				.EnumerateArray()
				.Select(item => item.GetProperty("FullPath").GetString() ?? string.Empty),
		];
	}

	private static async Task<JsonDocument> EvaluateAsync(
		string project,
		params string[] selections
	)
	{
		ProcessStartInfo start = new(DotnetHost.Executable)
		{
			WorkingDirectory = RepositoryPaths.Below("dotnet"),
			RedirectStandardError = true,
			RedirectStandardOutput = true,
			UseShellExecute = false,
		};

		start.ArgumentList.Add("msbuild");
		start.ArgumentList.Add(project);

		foreach (string selection in selections)
			start.ArgumentList.Add(selection);

		RunResult result = await ChildProcess.RunAsync(
			start,
			$"dotnet msbuild {project}",
			s_evaluationLimit
		);

		Assert.AreEqual(0, result.ExitCode, result.Error + result.Output);

		return JsonDocument.Parse(result.Output);
	}

	// The evaluated items, because Directory.Build.props attaches the pair and a project can only update it.
	private static async Task<string[]> ReadAttachedAnalyzersAsync(string project)
	{
		using JsonDocument document = await EvaluateAsync(
			project,
			"-getItem:ProjectReference,EditorConfigFiles,PackageVersion"
		);

		JsonElement items = document.RootElement.GetProperty("Items");

		Assert.Contains(
			PresetFiles.ToPath("stanza.warning"),

			items
				.GetProperty("EditorConfigFiles")
				.EnumerateArray()
				.Select(file => file.GetProperty("FullPath").GetString()),

			$"{project} does not load the shipped Stanza preset at warning."
		);

		Assert.AreEqual(
			Path.GetFileNameWithoutExtension(project).EndsWith(".Tests", StringComparison.Ordinal),

			items
				.GetProperty("PackageVersion")
				.EnumerateArray()
				.Any(package => package.GetProperty("Identity").GetString() == "System.Text.Json"),

			$"{project} should pin System.Text.Json only if it runs tests."
		);

		if (!items.TryGetProperty("ProjectReference", out JsonElement references))
			return [];

		return
		[
			.. references
				.EnumerateArray()
				.Where(reference =>
					reference.GetProperty("OutputItemType").GetString() == "Analyzer"
				)
				.Select(reference => reference.GetProperty("Filename").GetString() ?? string.Empty)
				.Order(StringComparer.Ordinal),
		];
	}
}
