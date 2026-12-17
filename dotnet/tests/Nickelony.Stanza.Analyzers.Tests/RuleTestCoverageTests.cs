using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.BlankLines;
using Nickelony.Stanza.Analyzers.Braces;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests;

/// <summary>
/// Guards that each rule has a fixture of its own, read from what each test's harness runs drove.
/// </summary>
[TestClass]
public sealed class RuleTestCoverageTests
{
	/// <summary>The category that CI's quick gate filters out; no rule's home is in it.</summary>
	internal const string MatrixCategory = "Matrix";

	// A filtered run leaves tests out, and a failed or timed-out test cuts its runs short,
	// so the guard judges only a run of which every test passed or was skipped.
	// It stays an assembly cleanup, since a test could not see the whole parallel run; MSTest reports it under the test that ended last.
	// A condition attribute would keep a test from starting and the guard from running, so T6 bans one in this project.
	[AssemblyCleanup]
	public static void EachRuleHasAFixtureOfItsOwn()
	{
		string? results = Environment.GetEnvironmentVariable("STANZA_RULE_COVERAGE_RESULTS");

		if (FindUnfinishedTest() is { } test)
		{
			WriteMarker(results, test, count: 0);
			return;
		}

		JudgeCoverage(
			results,
			runs: HarnessRecord.Runs,
			homes: GetHomes(),
			crossCutting: GetCrossCutting()
		);
	}

	private static void JudgeCoverage(
		string? results,
		IEnumerable<RecordedRun> runs,
		IReadOnlyDictionary<string, string> homes,
		IReadOnlySet<RecordedTest> crossCutting
	)
	{
		RecordedRun[] judged =
		[
			.. runs.Where(run => run.Test.Class != nameof(RuleTestCoverageTests)),
		];

		List<string> problems = FindProblems(judged, homes, crossCutting);

		GuardAssert.None(
			problems,
			"RuleTestCoverageTests found the tests short of what each rule and each fix needs",
			"MSTest reports an assembly cleanup under the test that ended last, which is not the test at fault."
		);

		WriteMarker(results, unfinished: null, judged.Length);
	}

	private static void WriteMarker(string? results, RecordedTest? unfinished, int count)
	{
		if (results is null)
			return;

		string path = Path.Combine(results, "rule-coverage.txt");

		// A second cleanup must never replace the first one's verdict.
		using StreamWriter writer = new(File.Open(path, FileMode.CreateNew, FileAccess.Write));

		writer.Write(
			unfinished is null
				? $"judged {count} runs"
				: $"skipped because {unfinished.Class}.{unfinished.Method} did not finish"
		);
	}

	[TestMethod]
	public void TheMarkerNamesTheUnfinishedTestOrCountsOnlyTheRunsJudged()
	{
		using TempDirectory skipped = new(editorConfig: false);
		using TempDirectory judged = new(editorConfig: false);

		WriteMarker(skipped.Root, new RecordedTest("SomeTests", "TimesOut"), count: 0);

		RecordedRun[] runs =
		[
			Run(className: "SeparateMemberGroupsTests", method: "Reproduces", rule: "ZA0017"),
			Quiet(className: "SeparateMemberGroupsTests", rule: "ZA0017"),
			Quiet(className: nameof(RuleTestCoverageTests), rule: "ZA0017"),
		];

		JudgeCoverage(
			results: judged.Root,
			runs,
			homes: Homes(("ZA0017", "SeparateMemberGroupsTests")),
			crossCutting: ImmutableHashSet<RecordedTest>.Empty
		);

		Assert.AreEqual(
			"skipped because SomeTests.TimesOut did not finish",
			skipped.Read("rule-coverage.txt")
		);

		Assert.AreEqual("judged 2 runs", judged.Read("rule-coverage.txt"));

		Assert.ThrowsExactly<IOException>(() =>
			WriteMarker(skipped.Root, unfinished: null, count: 3)
		);
	}

