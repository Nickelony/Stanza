using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Nickelony.Stanza.Analyzers.Tests.Commas;

[TestClass]
public sealed class CommaFamilyTests
{
	private const string WithoutTheComma = """
		enum Level
		{
			Low,
			High
		}
		""";

	private const string WithTheComma = """
		enum Level
		{
			Low,
			High,
		}
		""";

	[TestMethod]
	public async Task BothHalvesEnabledLeaveTheListToTheAddingHalf()
	{
		AnalyzerRunResult missing = await RoslynTestHarness.RunAllAsync(
			WithoutTheComma,

			TestRuleSets.Only(
				DiagnosticDescriptors.AddTrailingComma,
				DiagnosticDescriptors.RemoveTrailingComma
			)
		);

		Assert.AreEqual(
			DiagnosticDescriptors.AddTrailingComma.Id,
			missing.Diagnostics.Single().Id,
			"The adding half is the one that reports a list that lacks the comma."
		);

		RoslynTestHarness.AssertFixedText(WithTheComma, missing);

		AnalyzerRunResult written = await RoslynTestHarness.RunAllAsync(
			WithTheComma,

			TestRuleSets.Only(
				DiagnosticDescriptors.AddTrailingComma,
				DiagnosticDescriptors.RemoveTrailingComma
			)
		);

		Assert.IsEmpty(
			written.Diagnostics,
			"The removing half stays silent where the adding half owns the list."
		);
	}

	[TestMethod]
	public async Task OnlyTheRemovingHalfEnabledOwnsTheList()
	{
		AnalyzerRunResult written = await RoslynTestHarness.RunAllAsync(
			WithTheComma,
			TestRuleSets.Only(DiagnosticDescriptors.RemoveTrailingComma)
		);

		Assert.AreEqual(
			DiagnosticDescriptors.RemoveTrailingComma.Id,
			written.Diagnostics.Single().Id
		);

		RoslynTestHarness.AssertFixedText(WithoutTheComma, written);

		AnalyzerRunResult missing = await RoslynTestHarness.RunAllAsync(
			WithoutTheComma,
			TestRuleSets.Only(DiagnosticDescriptors.RemoveTrailingComma)
		);

		Assert.IsEmpty(missing.Diagnostics);
	}

	[TestMethod]
	public async Task TheDefaultAddsAMissingCommaAndKeepsAWrittenOne()
	{
		AnalyzerRunResult missing = await RoslynTestHarness.RunAllAsync(WithoutTheComma);

		Assert.AreEqual(DiagnosticDescriptors.AddTrailingComma.Id, missing.Diagnostics.Single().Id);
		RoslynTestHarness.AssertFixedText(WithTheComma, missing);

		AnalyzerRunResult written = await RoslynTestHarness.RunAllAsync(WithTheComma);
		Assert.IsEmpty(written.Diagnostics);
	}

