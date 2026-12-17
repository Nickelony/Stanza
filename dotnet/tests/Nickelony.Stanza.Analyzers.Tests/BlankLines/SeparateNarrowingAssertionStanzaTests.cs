using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.BlankLines;

namespace Nickelony.Stanza.Analyzers.Tests.BlankLines;

[TestClass]
public sealed class SeparateNarrowingAssertionStanzaTests
{
	private static readonly IReadOnlyDictionary<string, ReportDiagnostic> s_on =
		TestRuleSets.OnSuppressingAllOthers([
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
		]);

	[TestMethod]
	public async Task ANarrowingAssertionNeedsOnlyItsUpperBoundary()
	{
		const string source = """
			class C
			{
				void M(int x)
				{
					System.GC.KeepAlive(x);
					string text = x.ToString();
					System.Diagnostics.Debug.Assert(text != null);
					System.GC.KeepAlive(text);
				}
			}
			""";

		const string fixedSource = """
			class C
			{
				void M(int x)
				{
					System.GC.KeepAlive(x);

					string text = x.ToString();
					System.Diagnostics.Debug.Assert(text != null);
					System.GC.KeepAlive(text);
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateNarrowingAssertionStanzaAnalyzer>(
				source,
				s_on
			);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task APlainAssertionIsNoCheckedStanza()
	{
		const string source = """
			class C
			{
				void M(int x)
				{
					System.GC.KeepAlive(x);
					System.Diagnostics.Debug.Assert(x == 12);
					System.GC.KeepAlive(x);
				}
			}
			""";

		const string fixedSource = """
			class C
			{
				void M(int x)
				{
					System.GC.KeepAlive(x);
					System.Diagnostics.Debug.Assert(x == 12);
					System.GC.KeepAlive(x);
				}
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateNarrowingAssertionStanzaAnalyzer>(
				source,
				s_on
			);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AMixedAssertionPhaseIsNotAValidationStanza()
	{
		const string source = """
			class C
			{
				void M(int x)
				{
					System.GC.KeepAlive(x);
					string text = x.ToString();
					System.Diagnostics.Debug.Assert(text != null);
					System.Diagnostics.Debug.Assert(text.Length == 12);
					System.GC.KeepAlive(text);
				}
			}
			""";

		const string fixedSource = """
			class C
			{
				void M(int x)
				{
					System.GC.KeepAlive(x);
					string text = x.ToString();
					System.Diagnostics.Debug.Assert(text != null);
					System.Diagnostics.Debug.Assert(text.Length == 12);
					System.GC.KeepAlive(text);
				}
			}
			""";

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.OnSuppressingAllOthers([
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
		]);

		AnalyzerRunResult result = await RoslynTestHarness.RunIterativelyAsync(source, rules);

		RoslynTestHarness.AssertFixedText(fixedSource, result);

		AnalyzerRunResult settled = await RoslynTestHarness.ReportAllAsync(fixedSource, rules);

		Assert.IsEmpty(settled.Diagnostics);
	}

	[TestMethod]
	[DataRow(true, false, "ZA0023")]
	[DataRow(false, true, "ZA0024")]
	[DataRow(true, true, "ZA0023")]
	[DataRow(false, false, "")]
	public async Task AdjacentStanzasReportTheirSharedGapOnce(
		bool guards,
		bool assertions,
		string owner
	)
	{
		const string source = """
			class C
			{
				void M(string input)
				{
					System.ArgumentNullException.ThrowIfNull(input);
					var text = input.Trim();
					System.Diagnostics.Debug.Assert(text != null);
					System.GC.KeepAlive(text);
				}
			}
			""";

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.OnSuppressingAllOthers([
			.. guards ? new[] { DiagnosticDescriptors.SeparateCheckedStanza } : [],
			.. assertions ? new[] { DiagnosticDescriptors.SeparateNarrowingAssertionStanza } : [],
		]);

		AnalyzerRunResult result = await RoslynTestHarness.ReportAllAsync(source, rules);

		Assert.AreEqual(
			owner,
			string.Join(",", result.Diagnostics.Select(diagnostic => diagnostic.Id))
		);
	}

	[TestMethod]
	[DataRow(true, false, "")]
	[DataRow(false, true, "ZA0023,ZA0023")]
	[DataRow(true, true, "ZA0023,ZA0023")]
	public async Task AnAssertionFollowedByAGuardIsOneGuardChain(
		bool assertions,
		bool guards,
		string owners
	)
	{
		const string source = """
			class C
			{
				void M(string input)
				{
					System.GC.KeepAlive(input);
					var text = input.Trim();
					System.Diagnostics.Debug.Assert(text != null);
					if (text.Length == 0) return;
					System.GC.KeepAlive(text);
				}
			}
			""";

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.OnSuppressingAllOthers([
			.. guards ? new[] { DiagnosticDescriptors.SeparateCheckedStanza } : [],
			.. assertions ? new[] { DiagnosticDescriptors.SeparateNarrowingAssertionStanza } : [],
		]);

		AnalyzerRunResult result = await RoslynTestHarness.ReportAllAsync(source, rules);

		Assert.AreEqual(
			owners,
			string.Join(",", result.Diagnostics.Select(diagnostic => diagnostic.Id))
		);
	}
}