	[TestMethod]
	public void TheCoverageGuardIsTheOneAssemblyCleanupOfTheProject()
	{
		MethodInfo[] cleanups =
		[
			.. typeof(RuleTestCoverageTests)
				.Assembly.GetTypes()
				.SelectMany(type =>
					type.GetMethods(
						BindingFlags.Instance
							| BindingFlags.Static
							| BindingFlags.Public
							| BindingFlags.NonPublic
							| BindingFlags.DeclaredOnly
					)
				)
				.Where(method => method.GetCustomAttribute<AssemblyCleanupAttribute>() is not null),
		];

		MethodInfo guard = Assert.ContainsSingle(cleanups);

		Assert.AreEqual(nameof(EachRuleHasAFixtureOfItsOwn), guard.Name);
		Assert.AreEqual(typeof(RuleTestCoverageTests), guard.DeclaringType);
	}

	[TestMethod]
	public async Task TheRecordNamesTheRunningTest()
	{
		const string source = """
			class C
			{
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SeparateMemberGroupsAnalyzer>(
			source,
			TestRuleSets.GroupingRules
		);

		RecordedRun run = HarnessRecord.Runs.Single(run => run.Reads == result.Reads);

		Assert.AreEqual(
			new RecordedTest(nameof(RuleTestCoverageTests), nameof(TheRecordNamesTheRunningTest)),
			run.Test
		);

		Assert.AreEqual(DiagnosticDescriptors.SeparateMemberGroups.Id, run.Rules.Single());
		Assert.IsFalse(run.WasRead, "The harness's own reads counted as the test's.");

		_ = result.FixedText;

		Assert.IsTrue(run.WasRead, "A read by the test went unrecorded.");
	}

	[TestMethod]
	public void TheRecordKeepsTheReadsOfARunAndNotItsResult()
	{
		(WeakReference result, ResultReads reads) = RecordARun();

		GC.Collect();
		GC.WaitForPendingFinalizers();
		GC.Collect();

		Assert.IsFalse(result.IsAlive, "The record holds the result of a run for the process.");

		Assert.IsTrue(
			HarnessRecord.Runs.Any(run => run.Reads == reads),
			"The run went unrecorded."
		);
	}

	[TestMethod]
	public async Task ARunDrivesEachRuleItsOptionsEnableWhetherOrNotItReports()
	{
		const string source = """
			class C
			{

				void M()
				{
					DoThing();
				}
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.RemoveBracePadding,
				DiagnosticDescriptors.CollapseEmptyBlocks
			)
		);

		RecordedRun run = HarnessRecord.Runs.Single(run => run.Reads == result.Reads);