	[TestMethod]
	public async Task APragmaOverTheOwnerHandsTheListToTheOtherHalf()
	{
		const string source = """
			#pragma warning disable ZA0198
			enum Level
			{
				Low,
				High,
			}
			#pragma warning restore ZA0198
			""";

		const string fixedSource = """
			#pragma warning disable ZA0198
			enum Level
			{
				Low,
				High
			}
			#pragma warning restore ZA0198
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.AddTrailingComma,
				DiagnosticDescriptors.RemoveTrailingComma
			)
		);

		Assert.AreEqual(
			DiagnosticDescriptors.RemoveTrailingComma.Id,
			result.Diagnostics.Single().Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task RemovingTheCommaThatWasAddedRestoresTheList()
	{
		AnalyzerRunResult added = await RoslynTestHarness.RunAllAsync(
			WithoutTheComma,
			TestRuleSets.Only(DiagnosticDescriptors.AddTrailingComma)
		);

		AnalyzerRunResult removed = await RoslynTestHarness.RunAllAsync(
			added.FixedText,
			TestRuleSets.Only(DiagnosticDescriptors.RemoveTrailingComma)
		);

		RoslynTestHarness.AssertFixedText(WithoutTheComma, removed);
	}

	[TestMethod]
	public async Task APragmaOverTheOwnerHandsThePatternToTheOtherHalf()
	{
		const string source = """
			#pragma warning disable ZA0196
			class C
			{
				bool M(int[] a)
				{
					return a is {
						Length: 1,
					};
				}
			}
			#pragma warning restore ZA0196
			""";

		const string fixedSource = """
			#pragma warning disable ZA0196
			class C
			{
				bool M(int[] a)
				{
					return a is {
						Length: 1
					};
				}
			}
			#pragma warning restore ZA0196
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.AddTrailingPatternComma,
				DiagnosticDescriptors.RemoveTrailingPatternComma
			)
		);

		Assert.AreEqual(
			DiagnosticDescriptors.RemoveTrailingPatternComma.Id,
			result.Diagnostics.Single().Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task BothPatternHalvesLeaveOnlyMissingPatternCommasToTheAddingHalf()
	{
		const string source = """
			class C
			{
				bool M(int[] a)
				{
					return a is [
						1,
						..
					] and {
						Length: 2,
					};
				}

				int[] Values = [
					1
				];
			}
			""";

		const string fixedSource = """
			class C
			{
				bool M(int[] a)
				{
					return a is [
						1,
						..,
					] and {
						Length: 2,
					};
				}

				int[] Values = [
					1
				];
			}
			""";

		IReadOnlyDictionary<string, Microsoft.CodeAnalysis.ReportDiagnostic> rules =
			TestRuleSets.OnSuppressingAllOthers([
				DiagnosticDescriptors.AddTrailingPatternComma,
				DiagnosticDescriptors.RemoveTrailingPatternComma,
			]);

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(source, rules);

		Assert.AreEqual(
			DiagnosticDescriptors.AddTrailingPatternComma.Id,
			result.Diagnostics.Single().Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
		Assert.IsEmpty((await RoslynTestHarness.RunAllAsync(fixedSource, rules)).Diagnostics);
	}

	[TestMethod]
	public async Task PatternsAndExpressionsSettleOnOppositeCommasInEitherOrder()
	{
		const string patternCommas = """
			class C
			{
				int[] M(int[] a)
				{
					return a switch
					{
						[
							1,
							.. var rest,
						] and {
							Length: > 1,
						} => [
							.. rest
						],

						_ => new[] {
							0
						}
					};
				}
			}
			""";

		const string expressionCommas = """
			class C
			{
				int[] M(int[] a)
				{
					return a switch
					{
						[
							1,
							.. var rest
						] and {
							Length: > 1
						} => [
							.. rest,
						],

						_ => new[] {
							0,
						},
					};
				}
			}
			""";

		foreach (bool patterns in new[] { true, false })
		{
			string source = patterns ? expressionCommas : patternCommas;
			string fixedSource = patterns ? patternCommas : expressionCommas;

			var options = new RunOptions(RoslynTestHarness.AllAnalyzers)
			{
				DiagnosticOptions = TestRuleSets.Only(
					patterns
						? DiagnosticDescriptors.AddTrailingPatternComma
						: DiagnosticDescriptors.RemoveTrailingPatternComma,

					patterns
						? DiagnosticDescriptors.RemoveTrailingComma
						: DiagnosticDescriptors.AddTrailingComma
				),
			};

			foreach (bool bottom in new[] { false, true })
			{
				AnalyzerRunResult result = await RoslynTestHarness.RunIterativelyAsync(
					source,

					options with
					{
						FixesBottomFirst = bottom,
					}
				);

				RoslynTestHarness.AssertFixedText(fixedSource, result);
			}

			await RoslynTestHarness.AssertFixAllPerIdSettlesAsync(fixedSource, source, options);
		}
	}
}
