using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Convergence;

public sealed partial class ConvergenceTests
{
	// The statements that the keep rule joins, beside the lone and tight statements that the joined run regroups.
	// `_start` and the property written through it share a root, which joins them where assignments split by target.
	// The first block sits whole in a conditional, the second holds a conditional statement, and neither is judged for all views.
	private const string KeptStatementsSource = """
		class C
		{
			int _count;
			int Total { get; set; }
			System.Text.StringBuilder _start, _end;

			async System.Threading.Tasks.Task M(int value)
			{
				int width = 0;

				int height = 0;
				string name = "";

				string title = "";

				DoThing();
				DoThing();

				Build(1);


				Build(2);
				Build(3);

				var first = 1;

				var second = 2;
				Assert.AreEqual(1, first);

				Assert.AreEqual(2, second);
				await Load();

				await Save();
				_count = 1;

				_count = 2;
				Total = 3;

				Total = 4;
				_start = new System.Text.StringBuilder();

				_start.Capacity = 1;
				_end = new System.Text.StringBuilder();
				_end.Capacity = 2;
				Events.Changed += DoThing;

				Events.Closed += DoThing;
				return;
			}

			void CheckAssertions(int width, int height, int depth)
			{
				Assert.AreEqual(1, width);

				Assert.AreEqual(2, height);

				Assert.AreEqual(3, depth);
			}

			void Whole()
			{
		#if VIEW
				int a = 0;

				int b = 0;
				string c = "";
		#endif
			}

			void Mixed()
			{
		#if VIEW
				DoThing();
		#endif
				int d = 0;

				int e = 0;
				string f = "";
			}

			void Crossing()
			{
				DoThing();

				DoThing();
				using IDisposable first = Open();
				IDisposable second = Open();
				string third = "";
				Build(1);
			}
		}
		""";

	// The modifier rule and the same-type rule read runs of fields that cross, so a blank line of one ends the run of the other.
	private const string KeptCrossingMembersSource = """
		class E
		{
			public void First() { }

			public void Second() { }

			public void Third() { }

			public void Fourth() { }
			internal string _name;
			private string _title;
			event System.Action Changed;
		}
		""";

	// The crossing members repeated, each group with its own names, so the crossings of one group sit beside those of the next.
	private static string BuildKeptCrossingMembersSource(int groups)
	{
		string members = string.Concat(
			Enumerable
				.Range(0, groups)
				.Select(index =>
					$"\tpublic void First{index}() {{ }}\n\n\tpublic void Second{index}() {{ }}\n\n\tpublic void Third{index}() {{ }}\n\n\tpublic void Fourth{index}() {{ }}\n\tinternal string _name{index};\n\tprivate string _title{index};\n\tevent System.Action Changed{index};\n"
				)
		);

		return "class E\n{\n" + members + "}\n";
	}

	// Joined members regroup for the member, modifier, declaration and same-type rules alike.
	// The last class puts a loose gap beside fields whose modifier and same-type runs cross.
	private const string KeptMembersSource = """
		class C
		{
			private int _first;

			private int _second;
			public int Third;

			public int Fourth;
			public string Name { get; set; }

			public string Title { get; set; }
			public int Count { get; set; }

			public static int Shared;

			public static int Other;
			const int Limit = 1;

			const int Cap = 2;
			public string Label;

			public int Size;
			public string Tag;
			public void Run() { }

			public void Stop() { }
			private void Reset() { }
		}

		class D
		{
		#if VIEW
			int _a;

			int _b;
			string _c;
		#endif
		}

		class E
		{
			public void First() { }

			public void Second() { }
			internal string _name;
			private string _title;
			event System.Action Changed;
		}
		""";

	// A statement rule reads the runs of its own kind and the neighbors beside them, so the rules sit in two groups of the kinds that meet.
	// The declaration and call rules meet the assertion and await ones, and the assertion, await, assignment and subscription rules meet each other.
	private static readonly DiagnosticDescriptor[] s_keptDeclarationAndCallReaders =
	[
		DiagnosticDescriptors.SeparateDeclarationRuns,
		DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
		DiagnosticDescriptors.SeparateInvocationRuns,
		DiagnosticDescriptors.SeparateAssertionRuns,
		DiagnosticDescriptors.SeparateAwaitRuns,
	];