		Assert.Contains(DiagnosticDescriptors.RemoveBracePadding.Id, run.Reported);
		Assert.DoesNotContain(DiagnosticDescriptors.CollapseEmptyBlocks.Id, run.Reported);
		Assert.Contains(DiagnosticDescriptors.CollapseEmptyBlocks.Id, run.Rules);
	}

	[TestMethod]
	public async Task EachHarnessEntryPointRecordsTheRunsItMakes()
	{
		const string source = """
			class C
			{
				void M()
				{
					DoThing();
				}
			}
			""";

		await AssertRecordsAsync(
			nameof(RoslynTestHarness.AssertFixAllPerIdSettlesAsync),
			() => RoslynTestHarness.AssertFixAllPerIdSettlesAsync(source, source)
		);

		await AssertRecordsAsync(
			nameof(RoslynTestHarness.RunAllWithCancellationAsync),

			() =>
				RoslynTestHarness.RunAllWithCancellationAsync(
					source,
					new IdleAnalyzer(),
					CancellationToken.None
				)
		);

		await AssertRecordsAsync(
			nameof(RoslynTestHarness.RunOverDocumentsAsync),
			() => RoslynTestHarness.RunOverDocumentsAsync([source])
		);

		await AssertRecordsAsync(
			nameof(RoslynTestHarness.CountOfferedFixesAsync),

			() =>
				RoslynTestHarness.CountOfferedFixesAsync(
					source,
					DiagnosticDescriptors.SeparateMemberGroups,
					new TextSpan(0, 1)
				)
		);
	}

	[TestMethod]
	public async Task ARunDoesNotDriveARuleASeverityDisables()
	{
		const string source = """
			class C
			{
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAsync<SeparateMemberGroupsAnalyzer>(
			source,

			new Dictionary<string, ReportDiagnostic>
			{
				[DiagnosticDescriptors.SeparateMemberGroups.Id] = ReportDiagnostic.Suppress,
			}
		);

		RecordedRun run = HarnessRecord.Runs.Single(run => run.Reads == result.Reads);

		Assert.IsEmpty(run.Rules);
	}

	[TestMethod]
	public async Task ABulkKeyThatSetsNoneSwitchesOffEachRuleThatShipsOn()
	{
		string categoryKey =
			$"dotnet_analyzer_diagnostic.category-{DiagnosticDescriptors.SeparateImportSection.Category}.severity";

		const string bulkKey = "dotnet_analyzer_diagnostic.severity";

		RunOptions[] switchedOff =
		[
			Both() with
			{
				AnalyzerConfigOptions = new Dictionary<string, string> { [bulkKey] = "none" },
			},

			Both() with
			{
				AnalyzerConfigOptions = new Dictionary<string, string> { [categoryKey] = "none" },
			},

			Both() with
			{
				TreeOptions = new Dictionary<string, ReportDiagnostic>
				{
					[bulkKey] = ReportDiagnostic.Suppress,
				},
			},

			Both() with
			{
				GlobalOptions = new Dictionary<string, ReportDiagnostic>
				{
					[categoryKey] = ReportDiagnostic.Suppress,
				},
			},
		];

		foreach (RunOptions options in switchedOff)
			Assert.IsEmpty(await DriveAsync(options), "A bulk key left a rule driven.");
	}

	[TestMethod]
	public async Task ABulkKeyNeverSwitchesOnARuleThatShipsOff()
	{
		ImmutableHashSet<string> driven = await DriveAsync(
			Both() with
			{
				AnalyzerConfigOptions = new Dictionary<string, string>
				{
					["dotnet_analyzer_diagnostic.severity"] = "warning",
				},
			}
		);

		Assert.AreSequenceEqual([DiagnosticDescriptors.SeparateImportSection.Id], driven);
	}

	[TestMethod]
	public async Task ARulesOwnKeyBeatsItsCategoryKeyWhichBeatsTheBulkKey()
	{
		string categoryKey =
			$"dotnet_analyzer_diagnostic.category-{DiagnosticDescriptors.SeparateImportSection.Category}.severity";

		string ownKey =
			$"dotnet_diagnostic.{DiagnosticDescriptors.SeparateImportSection.Id}.severity";

		const string bulkKey = "dotnet_analyzer_diagnostic.severity";

		ImmutableHashSet<string> ownOverBulk = await DriveAsync(
			Both() with
			{
				AnalyzerConfigOptions = new Dictionary<string, string>
				{
					[bulkKey] = "none",
					[ownKey] = "warning",
				},
			}
		);

		ImmutableHashSet<string> categoryOverBulk = await DriveAsync(
			Both() with
			{
				AnalyzerConfigOptions = new Dictionary<string, string>
				{
					[bulkKey] = "none",
					[categoryKey] = "warning",
				},
			}
		);

		ImmutableHashSet<string> categoryUnderBulk = await DriveAsync(
			Both() with
			{
				AnalyzerConfigOptions = new Dictionary<string, string>
				{
					[bulkKey] = "warning",
					[categoryKey] = "none",
				},
			}
		);

		Assert.Contains(DiagnosticDescriptors.SeparateImportSection.Id, ownOverBulk);
		Assert.Contains(DiagnosticDescriptors.SeparateImportSection.Id, categoryOverBulk);
		Assert.IsEmpty(categoryUnderBulk);
	}

	// A run of two analyzers asks for no severity, so a rule that ships off is in it and stays off.
	private static RunOptions Both() =>
		new([new SeparateImportSectionAnalyzer(), new RemoveRedundantBracesAnalyzer()]);

	private static async Task<ImmutableHashSet<string>> DriveAsync(RunOptions options)
	{
		AnalyzerRunResult result = await RoslynTestHarness.ReportAsync("class C\n{\n}\n", options);
		return HarnessRecord.Runs.Single(run => run.Reads == result.Reads).Rules;
	}

	[TestMethod]
	public void ARunInWhichATestFailedOrNeverEndedIsLeftToThatTestsOwnRow()
	{
		RecordedTest[] declared = [new("SomeTests", "Passes"), new("SomeTests", "TimesOut")];

		Assert.IsNull(
			FindUnfinishedTest(declared, started: declared, finished: declared, matrixTests: [])
		);

		Assert.AreEqual(
			declared[1],

			FindUnfinishedTest(
				declared,
				started: declared,
				finished: [declared[0]],
				matrixTests: []
			)
		);

		Assert.AreEqual(
			declared[0],
			FindUnfinishedTest(declared, started: [], finished: [], matrixTests: [])
		);
	}

	[TestMethod]
	public void EveryTestOfTheConfigurationMatrixIsAMatrixTest()
	{
		string[] methods =
		[
			.. typeof(ConfigurationMatrixTests)
				.GetMethods()
				.Where(method => method.GetCustomAttribute<TestMethodAttribute>() is not null)
				.Select(method => method.Name),
		];

		Assert.IsNotEmpty(methods);

		foreach (string method in methods)
		{
			Assert.Contains(
				new RecordedTest(nameof(ConfigurationMatrixTests), method),
				GetMatrixTests()
			);
		}
	}

	[TestMethod]
	public void ARunThatFilteredOutTheMatrixIsJudgedAndOneThatCutAMatrixTestShortIsNot()
	{
		RecordedTest home = new("SomeTests", "Passes");
		RecordedTest matrix = new("MatrixTests", "TimesOut");

		RecordedTest[] declared = [home, matrix];
		RecordedTest[] filtered = [matrix];

		Assert.IsNull(
			FindUnfinishedTest(declared, started: [home], finished: [home], matrixTests: filtered)
		);

		Assert.AreEqual(
			matrix,
			FindUnfinishedTest(declared, started: declared, finished: [home], matrixTests: filtered)
		);

		Assert.AreEqual(
			matrix,
			FindUnfinishedTest(declared, started: [home], finished: [home], matrixTests: [])
		);

		Assert.AreEqual(
			home,

			FindUnfinishedTest(
				declared,
				started: [matrix],
				finished: [matrix],
				matrixTests: filtered
			)
		);
	}

	[TestMethod]
	public void ASingleRuleTestOutsideItsRulesHomeIsFound()
	{
		RecordedRun[] runs =
		[
			Run(className: "SeparateMemberGroupsTests", method: "Reproduces", rule: "ZA0017"),
			Quiet(className: "SeparateMemberGroupsTests", rule: "ZA0017"),
			Run(className: "BraceFamilyTests", method: "Drives", rule: "ZA0017", reported: []),
		];

		List<string> problems = FindProblems(runs, Homes(("ZA0017", "SeparateMemberGroupsTests")));

		Assert.HasCount(1, problems);
		Assert.Contains("BraceFamilyTests.Drives", problems[0]);
	}

	[TestMethod]
	public void ATestMarkedCrossCuttingIsNotSentToItsRulesHome()
	{
		RecordedRun[] runs =
		[
			Run(className: "SeparateMemberGroupsTests", method: "Reproduces", rule: "ZA0017"),
			Quiet(className: "SeparateMemberGroupsTests", rule: "ZA0017"),
			Run(className: "BraceFamilyTests", method: "Vehicle", rule: "ZA0017", reported: []),
			Run(className: "BraceFamilyTests", method: "Drives", rule: "ZA0017", reported: []),
		];

		List<string> problems = FindProblems(
			runs,
			Homes(("ZA0017", "SeparateMemberGroupsTests")),
			crossCutting: ImmutableHashSet.Create(new RecordedTest("BraceFamilyTests", "Vehicle"))
		);

		Assert.HasCount(1, problems);
		Assert.Contains("BraceFamilyTests.Drives", problems[0]);
	}

	[TestMethod]
	public void ATestThatRunsAFixAndNeverReadsItsTextIsFound()
	{
		RecordedRun[] runs =
		[
			Run(className: "SeparateMemberGroupsTests", method: "Reproduces", rule: "ZA0017"),
			Quiet(className: "SeparateMemberGroupsTests", rule: "ZA0017"),

			Run(
				className: "SeparateMemberGroupsTests",
				method: "Counts",
				rule: "ZA0017",
				read: false,
				fixedTheSource: true
			),

			Run(
				className: "SeparateMemberGroupsTests",
				method: "Pins",
				rule: "ZA0017",
				fixedTheSource: true
			),
		];

		List<string> problems = FindProblems(runs, Homes(("ZA0017", "SeparateMemberGroupsTests")));

		Assert.HasCount(1, problems);
		Assert.Contains("SeparateMemberGroupsTests.Counts", problems[0]);
	}

	[TestMethod]
	public void ARuleThatItsHomeNeverLeavesQuietIsFound()
	{
		RecordedRun[] runs =
		[
			Run(className: "SeparateMemberGroupsTests", method: "Reports", rule: "ZA0017"),
			Run(className: "SeparateMultiLineConstructsTests", method: "Reports", rule: "ZA0001"),
			Quiet(className: "SeparateMultiLineConstructsTests", rule: "ZA0001"),
		];

		List<string> problems = FindProblems(
			runs,

			Homes(
				("ZA0017", "SeparateMemberGroupsTests"),
				("ZA0001", "SeparateMultiLineConstructsTests")
			)
		);

		Assert.HasCount(1, problems);
		Assert.Contains("ZA0017", problems[0]);
		Assert.Contains("quiet", problems[0]);
	}

	[TestMethod]
	public void ARuleThatNoReadRunReportsAloneIsFound()
	{
		RecordedRun[] runs =
		[
			Run(
				className: "SeparateMemberGroupsTests",
				method: "Unread",
				rule: "ZA0017",
				read: false
			),

			Run(
				className: "SeparateMemberGroupsTests",
				method: "Mixed",
				rule: "ZA0017",
				reported: ["ZA0017", "ZA0001"]
			),

			Run(
				className: "SeparateMultiLineConstructsTests",
				method: "Reproduces",
				rule: "ZA0001"
			),

			Quiet(className: "SeparateMemberGroupsTests", rule: "ZA0017"),
			Quiet(className: "SeparateMultiLineConstructsTests", rule: "ZA0001"),
		];

		List<string> problems = FindProblems(
			runs,

			Homes(
				("ZA0017", "SeparateMemberGroupsTests"),
				("ZA0001", "SeparateMultiLineConstructsTests")
			)
		);

		Assert.HasCount(1, problems);
		Assert.Contains("ZA0017", problems[0]);
	}

	[TestMethod]
	public void ADataDrivenFamilyTestMayDriveEachRuleOfItsFamily()
	{
		RecordedRun[] runs =
		[
			Run(className: "SiblingRuleSetContractTests", method: "Rows", rule: "ZA0102"),
			Run(className: "SiblingRuleSetContractTests", method: "Rows", rule: "ZA0112"),
			Run(className: "KeepMultiLineAccessorsTogetherTests", method: "Joins", rule: "ZA0102"),

			Run(
				className: "KeepMultiLineSwitchSectionsTogetherTests",
				method: "Joins",
				rule: "ZA0112"
			),

			Quiet(className: "KeepMultiLineAccessorsTogetherTests", rule: "ZA0102"),
			Quiet(className: "KeepMultiLineSwitchSectionsTogetherTests", rule: "ZA0112"),
		];

		ImmutableDictionary<string, string> homes = Homes(
			("ZA0102", "KeepMultiLineAccessorsTogetherTests"),
			("ZA0112", "KeepMultiLineSwitchSectionsTogetherTests")
		);

		Assert.IsEmpty(FindProblems(runs, homes));
	}

	[TestMethod]
	public void ARuleThatOnlyARunOutsideItsHomeReproducesIsFound()
	{
		RecordedRun[] runs =
		[
			Run(className: nameof(RuleSpanTests), method: "Reports", rule: "ZA0017"),
			Run(className: "SiblingRuleSetContractTests", method: "Rows", rule: "ZA0017"),
			Run(className: "SiblingRuleSetContractTests", method: "Rows", rule: "ZA0001"),
			Run(className: "SeparateMultiLineConstructsTests", method: "Separates", rule: "ZA0001"),
			Quiet(className: "SeparateMemberGroupsTests", rule: "ZA0017"),
			Quiet(className: "SeparateMultiLineConstructsTests", rule: "ZA0001"),
		];

		List<string> problems = FindProblems(
			runs,

			Homes(
				("ZA0017", "SeparateMemberGroupsTests"),
				("ZA0001", "SeparateMultiLineConstructsTests")
			),

			crossCutting: ImmutableHashSet.Create(
				new RecordedTest(nameof(RuleSpanTests), "Reports")
			)
		);

		Assert.HasCount(1, problems);
		Assert.Contains("ZA0017", problems[0]);
		Assert.Contains("reproduced", problems[0]);
	}

	// A test drives one rule alone when every run it made drove that rule and no other,
	// and the fixture that reproduces a rule is a run in the rule's home
	// that its test read and that reported that rule alone.
	private static List<string> FindProblems(
		RecordedRun[] judged,
		IReadOnlyDictionary<string, string> homes,
		IReadOnlySet<RecordedTest>? crossCutting = null
	)
	{
		crossCutting ??= ImmutableHashSet<RecordedTest>.Empty;

		List<string> problems = [];

		foreach (IGrouping<RecordedTest, RecordedRun> test in judged.GroupBy(run => run.Test))
		{
			string[] rules =
			[
				.. test.SelectMany(run => run.Rules).Where(homes.ContainsKey).Distinct(),
			];

			if (
				rules.Length == 1
				&& !IsCrossCutting(test.Key, crossCutting)
				&& homes[rules[0]] != test.Key.Class
			)
			{
				problems.Add(
					$"{test.Key.Class}.{test.Key.Method} drives {rules[0]} alone, so it belongs in {homes[rules[0]]}."
				);
			}
		}

		foreach (
			(string rule, string home) in homes.OrderBy(pair => pair.Key, StringComparer.Ordinal)
		)
		{
			bool reproduced = judged.Any(run =>
				run.Test.Class == home
				&& run.WasRead
				&& run.Reported.Contains(rule)
				&& run.Reported.All(id => id == rule || !homes.ContainsKey(id))
			);

			if (!reproduced)
			{
				problems.Add(
					$"{rule} is reproduced by no fixture: no run in {home} that its test read reported it alone."
				);
			}

			// A quiet fixture is the rule's own analyzer run on a source it leaves alone.
			bool quiet = judged.Any(run =>
				run.Test.Class == home
				&& run.WasRead
				&& run.Rules.SetEquals([rule])
				&& !run.Reported.Contains(rule)
			);

			if (!quiet)
			{
				problems.Add(
					$"{rule} has no quiet fixture: no run in {home} that its test read drove it alone and left it silent."
				);
			}
		}

		// A fix that changed its source writes text, and the test that ran it has to pin that text.
		foreach (
			IGrouping<RecordedTest, RecordedRun> test in judged
				.Where(run =>
					run.Reads is { FixedTheSource: true, FixedTextWasRead: false }
					&& !IsCrossCutting(run.Test, crossCutting)
				)
				.GroupBy(run => run.Test)
		)
		{
			problems.Add(
				$"{test.Key.Class}.{test.Key.Method} runs a fix that changes its source and never reads the fixed text."
			);
		}

		return problems;
	}

	private static bool IsCrossCutting(
		RecordedTest test,
		IReadOnlySet<RecordedTest> crossCutting
	) => crossCutting.Any(marked => marked.Class == test.Class && marked.Method == test.Method);

	private static ImmutableHashSet<RecordedTest> GetCrossCutting()
	{
		return
		[
			.. typeof(RuleTestCoverageTests)
				.Assembly.GetTypes()
				.SelectMany(type =>
					type.GetMethods()
						.Where(method =>
							method.GetCustomAttribute<CrossCuttingAttribute>() is not null
						)
						.Select(method => new RecordedTest(type.Name, method.Name))
				),
		];
	}

	private static ImmutableDictionary<string, string> GetHomes()
	{
		return RoslynTestHarness.AllAnalyzers.ToImmutableDictionary(
			analyzer => analyzer.SupportedDiagnostics.Single().Id,
			analyzer => analyzer.GetType().Name[..^"Analyzer".Length] + "Tests"
		);
	}

	// A test that failed or timed out ends its runs early, so the guard would report the fixtures it cut short.
	private static RecordedTest? FindUnfinishedTest()
	{
		return FindUnfinishedTest(
			declared: GetDeclaredTests(),
			started: HarnessRecord.Started,
			finished: HarnessRecord.Finished,
			matrixTests: GetMatrixTests()
		);
	}

	// A filter can leave out the Matrix category, which holds no rule's home,
	// so the guard needs only the tests of that category that started.
	private static RecordedTest? FindUnfinishedTest(
		IEnumerable<RecordedTest> declared,
		ICollection<RecordedTest> started,
		ICollection<RecordedTest> finished,
		ICollection<RecordedTest> matrixTests
	)
	{
		return declared
			.Where(test => !matrixTests.Contains(test) || started.Contains(test))
			.FirstOrDefault(test => !finished.Contains(test));
	}

	// A test takes the category from its own attribute or from its class's.
	private static HashSet<RecordedTest> GetMatrixTests()
	{
		return
		[
			.. from type in typeof(RuleTestCoverageTests).Assembly.GetTypes()
			from method in type.GetMethods()
			where
				method.GetCustomAttribute<TestMethodAttribute>() is not null
				&& (IsMatrix(type) || IsMatrix(method))
			select new RecordedTest(type.Name, method.Name),
		];
	}

	private static bool IsMatrix(MemberInfo member)
	{
		return member
			.GetCustomAttributes<TestCategoryBaseAttribute>()
			.Any(attribute => attribute.TestCategories.Contains(MatrixCategory));
	}

	private static IEnumerable<RecordedTest> GetDeclaredTests()
	{
		return typeof(RuleTestCoverageTests)
			.Assembly.GetTypes()
			.Where(type =>
				type.GetCustomAttribute<TestClassAttribute>() is not null
				&& type.GetCustomAttribute<IgnoreAttribute>() is null
			)
			.SelectMany(type =>
				type.GetMethods()
					.Where(method =>
						method.GetCustomAttribute<TestMethodAttribute>() is not null
						&& method.GetCustomAttribute<IgnoreAttribute>() is null
					)
					.Select(method => new RecordedTest(type.Name, method.Name))
			);
	}

	// The result is out of reach once this returns, so the collection above can tell whether the record holds it.
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static (WeakReference Result, ResultReads Reads) RecordARun()
	{
		AnalyzerRunResult result = new([], "fixed");

		HarnessRecord.Add(
			options: new RunOptions(Analyzers: []),
			diagnostics: [],
			result,
			source: "source"
		);

		_ = result.FixedText;

		return (new WeakReference(result), result.Reads);
	}

	private static RecordedRun Run(
		string className,
		string method,
		string rule,
		ImmutableHashSet<string>? reported = null,
		bool read = true,
		bool fixedTheSource = false
	)
	{
		AnalyzerRunResult result = new([], fixedTheSource ? "fixed" : "source");
		result.Track("source");

		if (read)
			_ = result.FixedText;

		return new RecordedRun(
			Test: new RecordedTest(Class: className, Method: method),
			Rules: [rule],
			Reported: reported ?? [rule],
			Reads: result.Reads
		);
	}

	private static async Task AssertRecordsAsync(string entryPoint, Func<Task> run)
	{
		RecordedTest test = new(
			nameof(RuleTestCoverageTests),
			nameof(EachHarnessEntryPointRecordsTheRunsItMakes)
		);

		int before = HarnessRecord.Runs.Count(recorded => recorded.Test == test);

		await run();

		Assert.IsGreaterThan(
			before,
			HarnessRecord.Runs.Count(recorded => recorded.Test == test),
			$"{entryPoint} recorded no run."
		);
	}

	private static RecordedRun Quiet(string className, string rule) =>
		Run(className, method: "Stays", rule, reported: []);

	private static ImmutableDictionary<string, string> Homes(
		params (string Rule, string Home)[] homes
	) => homes.ToImmutableDictionary(home => home.Rule, home => home.Home);

	// The RS rules guard analyzers that ship, and the fake below never ships.
#pragma warning disable RS1036, RS1038, RS1041, RS2008
	// Registers nothing, so the run only has to hold it among the others.
	[DiagnosticAnalyzer(LanguageNames.CSharp)]
	private sealed class IdleAnalyzer : DiagnosticAnalyzer
	{
		private static readonly DiagnosticDescriptor s_descriptor = new(
			id: "ZA9994",
			title: "A diagnostic that is never reported",
			messageFormat: "Never reported",
			category: "Test",
			defaultSeverity: DiagnosticSeverity.Warning,
			isEnabledByDefault: true
		);

		public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
		[s_descriptor];

		public override void Initialize(AnalysisContext context)
		{
			context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
			context.EnableConcurrentExecution();
		}
	}
#pragma warning restore RS1036, RS1038, RS1041, RS2008
}
