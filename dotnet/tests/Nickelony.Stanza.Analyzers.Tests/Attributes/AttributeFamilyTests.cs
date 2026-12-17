using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Attributes;

[TestClass]
public sealed class AttributeFamilyTests
{
	private const string Postlude = """


		[System.AttributeUsage(System.AttributeTargets.All)]
		internal sealed class MarkAttribute : System.Attribute { }

		[System.AttributeUsage(System.AttributeTargets.All)]
		internal sealed class TagAttribute : System.Attribute { }

		""";

	private const string Separate =
		"""
			[Mark]
			[Tag]
			internal sealed class Sample { }
			""" + Postlude;

	private const string Joined =
		"""
			[Mark, Tag]
			internal sealed class Sample { }
			""" + Postlude;

	[TestMethod]
	public async Task BothHalvesEnabledLeaveTheListsToTheSplittingHalf()
	{
		IReadOnlyDictionary<string, ReportDiagnostic> both = TestRuleSets.Only(
			DiagnosticDescriptors.JoinNeighboringAttributeLists,
			DiagnosticDescriptors.SplitAttributeList
		);

		AnalyzerRunResult joined = await RoslynTestHarness.RunAllAsync(Joined, both);

		Assert.AreEqual(
			DiagnosticDescriptors.SplitAttributeList.Id,
			joined.Diagnostics.Single().Id,
			"The splitting half is the one that reports a list of two attributes."
		);

		RoslynTestHarness.AssertFixedText(Separate, joined);

		AnalyzerRunResult separate = await RoslynTestHarness.RunAllAsync(Separate, both);

		Assert.IsEmpty(
			separate.Diagnostics,
			"The joining half stays silent where the splitting half owns the lists."
		);
	}

	[TestMethod]
	public async Task OnlyTheJoiningHalfEnabledOwnsTheLists()
	{
		IReadOnlyDictionary<string, ReportDiagnostic> join = TestRuleSets.Only(
			DiagnosticDescriptors.JoinNeighboringAttributeLists
		);

		AnalyzerRunResult separate = await RoslynTestHarness.RunAllAsync(Separate, join);

		Assert.AreEqual(
			DiagnosticDescriptors.JoinNeighboringAttributeLists.Id,
			separate.Diagnostics.Single().Id
		);

		RoslynTestHarness.AssertFixedText(Joined, separate);

		AnalyzerRunResult joined = await RoslynTestHarness.RunAllAsync(Joined, join);

		Assert.IsEmpty(joined.Diagnostics);
	}

	[TestMethod]
	public async Task NeitherHalfEnabledReportsNothing()
	{
		foreach (string source in new[] { Separate, Joined })
		{
			AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(source);

			Assert.IsFalse(
				result.Diagnostics.Any(diagnostic =>
					diagnostic.Id == DiagnosticDescriptors.JoinNeighboringAttributeLists.Id
					|| diagnostic.Id == DiagnosticDescriptors.SplitAttributeList.Id
				)
			);
		}
	}

