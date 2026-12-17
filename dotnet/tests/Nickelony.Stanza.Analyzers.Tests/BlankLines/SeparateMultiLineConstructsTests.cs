using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.BlankLines;

namespace Nickelony.Stanza.Analyzers.Tests.BlankLines;

[TestClass]
public sealed class SeparateMultiLineConstructsTests
{
	[TestMethod]
	public async Task AStatementBlockWithoutABlankLineGetsOne()
	{
		const string source = """
			class C
			{
				void M()
				{
					DoThing();
					{
						DoThing();
					}
				}
			}
			""";

		const string fixedSource = """
			class C
			{
				void M()
				{
					DoThing();

					{
						DoThing();
					}
				}
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,
			TestRuleSets.GroupingRules
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateMultiLineConstructs.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// The message names what the blank line goes before, so it never calls a single-line statement a multi-line construct.
	[TestMethod]
	public async Task TheMessageNamesWhatTheBlankLineGoesBefore()
	{
		const string multiLineBelow = """
			class C
			{
				void M()
				{
					DoThing();
					{
						DoThing();
					}
				}
			}
			""";

		const string multiLineAbove = """
			class C
			{
				void M()
				{
					{
						DoThing();
					}
					DoThing();
				}
			}
			""";

		const string aboveAKeptGroup = """
			class C
			{
				void M(int id)
				{
					int first = id + 1;
					string name = Find(first);

					if (name is null)
					{
						return;
					}
					Use(name);
				}

				string Find(int id) => id.ToString();

				void Use(string name) { }
			}
			""";

		Assert.AreEqual(
			"Add a blank line before this multi-line construct",
			await ReadMessageAsync(multiLineBelow)
		);

		Assert.AreEqual(
			"Add a blank line before this unit",
			await ReadMessageAsync(multiLineAbove)
		);

		// The boundary of the multi-line `if` is displaced above the single-line binding that the guard keeps it with.
		Assert.AreEqual(
			"Add a blank line before this kept group",
			await ReadMessageAsync(aboveAKeptGroup, DiagnosticDescriptors.KeepGuardWithBinding)
		);
	}

	private static async Task<string> ReadMessageAsync(
		string source,
		params DiagnosticDescriptor[] alsoEnabled
	)
	{
		AnalyzerRunResult result = await RoslynTestHarness.ReportAllAsync(
			source,
			TestRuleSets.Only([DiagnosticDescriptors.SeparateMultiLineConstructs, .. alsoEnabled])
		);

		// The first boundary of a body is the one the message of the test reads.
		Diagnostic diagnostic = result
			.Diagnostics.Where(diagnostic =>
				diagnostic.Id == DiagnosticDescriptors.SeparateMultiLineConstructs.Id
			)
			.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start)
			.First();

		return diagnostic.GetMessage(CultureInfo.InvariantCulture);
	}

	// A record and a record struct hold members as a class does, so their multi-line members are separated too.
	[TestMethod]
	[DataRow("record")]
	[DataRow("record struct")]
	public async Task TheMembersOfARecordAreSeparated(string keyword)
	{
		string source = $$"""
			{{keyword}} R(int Value)
			{
				public int First()
				{
					return Value;
				}
				public int Second()
				{
					return Value;
				}
			}
			""";

		string fixedSource = $$"""
			{{keyword}} R(int Value)
			{
				public int First()
				{
					return Value;
				}

				public int Second()
				{
					return Value;
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateMultiLineConstructsAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.SeparateMultiLineConstructs)
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task MultiLineSiblingGetsSeparated()
	{
		const string source = """
			class C
			{
				void M()
				{
					if (true)
					{
						DoThing();
					}
					DoThing();
				}

				void DoThing()
				{
				}
			}
			""";

		const string fixedSource = """
			class C
			{
				void M()
				{
					if (true)
					{
						DoThing();
					}

					DoThing();
				}

				void DoThing()
				{
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateMultiLineConstructsAnalyzer>(
				source,
				TestRuleSets.GroupingRules
			);

		Assert.HasCount(1, result.Diagnostics);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task ACommentThatRunsOverTheGapGetsTheBlankLineAfterIt()
	{
		const string source = """
			class C
			{
				void M(int value)
				{
					DoThing(
						value); /* note
					continued */
					Other();
				}

				void DoThing(int value)
				{
				}

				void Other()
				{
				}
			}
			""";

		const string fixedSource = """
			class C
			{
				void M(int value)
				{
					DoThing(
						value); /* note
					continued */

					Other();
				}

				void DoThing(int value)
				{
				}

				void Other()
				{
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateMultiLineConstructsAnalyzer>(
				source,
				TestRuleSets.GroupingRules
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// A build that writes no documentation file parses the comment as a plain one, and it travels all the same.
	[TestMethod]
	[DataRow(DocumentationMode.Parse)]
	[DataRow(DocumentationMode.None)]
	public async Task ADocumentationCommentTravelsWithItsMemberAcrossBlankLines(
		DocumentationMode mode
	)
	{
		using IDisposable parse = RoslynTestHarness.AtDocumentationMode(mode);

		const string source = """
			class C
			{
				int a;
				/// <summary>Runs.</summary>


				void M()
				{
				}
			}
			""";

		const string fixedSource = """
			class C
			{
				int a;

				/// <summary>Runs.</summary>


				void M()
				{
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateMultiLineConstructsAnalyzer>(
				source,
				TestRuleSets.GroupingRules
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AnAttributeListOnItsOwnLineMakesAMemberMultiLine()
	{
		const string source = """
			class C
			{
				[System.Obsolete]
				int a;
				int b;
			}
			""";

		const string fixedSource = """
			class C
			{
				[System.Obsolete]
				int a;

				int b;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateMultiLineConstructsAnalyzer>(
				source,
				TestRuleSets.GroupingRules
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task ADocumentationCommentDoesNotMakeAMemberMultiLine()
	{
		const string source = """
			class C
			{
				/// <summary>Holds a.</summary>
				int a;
				int b;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateMultiLineConstructsAnalyzer>(
				source,
				TestRuleSets.GroupingRules
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task ALineCommentDoesNotTravelWithItsMemberAcrossABlankLine()
	{
		const string source = """
			class C
			{
				int a;
				// Runs.

				void M()
				{
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateMultiLineConstructsAnalyzer>(
				source,
				TestRuleSets.GroupingRules
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task AWhitespaceOnlyLineCountsAsABlankLine()
	{
		string[] lines =
		[
			"class C",
			"{",
			"\tvoid M()",
			"\t{",
			"\t\tif (true)",
			"\t\t{",
			"\t\t\tDoThing();",
			"\t\t}",
			"\t   ",
			"\t\twhile (false)",
			"\t\t{",
			"\t\t\tDoThing();",
			"\t\t}",
			"\t}",
			"}",
			string.Empty,
		];

		AnalyzerRunResult separated =
			await RoslynTestHarness.ReportAsync<SeparateMultiLineConstructsAnalyzer>(
				string.Join("\n", lines),
				TestRuleSets.GroupingRules
			);

		Assert.IsEmpty(separated.Diagnostics);

		string[] withoutGap = [.. lines[..8], .. lines[9..]];

		AnalyzerRunResult reported =
			await RoslynTestHarness.ReportAsync<SeparateMultiLineConstructsAnalyzer>(
				string.Join("\n", withoutGap),
				TestRuleSets.GroupingRules
			);

		Assert.HasCount(1, reported.Diagnostics);
	}

	[TestMethod]
	public async Task ANullableDirectiveGuardsItsBoundary()
	{
		const string source = """
			class C
			{
				void M()
				{
					if (true)
					{
						DoThing();
					}
			#nullable enable
					while (false)
					{
						DoThing();
					}
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateMultiLineConstructsAnalyzer>(
				source,
				TestRuleSets.GroupingRules
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task ADisabledImportSectionRuleHandsItsBoundaryToTheNeighbor()
	{
		const string source = """
			using System;
			class C
			{
			}
			""";

		// While the owner is on, the pair rule defers at the boundary that owner reports.
		AnalyzerRunResult owned =
			await RoslynTestHarness.ReportAsync<SeparateMultiLineConstructsAnalyzer>(
				source,
				TestRuleSets.GroupingRules
			);

		Assert.IsEmpty(owned.Diagnostics);

		AnalyzerRunResult handedOver =
			await RoslynTestHarness.ReportAsync<SeparateMultiLineConstructsAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.SeparateMultiLineConstructs),

				treeOptions: new Dictionary<string, ReportDiagnostic>
				{
					[DiagnosticDescriptors.SeparateImportSection.Id] = ReportDiagnostic.Suppress,
				}
			);

		Assert.HasCount(1, handedOver.Diagnostics);
	}

	[TestMethod]
	public async Task TheGroupingRulesLeaveARegionBoundaryAlone()
	{
		const string source = """
			internal sealed class Sample
			{
				private void M()
				{
					int value = 1;
				}
				#region Methods
				private void N()
				{
					int other = 2;
				}
				#endregion
				private void P()
				{
					int third = 3;
				}
				private void Q()
				{
					int fourth = 4;
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.ReportAsync<SeparateMultiLineConstructsAnalyzer>(
				source,
				TestRuleSets.GroupingRules
			);

		Assert.HasCount(
			1,
			result.DiagnosticLines,
			"Only the boundary away from the region is reported."
		);

		Assert.AreEqual(16, result.DiagnosticLines[0]);
	}

	[TestMethod]
	public async Task ABlankLineGoesAfterATrailingCommentThatEndsWhereTheNextUnitStarts()
	{
		const string source = """
			class C
			{
				void M(int x)
				{
					Helpers.DoThing(); /* note
					more */ if (x > 0)
					{
						Helpers.DoThing();
					}
				}
			}
			""";

		const string fixedSource = """
			class C
			{
				void M(int x)
				{
					Helpers.DoThing(); /* note
					more */

					if (x > 0)
					{
						Helpers.DoThing();
					}
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateMultiLineConstructsAnalyzer>(
				source,
				TestRuleSets.GroupingRules
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// The grouping rules cannot see the attribute, so they defer the boundary to a rule it silenced, and nothing reports it.
	[TestMethod]
	public async Task ASuppressMessageAttributeLeavesTheBoundaryTheGroupingRulesDeferUnreported()
	{
		const string attribute =
			"[assembly: System.Diagnostics.CodeAnalysis.SuppressMessage(\"Stanza.Layout\", \"ZA0001\")]\n\n";

		const string source = """
			class C
			{
				void M(bool value)
				{
					DoThing();

					if (value)
					{
						DoThing();
					}
					int first = 1;
					int second = 2;
				}

				void DoThing() { }
			}
			""";

		AnalyzerRunResult control = await RoslynTestHarness.ReportAllAsync(
			source,
			TestRuleSets.GroupingRules
		);

		Assert.HasCount(1, control.Diagnostics);

		AnalyzerRunResult result = await RoslynTestHarness.ReportAllAsync(attribute + source);

		Assert.IsEmpty(result.Diagnostics);
	}
}