	private static readonly DiagnosticDescriptor[] s_keptAssertionAndAssignmentReaders =
	[
		DiagnosticDescriptors.SeparateAssertionRuns,
		DiagnosticDescriptors.SeparateAwaitRuns,
		DiagnosticDescriptors.SeparateEventSubscriptionRuns,
		DiagnosticDescriptors.SeparateAssignmentRuns,
	];

	// The member rules the keep rule reads, with the declaration rules that ask for the gaps of fields.
	private static readonly DiagnosticDescriptor[] s_keptMemberReaders =
	[
		DiagnosticDescriptors.SeparateMemberGroups,
		DiagnosticDescriptors.SeparateModifierGroups,
		DiagnosticDescriptors.SeparateDeclarationRuns,
		DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
	];

	// The gather rules beside the keep rule, and the cap of blank lines in a row, which all remove the same gaps.
	private static readonly DiagnosticDescriptor[] s_keptStatementReadersBesideGather =
	[
		DiagnosticDescriptors.SeparateDeclarationRuns,
		DiagnosticDescriptors.SeparateInvocationRuns,
		DiagnosticDescriptors.SeparateAssignmentRuns,
		DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
	];

	// The kinds the gather matrix leaves out, which an await or a subscription makes: their states cost as much again.
	private static readonly DiagnosticDescriptor[] s_keptAwaitAndSubscriptionReadersBesideGather =
	[
		DiagnosticDescriptors.SeparateDeclarationRuns,
		DiagnosticDescriptors.SeparateAwaitRuns,
		DiagnosticDescriptors.SeparateEventSubscriptionRuns,
		DiagnosticDescriptors.SeparateAssignmentRuns,
	];

	// The rules that end a stanza or keep a gap, which a joined run can leave to another rule.
	private static readonly DiagnosticDescriptor[] s_keptGuardJumpAndBaseCallReaders =
	[
		DiagnosticDescriptors.SeparateInvocationRuns,
		DiagnosticDescriptors.SeparateJumpStatement,
		DiagnosticDescriptors.SeparateBaseCall,
		DiagnosticDescriptors.SeparateGuardClauses,
	];

	private static readonly DiagnosticDescriptor[] s_keptBesideStatements =
	[
		DiagnosticDescriptors.GatherRunOfLooseStatements,
		DiagnosticDescriptors.CollapseExtraBlankLines,
	];

	private static readonly DiagnosticDescriptor[] s_keptBesideMembers =
	[
		DiagnosticDescriptors.GatherRunOfLooseMembers,
		DiagnosticDescriptors.CollapseExtraBlankLines,
	];

	// The guard, the base call and the jump each end a stanza at a gap that the joined run can ask for as well.
	private const string KeptGuardsSource = """
		class B
		{
			public virtual void M() { }
		}

		class C : B
		{
			public override void M()
			{
				base.M();
				Do(1);

				Do(2);
				Do(3);
			}

			void Guard(string text)
			{
				if (text == null) return;
				Do(1);

				Do(2);
			}

			int Jump()
			{
				Do(1);

				Do(2);
				return 1;
			}

			void Do(int value) { }
		}
		""";

	private static string WithView(string view, string source) =>
		view.Length == 0 ? source : view + "\n" + source;

	private static IEnumerable<(
		string Enabled,
		bool CrLf,
		string View,
		string Targets
	)> BuildKeptStatementStates(DiagnosticDescriptor[] readers, bool split = true)
	{
		return from state in RuleStates.BuildRows([
				.. readers,
				DiagnosticDescriptors.KeepRunOfStatementsTogether,
			])
			from view in new[] { "", "#define VIEW" }
			from targets in split ? new[] { "merge", "split" } : ["merge"]
			select (state.Enabled, state.CrLf, view, targets);
	}

	public static IEnumerable<(
		string Enabled,
		bool CrLf,
		string View,
		string Targets
	)> DeclarationAndCallStates =>
		BuildKeptStatementStates(s_keptDeclarationAndCallReaders, split: false);

	[TestMethod]
	[TestCategory(RuleStates.Category)]
	[DynamicData(nameof(DeclarationAndCallStates))]
	public Task KeptRunsOfStatementsSettleOnOneTextWithTheDeclarationAndCallRules(
		string enabled,
		bool crlf,
		string view,
		string targets
	)
	{
		return AssertKeptRunsSettleAsync(
			source: WithView(view, KeptStatementsSource),
			readers: s_keptDeclarationAndCallReaders,
			keep: DiagnosticDescriptors.KeepRunOfStatementsTogether,
			beside: [],
			targets,
			enabled,
			crlf
		);
	}

