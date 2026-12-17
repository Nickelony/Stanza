using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Nickelony.Stanza.Analyzers.Tests.Convergence;

/// <summary>A report-only rule still reports, and the rules waiting for it still wait.</summary>
[TestClass]
public sealed class ReportOnlyWaitTests
{
	[TestMethod]
	public async Task ALowerGapWaitsForTheListedUpperGapAndTheRunSettles()
	{
		const string source = """
			class C
			{
				private static int _a;
				private int _b;
				private string _c;
				private string _d;
			}
			""";

		const string handFixed = """
			class C
			{
				private static int _a;

				private int _b;
				private string _c;
				private string _d;
			}
			""";

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			DiagnosticDescriptors.SeparateModifierGroups,
			DiagnosticDescriptors.SeparateSameTypeDeclarationRuns
		);

		// The listed rule's fix is never applied, so this is the text the run leaves: one finding, and nothing for the waiting rule.
		AnalyzerRunResult left = await RoslynTestHarness.ReportAllAsync(source, rules);

		Assert.AreSequenceEqual(
			[DiagnosticDescriptors.SeparateModifierGroups.Id],
			[.. left.Diagnostics.Select(static diagnostic => diagnostic.Id)]
		);

		// Fixed by hand, the waiting rule reports its own gap, so nothing is lost.
		AnalyzerRunResult afterHand = await RoslynTestHarness.ReportAllAsync(handFixed, rules);

		Assert.AreSequenceEqual(
			[DiagnosticDescriptors.SeparateSameTypeDeclarationRuns.Id],
			[.. afterHand.Diagnostics.Select(static diagnostic => diagnostic.Id)]
		);
	}

	[TestMethod]
	public async Task AGroupingRuleWaitsForTheListedKeepRuleAndTheRunSettles()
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

		const string handFixed = """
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

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.OnSuppressingAllOthers([
			DiagnosticDescriptors.KeepRunOfStatementsTogether,
			DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
			DiagnosticDescriptors.SeparateDeclarationRuns,
		]);

		AnalyzerRunResult left = await RoslynTestHarness.ReportAllAsync(source, rules);

		Assert.AreSequenceEqual(
			[DiagnosticDescriptors.KeepRunOfStatementsTogether.Id],
			[.. left.Diagnostics.Select(static diagnostic => diagnostic.Id)]
		);

		AnalyzerRunResult afterHand = await RoslynTestHarness.ReportAllAsync(handFixed, rules);

		Assert.AreSequenceEqual(
			[DiagnosticDescriptors.SeparateSameTypeDeclarationRuns.Id],
			[.. afterHand.Diagnostics.Select(static diagnostic => diagnostic.Id)]
		);
	}

	[TestMethod]
	public async Task AGatherRuleLeavesTheContainerToTheListedKeepRuleAndTheRunSettles()
	{
		const string source = """
			class C
			{
				void M()
				{
					first = 1;

					second = 2;

					third = 3;

					fourth = 4;

					int a = 0;

					int b = 0;
				}

				int first, second, third, fourth;
			}
			""";

		AnalyzerRunResult gatherAlone = await RoslynTestHarness.ReportAllAsync(
			source,
			TestRuleSets.OnSuppressingAllOthers([DiagnosticDescriptors.GatherRunOfLooseStatements])
		);

		Assert.IsTrue(
			gatherAlone.Diagnostics.Any(static diagnostic =>
				diagnostic.Id == DiagnosticDescriptors.GatherRunOfLooseStatements.Id
			)
		);

		AnalyzerRunResult both = await RoslynTestHarness.ReportAllAsync(
			source,

			TestRuleSets.OnSuppressingAllOthers([
				DiagnosticDescriptors.KeepRunOfStatementsTogether,
				DiagnosticDescriptors.SeparateDeclarationRuns,
				DiagnosticDescriptors.GatherRunOfLooseStatements,
			])
		);

		// The keep rule is listed, so its fix is never written; the gather rule still leaves the container to it, and the run settles there.
		Assert.AreSequenceEqual(
			[DiagnosticDescriptors.KeepRunOfStatementsTogether.Id],
			[.. both.Diagnostics.Select(static diagnostic => diagnostic.Id)]
		);
	}
}
