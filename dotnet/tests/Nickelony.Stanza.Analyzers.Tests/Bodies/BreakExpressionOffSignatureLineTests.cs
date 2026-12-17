using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.Bodies;

using static Nickelony.Stanza.Analyzers.Tests.Bodies.BodyFamilyFixtures;

namespace Nickelony.Stanza.Analyzers.Tests.Bodies;

[TestClass]
public sealed class BreakExpressionOffSignatureLineTests
{
	private const string PickSource = """
		class C
		{
			private static Kind Pick(bool first) => first ? Kind.One : Kind.Two;
		}

		enum Kind
		{
			One,
			Two,
		}
		""";

	private const string PickFixedSource = """
		class C
		{
			private static Kind Pick(bool first) =>
				first ? Kind.One : Kind.Two;
		}

		enum Kind
		{
			One,
			Two,
		}
		""";

	private const string WideSource = """
		class C
		{
			private static Kind PickTheOneThatComesFirstOfAll(bool firstOfTheTwoValues) => firstOfTheTwoValues ? Kind.One : Kind.Two;
		}

		enum Kind
		{
			One,
			Two,
		}
		""";

	[TestMethod]
	public async Task ALongMemberBreaksAfterTheArrow()
	{
		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				PickSource,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(60)
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(PickFixedSource, result);
	}

	// The tab after `byte` counts one column, as CSharpier counts it, so the line is 30 columns wide and fits the limit of 30.
	[TestMethod]
	public async Task ATabInsideTheSignatureCountsOneColumn()
	{
		const string source = "class C\n{\n\tbyte _value;\n\n\tbyte\tGetValue() => _value;\n}\n";

		AnalyzerRunResult fits =
			await RoslynTestHarness.ReportAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(30)
			);