	public static IEnumerable<(
		string Enabled,
		bool CrLf,
		string View,
		string Targets
	)> AssertionAndAssignmentStates =>
		BuildKeptStatementStates(s_keptAssertionAndAssignmentReaders);

	[TestMethod]
	[TestCategory(RuleStates.Category)]
	[DynamicData(nameof(AssertionAndAssignmentStates))]
	public Task KeptRunsOfStatementsSettleOnOneTextWithTheAssertionAwaitAndAssignmentRules(
		string enabled,
		bool crlf,
		string view,
		string targets
	)
	{
		return AssertKeptRunsSettleAsync(
			source: WithView(view, KeptStatementsSource),
			readers: s_keptAssertionAndAssignmentReaders,
			keep: DiagnosticDescriptors.KeepRunOfStatementsTogether,
			beside: [],
			targets,
			enabled,
			crlf
		);
	}

	public static IEnumerable<(string Enabled, bool CrLf)> GuardJumpAndBaseCallStates =>
		RuleStates.BuildRows([
			.. s_keptGuardJumpAndBaseCallReaders,
			DiagnosticDescriptors.KeepRunOfStatementsTogether,
		]);

	[TestMethod]
	[TestCategory(RuleStates.Category)]
	[DynamicData(nameof(GuardJumpAndBaseCallStates))]
	public Task KeptRunsOfStatementsSettleOnOneTextWithTheGuardJumpAndBaseCallRules(
		string enabled,
		bool crlf
	)
	{
		return AssertKeptRunsSettleAsync(
			source: KeptGuardsSource,
			readers: s_keptGuardJumpAndBaseCallReaders,
			keep: DiagnosticDescriptors.KeepRunOfStatementsTogether,
			beside: [],
			targets: "merge",
			enabled,
			crlf
		);
	}

	public static IEnumerable<(
		string Enabled,
		bool CrLf,
		string View,
		string Targets
	)> GatherStates => BuildKeptStatementStates(s_keptStatementReadersBesideGather);

	[TestMethod]
	[TestCategory(RuleStates.Category)]
	[DynamicData(nameof(GatherStates))]
	public Task KeptRunsOfStatementsSettleBesideTheGatherRules(
		string enabled,
		bool crlf,
		string view,
		string targets
	)
	{
		return AssertKeptRunsSettleAsync(
			source: WithView(view, KeptStatementsSource),
			readers: s_keptStatementReadersBesideGather,
			keep: DiagnosticDescriptors.KeepRunOfStatementsTogether,
			beside: s_keptBesideStatements,
			targets,
			enabled,
			crlf
		);
	}

	public static IEnumerable<(
		string Enabled,
		bool CrLf,
		string View,
		string Targets
	)> GatherAwaitStates => BuildKeptStatementStates(s_keptAwaitAndSubscriptionReadersBesideGather);

	[TestMethod]
	[TestCategory(RuleStates.Category)]
	[DynamicData(nameof(GatherAwaitStates))]
	public Task KeptRunsOfStatementsSettleBesideTheGatherRulesWithTheAwaitAndSubscriptionRules(
		string enabled,
		bool crlf,
		string view,
		string targets
	)
	{
		return AssertKeptRunsSettleAsync(
			source: WithView(view, KeptStatementsSource),
			readers: s_keptAwaitAndSubscriptionReadersBesideGather,
			keep: DiagnosticDescriptors.KeepRunOfStatementsTogether,
			beside: s_keptBesideStatements,
			targets,
			enabled,
			crlf
		);
	}

	public static IEnumerable<(string Enabled, bool CrLf, string View)> MemberViewStates =>
		from state in MemberStates
		from view in new[] { "", "#define VIEW" }
		select (state.Enabled, state.CrLf, view);

	[TestMethod]
	[TestCategory(RuleStates.Category)]
	[DynamicData(nameof(MemberViewStates))]
	public Task KeptRunsOfMembersSettleOnOneTextWithTheRulesTheyRead(
		string enabled,
		bool crlf,
		string view
	)
	{
		return AssertKeptRunsSettleAsync(
			source: WithView(view, KeptMembersSource),
			readers: s_keptMemberReaders,
			keep: DiagnosticDescriptors.KeepRunOfMembersTogether,
			beside: [],
			targets: "merge",
			enabled,
			crlf
		);
	}

	public static IEnumerable<(string Enabled, bool CrLf)> MemberStates =>
		RuleStates.BuildRows([
			.. s_keptMemberReaders,
			DiagnosticDescriptors.KeepRunOfMembersTogether,
		]);

