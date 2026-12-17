using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.Commas;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.Commas;

[TestClass]
public sealed class AddTrailingPatternCommaTests
{
	private static IReadOnlyDictionary<string, ReportDiagnostic> AddRuleOnly { get; } =
		TestRuleSets.Only(DiagnosticDescriptors.AddTrailingPatternComma);

	public static IEnumerable<object[]> PatternsWithoutTheComma { get; } =
	[
		[
			"a property pattern",

			"""
				class C
				{
					private bool M(Item item) =>
						item is
						{
							Name: "a",
							Count: 2
						};
				}
				""",

			"""
				class C
				{
					private bool M(Item item) =>
						item is
						{
							Name: "a",
							Count: 2,
						};
				}
				""",
		],

		[
			"a list pattern",

			"""
				class C
				{
					private bool M(int[] values) =>
						values is
						[
							1,
							2,
							3
						];
				}
				""",

			"""
				class C
				{
					private bool M(int[] values) =>
						values is
						[
							1,
							2,
							3,
						];
				}
				""",
		],

		[
			"a nested property pattern",

			"""
				class C
				{
					private bool M(Item item) =>
						item is
						{
							Name:
							{
								Length: 1
							},
							Count: 2
						};
				}
				""",

			"""
				class C
				{
					private bool M(Item item) =>
						item is
						{
							Name:
							{
								Length: 1,
							},
							Count: 2,
						};
				}
				""",
		],

		[
			"a nested list pattern",

			"""
				class C
				{
					private bool M(int[][] values) =>
						values is
						[
							[
								1,
								2
							],
							[
								3
							]
						];
				}
				""",

			"""
				class C
				{
					private bool M(int[][] values) =>
						values is
						[
							[
								1,
								2,
							],
							[
								3,
							],
						];
				}
				""",
		],

		[
			"a property pattern with a comment after the last element",

			"""
				class C
				{
					private bool M(Item item) =>
						item is
						{
							Name: "a",
							Count: 2 // two
						};
				}
				""",

			"""
				class C
				{
					private bool M(Item item) =>
						item is
						{
							Name: "a",
							Count: 2, // two
						};
				}
				""",
		],

		[
			"a list pattern with a comment after the last element",

			"""
				class C
				{
					private bool M(int[] values) =>
						values is
						[
							1,
							2 // two
						];
				}
				""",

			"""
				class C
				{
					private bool M(int[] values) =>
						values is
						[
							1,
							2, // two
						];
				}
				""",
		],
	];

	[TestMethod]
	[DynamicData(
		nameof(PatternsWithoutTheComma),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task TheLastElementOfAPatternThatClosesOnItsOwnLineTakesTheComma(
		string name,
		string source,
		string fixedSource
	)
	{
		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<AddTrailingPatternCommaAnalyzer>(source, AddRuleOnly);

		Assert.IsNotEmpty(result.Diagnostics, name);
		RoslynTestHarness.AssertFixedText(fixedSource, result, name);

		RoslynTestHarness.AssertChangeRidesDiagnostic(result, name);
	}

	public static IEnumerable<object[]> PatternsThatStayAsWritten { get; } =
	[
		[
			"a positional pattern",

			"""
				class C
				{
					private bool M((int, int) pair) =>
						pair is
						(
							1,
							2
						);
				}
				""",
		],

		[
			"a property pattern on one line",

			"""
				class C
				{
					private bool M(Item item) =>
						item is { Name: "a", Count: 2 };
				}
				""",
		],

		[
			"a list pattern on one line",

			"""
				class C
				{
					private bool M(int[] values) =>
						values is [1, 2];
				}
				""",
		],

		[
			"a property pattern whose closing brace follows the last element",

			"""
				class C
				{
					private bool M(Item item) =>
						item is {
							Name: "a",
							Count: 2 };
				}
				""",
		],

		[
			"a list pattern whose closing bracket follows the last element",

			"""
				class C
				{
					private bool M(int[] values) =>
						values is [
							1,
							2 ];
				}
				""",
		],

		[
			"an empty property pattern",

			"""
				class C
				{
					private bool M(Item item) =>
						item is
						{
						};
				}
				""",
		],

		[
			"an empty list pattern",

			"""
				class C
				{
					private bool M(int[] values) =>
						values is
						[
						];
				}
				""",
		],
	];

	[TestMethod]
	[DynamicData(
		nameof(PatternsThatStayAsWritten),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task APatternThatNeedsNoCommaIsLeftAlone(string name, string source)
	{
		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<AddTrailingPatternCommaAnalyzer>(source, AddRuleOnly);

		Assert.IsEmpty(result.Diagnostics, name);
	}

	public static IEnumerable<object[]> PatternsWhoseLastElementDependsOnTheView { get; } =
	[
		[
			"a comma behind a directive in a property pattern",

			"""
				class C
				{
					private bool M(Item item) =>
						item is
						{
							Name: "a"
				#if A
							,
							Count: 2
				#endif
						};
				}
				""",
		],

		[
			"a comma behind a directive in a list pattern",

			"""
				class C
				{
					private bool M(int[] values) =>
						values is
						[
							1
				#if A
							,
							2
				#endif
						];
				}
				""",
		],

		[
			"an element behind a directive in a property pattern",

			"""
				class C
				{
					private bool M(Item item) =>
						item is
						{
							Name: "a",
				#if A
							Count: 2
				#endif
						};
				}
				""",
		],

		[
			"an element behind a directive in a list pattern",

			"""
				class C
				{
					private bool M(int[] values) =>
						values is
						[
							1,
				#if A
							2
				#endif
						];
				}
				""",
		],
	];

	[TestMethod]
	[DynamicData(
		nameof(PatternsWhoseLastElementDependsOnTheView),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task APatternWhoseLastElementDependsOnTheViewStaysAsWrittenInEveryView(
		string name,
		string source
	)
	{
		foreach (string symbols in new[] { string.Empty, "#define A\n" })
		{
			AnalyzerRunResult result =
				await RoslynTestHarness.RunAsync<AddTrailingPatternCommaAnalyzer>(
					symbols + source,
					AddRuleOnly
				);

			Assert.IsEmpty(result.Diagnostics, $"{name} is judged with [{symbols.Trim()}].");
		}
	}

	[TestMethod]
	public async Task ACommaFixWorksWithoutTheChangeOfTheDiagnostic()
	{
		const string source = """
			class C
			{
				bool M(int[] values) => values is [
					1,
					..
				];
			}
			""";

		const string fixedSource = """
			class C
			{
				bool M(int[] values) => values is [
					1,
					..,
				];
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunFixWithoutAdditionalLocationsAsync<AddTrailingPatternCommaAnalyzer>(
				source,
				AddRuleOnly
			);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task APatternWithASyntaxErrorIsLeftAlone()
	{
		const string source = """
			class C
			{
				bool M(int[] values) => values is [
					1,
					..
			""";

		ImmutableArray<Diagnostic> diagnostics = await RoslynTestHarness.RunWithoutCompilingAsync(
			source,
			AddRuleOnly
		);

		Assert.IsEmpty(diagnostics);
	}
}