		AnalyzerRunResult oneShort =
			await RoslynTestHarness.ReportAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(29)
			);

		Assert.IsEmpty(fits.Diagnostics);
		Assert.HasCount(1, oneShort.Diagnostics);
	}

	// The tabs of the string count one column each, as CSharpier counts them: the member is 4 + 31 + 36 + 2 = 73 columns wide.
	// CSharpier joins it to one line, so a rule that counted each tab to its stop would fight the formatter in a loop.
	[TestMethod]
	public async Task ATabInsideTheBodyCountsOneColumn()
	{
		string source = $$"""
			class C
			{
				public static string Tsv() => "{{string.Concat(Enumerable.Repeat("a\t", 18))}}";
			}
			""";

		AnalyzerRunResult fits =
			await RoslynTestHarness.ReportAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(73)
			);

		AnalyzerRunResult oneShort =
			await RoslynTestHarness.ReportAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(72)
			);

		Assert.IsEmpty(fits.Diagnostics);
		Assert.HasCount(1, oneShort.Diagnostics);
	}

	// A code point is written as its number, so no file holds the character itself.
	private static string Repeated(int codePoint, int count) =>
		string.Concat(Enumerable.Repeat(char.ConvertFromUtf32(codePoint), count));

	// One code unit counts one column as CSharpier counts it, so this member is 75 columns wide with its tab,
	// where a terminal would show the 35 check marks in 70.
	// CSharpier joins it to one line, so a rule that broke it would be fought by the formatter.
	[TestMethod]
	public async Task ACheckMarkCountsOneColumnLikeItsCodeUnit()
	{
		string source = $$"""
			class C
			{
				public static string Status() => "{{Repeated(0x2705, 35)}}";
			}
			""";

		AnalyzerRunResult fits =
			await RoslynTestHarness.ReportAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(75)
			);

		AnalyzerRunResult oneShort =
			await RoslynTestHarness.ReportAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(74)
			);

		Assert.IsEmpty(fits.Diagnostics);
		Assert.HasCount(1, oneShort.Diagnostics);
	}

	[TestMethod]
	public async Task AnIdeographCountsTwoColumnsAsCSharpierCountsIt()
	{
		string source = $$"""
			class C
			{
				public static string Status() => "{{Repeated(0x6771, 35)}}";
			}
			""";

		AnalyzerRunResult fits =
			await RoslynTestHarness.ReportAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(110)
			);

		AnalyzerRunResult oneShort =
			await RoslynTestHarness.ReportAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(109)
			);

		Assert.IsEmpty(fits.Diagnostics, "The member is 4 + 34 + 70 + 2 = 110 columns.");
		Assert.HasCount(1, oneShort.Diagnostics);
	}

	[TestMethod]
	public async Task TheContentPaysForNothingInTheWidth()
	{
		AnalyzerRunResult atTheContentWidth =
			await RoslynTestHarness.ReportAsync<BreakExpressionOffSignatureLineAnalyzer>(
				PickSource,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(72)
			);

		Assert.IsEmpty(atTheContentWidth.Diagnostics);

		AnalyzerRunResult oneColumnShort =
			await RoslynTestHarness.ReportAsync<BreakExpressionOffSignatureLineAnalyzer>(
				PickSource,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(71)
			);

		Assert.HasCount(1, oneColumnShort.Diagnostics);
	}

	[TestMethod]
	public async Task AMemberThatFitsOneLineIsLeftAlone()
	{
		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				PickSource,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine)
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task ZeroWidthSwitchesTheCheckOff()
	{
		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				WideSource,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(0)
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task AWidthThatIsNotANumberLeavesTheDefault()
	{
		foreach (string value in new[] { "wide", "-1", "" })
		{
			AnalyzerRunResult result =
				await RoslynTestHarness.ReportAsync<BreakExpressionOffSignatureLineAnalyzer>(
					WideSource,
					TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),

					analyzerConfigOptions: new Dictionary<string, string>
					{
						["stanza_max_line_length"] = value,
					}
				);

			Assert.HasCount(1, result.Diagnostics, $"'{value}' must read as the default width.");
		}

		// The control: the same member, at the width the default names.
		AnalyzerRunResult atTheDefault =
			await RoslynTestHarness.ReportAsync<BreakExpressionOffSignatureLineAnalyzer>(
				WideSource,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(100)
			);

		Assert.HasCount(1, atTheDefault.Diagnostics);
	}

	[TestMethod]
	public async Task TheLeadingTasteOpensTheArrowLine()
	{
		const string fixedSource = """
			class C
			{
				private static Kind Pick(bool first)
					=> first ? Kind.One : Kind.Two;
			}

			enum Kind
			{
				One,
				Two,
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				PickSource,
				TestRuleSets.GapRulesEnabled,
				analyzerConfigOptions: Width(60)
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AMemberAtColumnZeroTakesTheIndentationOfItsNeighborLines()
	{
		const string source = """
			Kind Pick(bool first) => first ? Kind.One : Kind.Two;

			enum Kind
			{
				One,
				Two,
			}
			""";

		const string fixedSource = """
			Kind Pick(bool first) =>
				first ? Kind.One : Kind.Two;

			enum Kind
			{
				One,
				Two,
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(40)
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task ABrokenMemberKeepsItsLine()
	{
		const string source = """
			class C
			{
				int Pick(int value) =>
					value + 1;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(10)
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task AnArrowThatOpensItsOwnLineIsLeftAlone()
	{
		const string source = """
			class C
			{
				int Pick(int value)
					=> value + 1;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(10)
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task ACommentBeforeTheArrowBlocksOnlyTheLeadingBreak()
	{
		const string source = """
			class C
			{
				int Pick(int value) /* stays */ => value + 1;
			}
			""";

		const string fixedSource = """
			class C
			{
				int Pick(int value) /* stays */ =>
					value + 1;
			}
			""";

		AnalyzerRunResult trailing =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(40)
			);

		AnalyzerRunResult leading =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.GapRulesEnabled,
				analyzerConfigOptions: Width(40)
			);

		Assert.HasCount(1, trailing.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, trailing);
		Assert.IsEmpty(leading.Diagnostics);
	}

	[TestMethod]
	public async Task AWrappedExpressionIsNotThisRulesBusiness()
	{
		const string source = """
			class C
			{
				int Pick(int value) => value
					+ value;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(10)
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task ACommentAfterTheArrowKeepsTheMember()
	{
		const string source = """
			class C
			{
				int Pick(int value) => /* stays */ value + 1;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(20)
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task ASignatureThatCannotFitItsLineIsLeftAlone()
	{
		const string source = """
			class C
			{
				private static int BuildTheValueFromTheGivenNumber(int value) => value + 1;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(50)
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task ABodyThatCannotFitItsOwnLineIsLeftAlone()
	{
		const string source = """
			class C
			{
				int Pick(int value) => value + value + value + value + value + value + value + value;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(40)
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task AValueMemberBreaksAfterItsArrow()
	{
		const string source = """
			class C
			{
				private int _value;

				int Value => _value + _value + _value;
			}
			""";

		const string fixedSource = """
			class C
			{
				private int _value;

				int Value =>
					_value + _value + _value;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(35)
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);

		AnalyzerRunResult narrow =
			await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
				analyzerConfigOptions: Width(30)
			);

		Assert.IsEmpty(narrow.Diagnostics, "The body does not fit a line of its own at 30.");
	}

	[TestMethod]
	public async Task TheMemberPartDecidesWhetherTheArrowPaysForTheLineItEnds()
	{
		const string source = """
			class C
			{
				string Describe(int value) => value.ToString();
			}
			""";

		const string fixedSource = """
			class C
			{
				string Describe(int value) =>
					value.ToString();
			}
			""";

		// The signature line is 30 columns, its line with the arrow 33, and the statement's 25,
		// so 31 misses the arrow while either line still fits on its own.
		foreach (string charged in new[] { "either", "signature" })
		{
			AnalyzerRunResult result =
				await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
					source,
					TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
					analyzerConfigOptions: WidthAndMemberPart(31, charged)
				);

			Assert.IsEmpty(
				result.Diagnostics,
				$"'{charged}' charges the arrow for the line it ends."
			);
		}

		foreach (string free in new[] { "body", "both" })
		{
			AnalyzerRunResult result =
				await RoslynTestHarness.RunAsync<BreakExpressionOffSignatureLineAnalyzer>(
					source,
					TestRuleSets.Only(DiagnosticDescriptors.BreakExpressionOffSignatureLine),
					analyzerConfigOptions: WidthAndMemberPart(31, free)
				);

			Assert.HasCount(1, result.Diagnostics, $"'{free}' frees the arrow from the width.");
			RoslynTestHarness.AssertFixedText(fixedSource, result);
		}
	}

	private static Dictionary<string, string> WidthAndMemberPart(int columns, string part)
	{
		return new()
		{
			["stanza_max_line_length"] = $"{columns}",
			["stanza_multi_line_member_part"] = part,
		};
	}

	[TestMethod]
	public async Task TheExpressionLineBreakRuleReadsThePragmaHandOverTheArrowPairHonors()
	{
		string source = $$"""
			class C
			{
			#pragma warning disable {{DiagnosticDescriptors.PutArrowOnLineAfterSignature.Id}}
				private static Kind Pick(bool first) => first ? Kind.One : Kind.Two;
			#pragma warning restore {{DiagnosticDescriptors.PutArrowOnLineAfterSignature.Id}}
			}

			enum Kind
			{
				One,
				Two,
			}
			""";

		string fixedSource = $$"""
			class C
			{
			#pragma warning disable {{DiagnosticDescriptors.PutArrowOnLineAfterSignature.Id}}
				private static Kind Pick(bool first) =>
					first ? Kind.One : Kind.Two;
			#pragma warning restore {{DiagnosticDescriptors.PutArrowOnLineAfterSignature.Id}}
			}

			enum Kind
			{
				One,
				Two,
			}
			""";

		// The editorconfig enables the leading rule and a level enables the trailing one, so the leading rule owns the gap
		// and only the pragma over it hands the gap to the trailing rule.
		RunOptions options = new(RoslynTestHarness.AllAnalyzers)
		{
			DiagnosticOptions = TestRuleSets.Only(
				DiagnosticDescriptors.BreakExpressionOffSignatureLine
			),

			TreeOptions = TestRuleSets.Only(DiagnosticDescriptors.PutArrowOnLineAfterSignature),
			GlobalOptions = TestRuleSets.Only(DiagnosticDescriptors.KeepArrowOnSignatureLine),

			AnalyzerConfigOptions = new Dictionary<string, string>
			{
				["stanza_max_line_length"] = "60",
			},
		};

		AnalyzerRunResult result = await RoslynTestHarness.RunIterativelyAsync(source, options);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// A pragma over ZA0306 hands its gap to ZA0307 only while the file enables ZA0307, which ships off.
	[TestMethod]
	public async Task APragmaOverTheTrailingArrowRuleHandsNothingToARuleThatShipsOff()
	{
		string source = $$"""
			class C
			{
			#pragma warning disable {{DiagnosticDescriptors.KeepArrowOnSignatureLine.Id}}
				private static Kind Pick(bool first) => first ? Kind.One : Kind.Two;
			#pragma warning restore {{DiagnosticDescriptors.KeepArrowOnSignatureLine.Id}}
			}

			enum Kind
			{
				One,
				Two,
			}
			""";

		string fixedSource = $$"""
			class C
			{
			#pragma warning disable {{DiagnosticDescriptors.KeepArrowOnSignatureLine.Id}}
				private static Kind Pick(bool first) =>
					first ? Kind.One : Kind.Two;
			#pragma warning restore {{DiagnosticDescriptors.KeepArrowOnSignatureLine.Id}}
			}

			enum Kind
			{
				One,
				Two,
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunIterativelyAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.KeepArrowOnSignatureLine,
				DiagnosticDescriptors.BreakExpressionOffSignatureLine
			),

			analyzerConfigOptions: new Dictionary<string, string>
			{
				["stanza_max_line_length"] = "60",
			}
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}
}