	[TestMethod]
	[TestCategory(RuleStates.Category)]
	[DynamicData(nameof(MemberStates))]
	public Task KeptRunsOfMembersSettleOnOneTextWhereTheRunsOfTwoRulesCross(
		string enabled,
		bool crlf
	)
	{
		return AssertKeptRunsSettleAsync(
			source: KeptCrossingMembersSource,
			readers: s_keptMemberReaders,
			keep: DiagnosticDescriptors.KeepRunOfMembersTogether,
			beside: [],
			targets: "merge",
			enabled,
			crlf
		);
	}

	public static IEnumerable<(string Enabled, bool CrLf, int Groups)> CrossingMemberStates =>
		from state in MemberStates
		from groups in new[] { 2, 10 }
		select (state.Enabled, state.CrLf, groups);

	[TestMethod]
	[TestCategory(RuleStates.Category)]
	[DynamicData(nameof(CrossingMemberStates))]
	public Task KeptRunsOfMembersSettleOnOneTextWhereManyRunsOfTwoRulesCross(
		string enabled,
		bool crlf,
		int groups
	)
	{
		return AssertKeptRunsSettleAsync(
			source: BuildKeptCrossingMembersSource(groups),
			readers: s_keptMemberReaders,
			keep: DiagnosticDescriptors.KeepRunOfMembersTogether,
			beside: [],
			targets: "merge",
			enabled,
			crlf
		);
	}

	[TestMethod]
	[TestCategory(RuleStates.Category)]
	[DynamicData(nameof(MemberViewStates))]
	public Task KeptRunsOfMembersSettleBesideTheGatherRules(string enabled, bool crlf, string view)
	{
		return AssertKeptRunsSettleAsync(
			source: WithView(view, KeptMembersSource),
			readers: s_keptMemberReaders,
			keep: DiagnosticDescriptors.KeepRunOfMembersTogether,
			beside: s_keptBesideMembers,
			targets: "merge",
			enabled,
			crlf
		);
	}

	// A grouping rule holds a border that a reported kept run writes or regroups, so the join lands first in every fix order.
	public static IEnumerable<object[]> KeptRunBesideGroupingRows { get; } =
	[
		[
			"the members of crossing runs of fields",

			TestRuleSets.OnSuppressingAllOthers([
				DiagnosticDescriptors.KeepRunOfMembersTogether,
				DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
				DiagnosticDescriptors.SeparateMemberGroups,
				DiagnosticDescriptors.SeparateModifierGroups,
			]),

			"""
				class C
				{
					internal string _n0;

					private int _i1;
					private string _s2;
					internal string _n3;
					public static int S4;

					public void M5() { }

					public void M6() { }
				}
				""",

			"""
				class C
				{
					internal string _n0;

					private int _i1;
					private string _s2;

					internal string _n3;
					public static int S4;

					public void M5() { }
					public void M6() { }
				}
				""",
		],

		[
			"the declarations below which the declaration rule asks for a border the join dissolves",

			TestRuleSets.OnSuppressingAllOthers([
				DiagnosticDescriptors.KeepRunOfStatementsTogether,
				DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
				DiagnosticDescriptors.SeparateDeclarationRuns,
			]),

			"""
				class C
				{
					void M()
					{
						int a = 0;

						int b = 0;

						int c = 0;
						string s = "";
						DoThing();
					}
				}
				""",

			"""
				class C
				{
					void M()
					{
						int a = 0;
						int b = 0;
						int c = 0;

						string s = "";
						DoThing();
					}
				}
				""",
		],

		[
			"the fields below which the declaration rule asks for a border the join dissolves",

			TestRuleSets.OnSuppressingAllOthers([
				DiagnosticDescriptors.KeepRunOfMembersTogether,
				DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
				DiagnosticDescriptors.SeparateDeclarationRuns,
			]),

			KeptFieldsBesideAnEvent,
			KeptFieldsBesideAnEventFixed,
		],

		[
			"the fields below which the member rule asks for a border the join dissolves",

			TestRuleSets.OnSuppressingAllOthers([
				DiagnosticDescriptors.KeepRunOfMembersTogether,
				DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
				DiagnosticDescriptors.SeparateMemberGroups,
			]),

			KeptFieldsBesideAnEvent,
			KeptFieldsBesideAnEventFixed,
		],
	];

