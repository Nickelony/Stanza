using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.Bodies;

namespace Nickelony.Stanza.Analyzers.Tests.Bodies;

[TestClass]
public sealed class KeepArrowOnSignatureLineTests
{
	private static readonly IReadOnlyDictionary<string, ReportDiagnostic> s_arrowWithBreak =
		TestRuleSets.Only(
			DiagnosticDescriptors.KeepArrowOnSignatureLine,
			DiagnosticDescriptors.BreakExpressionOffSignatureLine
		);

	[TestMethod]
	public async Task AWrappedExpressionIsLeftToTheBodyShapeRules()
	{
		const string source = """
			class C
			{
				int Build(int value)
					=> value
					+ 1;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<KeepArrowOnSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.KeepArrowOnSignatureLine)
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task AnArrowOnItsOwnLineLeavesTheExpressionOnItsLineWhileTheBreakRuleIsOn()
	{
		const string source = """
			class C
			{
				int Build(int value)
					=> value + 1;
			}
			""";

		const string fixedSource = """
			class C
			{
				int Build(int value) =>
					value + 1;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<KeepArrowOnSignatureLineAnalyzer>(
				source,
				s_arrowWithBreak
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AnArrowOnItsOwnLineIsJoinedToTheSignatureWhileTheBreakRuleIsOff()
	{
		const string source = """
			class C
			{
				int Build(int value)
					=>
					value + 1;
			}
			""";

		const string fixedSource = """
			class C
			{
				int Build(int value) => value + 1;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<KeepArrowOnSignatureLineAnalyzer>(
				source,

				new Dictionary<string, ReportDiagnostic>
				{
					[DiagnosticDescriptors.KeepArrowOnSignatureLine.Id] = ReportDiagnostic.Warn,

					[DiagnosticDescriptors.BreakExpressionOffSignatureLine.Id] =
						ReportDiagnostic.Suppress,
				}
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AnExpressionOnItsOwnLineWaitsForTheArrow()
	{
		const string source = """
			class C
			{
				int Build(int value)
					=>
					value + 1;
			}
			""";

		const string fixedSource = """
			class C
			{
				int Build(int value) =>
					value + 1;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<KeepArrowOnSignatureLineAnalyzer>(
				source,
				s_arrowWithBreak
			);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	[DataRow("/* keeps the arrow */ => value + 1;", DisplayName = "before the arrow")]
	[DataRow("=> // keeps the arrow\n\t\tvalue + 1;", DisplayName = "after the arrow")]
	public async Task ACommentBesideTheArrowKeepsIt(string body)
	{
		string source = $$"""
			class C
			{
				int Build(int value)
					{{body}}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<KeepArrowOnSignatureLineAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.KeepArrowOnSignatureLine)
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task APragmaThatSilencesTheLeadingRuleHandsItsGapToThisOne()
	{
		const string source = """
			class C
			{
				int Build(int value)
					=>
					value + 1;
			}
			""";

		string withPragma = $$"""
			class C
			{
			#pragma warning disable {{DiagnosticDescriptors.PutArrowOnLineAfterSignature.Id}}
				int Build(int value)
					=>
					value + 1;
			#pragma warning restore {{DiagnosticDescriptors.PutArrowOnLineAfterSignature.Id}}
			}
			""";

		string fixedSource = $$"""
			class C
			{
			#pragma warning disable {{DiagnosticDescriptors.PutArrowOnLineAfterSignature.Id}}
				int Build(int value) =>
					value + 1;
			#pragma warning restore {{DiagnosticDescriptors.PutArrowOnLineAfterSignature.Id}}
			}
			""";

		// A level enables this rule and the file enables the leading one, so the file's line owns the gap.
		IReadOnlyDictionary<string, ReportDiagnostic> file = TestRuleSets.Only(
			DiagnosticDescriptors.PutArrowOnLineAfterSignature
		);

		// The control: while the leading rule owns the gap, the trailing one says nothing.
		AnalyzerRunResult steppedAside =
			await RoslynTestHarness.RunAsync<KeepArrowOnSignatureLineAnalyzer>(
				source,
				treeOptions: file,
				globalOptions: s_arrowWithBreak
			);

		Assert.IsEmpty(steppedAside.Diagnostics);

		AnalyzerRunResult reported =
			await RoslynTestHarness.RunAsync<KeepArrowOnSignatureLineAnalyzer>(
				withPragma,
				treeOptions: file,
				globalOptions: s_arrowWithBreak
			);

		Assert.HasCount(1, reported.Diagnostics);

		RoslynTestHarness.AssertFixedText(fixedSource, reported);
	}

	[TestMethod]
	public async Task AFileThatEnablesTheLeadingRuleLeavesTheTrailingRuleAlone()
	{
		// The source holds an arrow this rule would move, so a report would show the rule took the gap.
		const string source = """
			class C
			{
				int Build(int value)
					=> value + 1;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<KeepArrowOnSignatureLineAnalyzer>(
				source,

				diagnosticOptions: TestRuleSets.Only(
					DiagnosticDescriptors.KeepArrowOnSignatureLine
				),

				treeOptions: TestRuleSets.Only(DiagnosticDescriptors.PutArrowOnLineAfterSignature)
			);

		Assert.IsEmpty(result.Diagnostics);
	}
}