	[TestMethod]
	public async Task APragmaOverTheOwnerHandsTheListsToTheOtherHalf()
	{
		const string source =
			"""
				#pragma warning disable ZA0703
				[Mark]
				[Tag]
				internal sealed class Sample { }
				#pragma warning restore ZA0703
				""" + Postlude;

		const string fixedSource =
			"""
				#pragma warning disable ZA0703
				[Mark, Tag]
				internal sealed class Sample { }
				#pragma warning restore ZA0703
				""" + Postlude;

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.JoinNeighboringAttributeLists,
				DiagnosticDescriptors.SplitAttributeList
			)
		);

		Assert.AreEqual(
			DiagnosticDescriptors.JoinNeighboringAttributeLists.Id,
			result.Diagnostics.Single().Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task JoiningTheListsASplitWroteRestoresTheList()
	{
		AnalyzerRunResult split = await RoslynTestHarness.RunAllAsync(
			Joined,
			TestRuleSets.Only(DiagnosticDescriptors.SplitAttributeList)
		);

		AnalyzerRunResult joined = await RoslynTestHarness.RunAllAsync(
			split.FixedText,
			TestRuleSets.Only(DiagnosticDescriptors.JoinNeighboringAttributeLists)
		);

		RoslynTestHarness.AssertFixedText(Joined, joined);
	}

	// The lists stand in gaps that the attribute, documentation, file header, member and run rules judge,
	// so each half has to settle on one text with them in every fix order.
	public static IEnumerable<object[]> SharedGaps { get; } =
	[
		[
			"the joining half",
			DiagnosticDescriptors.JoinNeighboringAttributeLists,

			"""
				// The sample file.
				[assembly: Mark]
				[assembly: Tag]

				internal sealed class Sample
				{
					private int _first;
					/// <summary>Binds the value.</summary>

					[Mark]

					[Tag]

					internal void Bind() { }
					[Mark]
					[Tag]
					private int _second;
					private int _third;

					[Mark]
					[Tag] private int _fourth;
				}
				""",

			"""
				// The sample file.

				[assembly: Mark, Tag]

				internal sealed class Sample
				{
					private int _first;

					/// <summary>Binds the value.</summary>
					[Mark, Tag]
					internal void Bind() { }

					[Mark, Tag]
					private int _second;

					private int _third;

					[Mark]
					[Tag] private int _fourth;
				}
				""",
		],

		[
			"the splitting half",
			DiagnosticDescriptors.SplitAttributeList,

			"""
				// The sample file.
				[assembly: Mark, Tag]

				internal sealed class Sample
				{
					private int _first;
					/// <summary>Binds the value.</summary>

					[Mark, Tag]

					internal void Bind() { }
					[Mark, Tag]
					private int _second;
					private int _third;
					[Mark, Tag] private int _fourth;
				}
				""",

			"""
				// The sample file.

				[assembly: Mark]
				[assembly: Tag]

				internal sealed class Sample
				{
					private int _first;

					/// <summary>Binds the value.</summary>
					[Mark]
					[Tag]
					internal void Bind() { }

					[Mark]
					[Tag]
					private int _second;

					private int _third;
					[Mark] [Tag] private int _fourth;
				}
				""",
		],
	];

	[TestMethod]
	[DynamicData(
		nameof(SharedGaps),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task EachHalfSettlesWithTheRulesOfTheGapsAroundTheListsInEveryFixOrder(
		string name,
		DiagnosticDescriptor half,
		string source,
		string fixedSource
	)
	{
		var options = new RunOptions(RoslynTestHarness.AllAnalyzers)
		{
			DiagnosticOptions = TestRuleSets.Only(
				half,
				DiagnosticDescriptors.KeepAttributeWithDeclaration,
				DiagnosticDescriptors.KeepDocumentationCommentWithDeclaration,
				DiagnosticDescriptors.SeparateFileHeader,
				DiagnosticDescriptors.SeparateMultiLineConstructs,
				DiagnosticDescriptors.SeparateDeclarationRuns,
				DiagnosticDescriptors.SeparateMemberGroups,
				DiagnosticDescriptors.KeepRunOfMembersTogether,
				DiagnosticDescriptors.GatherRunOfLooseMembers
			),
		};

		foreach (bool bottom in new[] { false, true })
		{
			AnalyzerRunResult result = await RoslynTestHarness.RunIterativelyAsync(
				source + Postlude,

				options with
				{
					FixesBottomFirst = bottom,
				}
			);

			RoslynTestHarness.AssertFixedText(
				fixedSource + Postlude,
				result,
				$"{name}, bottom first: {bottom}"
			);
		}

		await RoslynTestHarness.AssertFixAllPerIdSettlesAsync(
			expected: fixedSource + Postlude,
			source: source + Postlude,
			options,
			message: name
		);
	}
}