	private const string KeptFieldsBesideAnEvent = """
		class C
		{
			private int _a;

			public static int S6;

			public static int S7;
			public event System.Action E8;
			private void N9() { }
		}
		""";

	private const string KeptFieldsBesideAnEventFixed = """
		class C
		{
			private int _a;
			public static int S6;
			public static int S7;

			public event System.Action E8;
			private void N9() { }
		}
		""";

	[TestMethod]
	[DynamicData(
		nameof(KeptRunBesideGroupingRows),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task AKeptRunSettlesTheSameWayBesideTheGroupingRulesWhicheverFixComesFirst(
		string name,
		IReadOnlyDictionary<string, ReportDiagnostic> rules,
		string source,
		string fixedSource
	)
	{
		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(
			expected: fixedSource,
			source,
			options: new RunOptions(RoslynTestHarness.AllAnalyzers) { DiagnosticOptions = rules },
			name
		);
	}

	// The join writes the blank line below the strings, so the same-type rule leaves that gap to it and no two fixes write it.
	[TestMethod]
	public async Task AGroupingRuleLeavesTheBorderThatAKeptRunWritesToThatRun()
	{
		const string source = """
			class C
			{
				void M()
				{
					string x = "";
					string y = "";
					int a = 0;

					int b = 0;
				}
			}
			""";

		const string fixedSource = """
			class C
			{
				void M()
				{
					string x = "";
					string y = "";

					int a = 0;
					int b = 0;
				}
			}
			""";

		var options = new RunOptions(RoslynTestHarness.AllAnalyzers)
		{
			DiagnosticOptions = TestRuleSets.OnSuppressingAllOthers([
				DiagnosticDescriptors.KeepRunOfStatementsTogether,
				DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
				DiagnosticDescriptors.SeparateDeclarationRuns,
			]),
		};

		AnalyzerRunResult reported = await RoslynTestHarness.ReportAsync(source, options);

		Assert.AreSequenceEqual(
			[DiagnosticDescriptors.KeepRunOfStatementsTogether.Id],
			[.. reported.Diagnostics.Select(diagnostic => diagnostic.Id)]
		);

		Assert.AreSequenceEqual([2], [.. FixOptions.Parse(reported.Diagnostics[0]).Boundaries]);

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(fixedSource, source, options);
	}

	// A pragma that silences the keep rule over its whole run leaves no fix to wait for, so the declaration rule asks for the border itself.
	[TestMethod]
	public async Task AGroupingRuleWaitsForNoKeptRunThatAPragmaSilences()
	{
		const string source = """
			#pragma warning disable ZA0055
			class C
			{
				void M()
				{
					int a = 0;

					int b = 0;

					int c = 0;
					string s = "";
					DoThing();
				}
			}
			""";

		const string fixedSource = """
			#pragma warning disable ZA0055
			class C
			{
				void M()
				{
					int a = 0;

					int b = 0;

					int c = 0;
					string s = "";

					DoThing();
				}
			}
			""";

		var options = new RunOptions(RoslynTestHarness.AllAnalyzers)
		{
			DiagnosticOptions = TestRuleSets.OnSuppressingAllOthers([
				DiagnosticDescriptors.KeepRunOfStatementsTogether,
				DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
				DiagnosticDescriptors.SeparateDeclarationRuns,
			]),
		};

		AnalyzerRunResult reported = await RoslynTestHarness.ReportAsync(source, options);

		Assert.AreSequenceEqual(
			[DiagnosticDescriptors.SeparateDeclarationRuns.Id],
			[.. reported.Diagnostics.Select(diagnostic => diagnostic.Id)]
		);

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(fixedSource, source, options);
	}

	private static async Task AssertKeptRunsSettleAsync(
		string source,
		DiagnosticDescriptor[] readers,
		DiagnosticDescriptor keep,
		DiagnosticDescriptor[] beside,
		string targets,
		string enabled,
		bool crlf
	)
	{
		DiagnosticDescriptor[] toggled = [.. readers, keep];

		DiagnosticAnalyzer keepAnalyzer = RoslynTestHarness.AllAnalyzers.Single(analyzer =>
			analyzer.SupportedDiagnostics.Single().Id == keep.Id
		);

		Dictionary<string, string> options = new()
		{
			["stanza_max_loose_run_size"] = "1",
			["stanza_assignment_targets"] = targets,
		};

		await RoslynTestHarness.AssertStateSettlesAsync(
			source,
			selection: (enabled, crlf),
			toggled,
			alwaysOn: beside,
			analyzerConfigOptions: options,

			inspect: async state =>
			{
				AnalyzerRunResult reported = await RoslynTestHarness.ReportAsync(
					state.Source,
					state.Run
				);

				// The gather rules and the cap report a span of blank lines, which is no one gap, so only the toggled rules are judged.
				AnalyzerRunResult gaps = new(
					[
						.. reported.Diagnostics.Where(diagnostic =>
							toggled.Any(rule => rule.Id == diagnostic.Id)
						),
					],

					fixedText: string.Empty
				);

				if (gaps.Diagnostics.Length > 0)
					RoslynTestHarness.AssertEachGapIsClaimedOnce(gaps);

				bool reports = reported.Diagnostics.Any(diagnostic => diagnostic.Id == keep.Id);

				if (toggled.All(state.RulesOn.Contains))
				{
					Assert.IsTrue(
						reports,
						$"The fixture must exercise {keep.Id} when every reader is enabled."
					);
				}

				if (reports)
				{
					// The fix of the keep rule alone leaves no gap for another rule that the source did not already leave.
					AnalyzerRunResult kept = await RoslynTestHarness.RunIterativelyAsync(
						state.Source,

						new RunOptions([keepAnalyzer])
						{
							DiagnosticOptions = state.Rules,
							AnalyzerConfigOptions = options,
							BothEndings = state.Run.BothEndings,
						}
					);

					AnalyzerRunResult left = await RoslynTestHarness.ReportAsync(
						kept.FixedText,
						state.Run
					);

					AssertNothingNewIsLeft(
						before: reported,
						left,
						ignored: [keep, .. beside],
						label: state.Label
					);
				}
			}
		);
	}

	// The matrices judge a fix by the reports it leaves, so a report of another rule at a token that already had one is a new report.
	[TestMethod]
	public void AReportThatChangesItsRuleAtTheSameTokenIsLeftForASecondPass()
	{
		SyntaxTree tree = CSharpSyntaxTree.ParseText("class C\n{\n}\n");
		var place = Location.Create(tree, new TextSpan(8, 1));

		AnalyzerRunResult Report(DiagnosticDescriptor rule) =>
			new([Diagnostic.Create(rule, place)], fixedText: string.Empty);

		DiagnosticDescriptor[] ignored = [DiagnosticDescriptors.KeepRunOfMembersTogether];
		AnalyzerRunResult standing = Report(DiagnosticDescriptors.SeparateMemberGroups);

		AssertNothingNewIsLeft(before: standing, left: standing, ignored, label: "same rule");

		AssertFailedException failure = Assert.ThrowsExactly<AssertFailedException>(() =>
			AssertNothingNewIsLeft(
				before: standing,
				left: Report(DiagnosticDescriptors.RemoveBracePadding),
				ignored,
				label: "another rule"
			)
		);

		Assert.Contains(DiagnosticDescriptors.RemoveBracePadding.Id, failure.Message);
		Assert.Contains("another rule", failure.Message);
	}

	// The gather rules and the cap are left out, because they answer any blank line a rule writes, whichever rule it is.
	// A report is placed by its rule and its token among the tokens of the file, which a blank line does not move,
	// so only a report that was not asked for fails, and a gap that another rule takes over after the join is one.
	private static void AssertNothingNewIsLeft(
		AnalyzerRunResult before,
		AnalyzerRunResult left,
		DiagnosticDescriptor[] ignored,
		string label
	)
	{
		HashSet<(string Id, int Token)> standing = [.. ReadReports(before, ignored)];

		foreach ((string id, int token) in ReadReports(left, ignored))
		{
			Assert.IsTrue(
				standing.Contains((id, token)),
				$"{label}: the fix of {ignored[0].Id} left a report of {id} at token {token} for a second pass."
			);
		}
	}

	private static IEnumerable<(string Id, int Token)> ReadReports(
		AnalyzerRunResult result,
		DiagnosticDescriptor[] ignored
	)
	{
		foreach (
			Diagnostic diagnostic in result.Diagnostics.Where(diagnostic =>
				ignored.All(rule => rule.Id != diagnostic.Id)
			)
		)
		{
			if (diagnostic.Location.SourceTree is not { } tree)
				continue;

			int start = diagnostic.Location.SourceSpan.Start;

			yield return (
				diagnostic.Id,
				tree.GetRoot().DescendantTokens().Count(token => token.SpanStart < start)
			);
		}
	}
}
