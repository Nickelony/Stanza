using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Nickelony.Stanza.Analyzers.Tests.BlankLines;

/// <summary>
/// Pins each claim view of a container with an input that a plain read cannot settle, as the claims
/// of such an input then read each other without end.
/// </summary>
[TestClass]
public sealed class KeptPairClaimViewTests
{
	private const string Header =
		"class ReviewItem { public ReviewItem() { } public ReviewItem(int value) { } public void Check() { } public void Call() { } }\n"
		+ "class C\n{\n\tobject M(int[] values)\n\t{\n";

	private const string Footer =
		"\t}\n\n\tvoid Check(int[] values) { }\n\n\tint Sum(int[] values) => values.Length;\n}\n";

	private static readonly Dictionary<string, ReportDiagnostic> s_rules =
		TestRuleSets.OnSuppressingAllOthers([
			DiagnosticDescriptors.KeepGuardClausesTogether,
			DiagnosticDescriptors.KeepGuardWithBinding,
			DiagnosticDescriptors.KeepJumpWithBinding,
			DiagnosticDescriptors.KeepNarrowingAssertionWithBinding,
			DiagnosticDescriptors.KeepDependentBindingsTogether,
			DiagnosticDescriptors.KeepInitializationWithCalls,
			DiagnosticDescriptors.KeepAccumulatorWithLoop,
			DiagnosticDescriptors.SeparateJumpStatement,
			DiagnosticDescriptors.SeparateDeclarationRuns,
			DiagnosticDescriptors.SeparateInvocationRuns,
			DiagnosticDescriptors.KeepRunOfStatementsTogether,
		]);

	private static readonly Dictionary<string, string> s_options = new()
	{
		["stanza_guard_roots"] = "Check",
	};

	// IgnoredOpeningKeepers: the jump keeper reads the runs without its own claims, as the runs read its claim in turn.
	[TestMethod]
	public async Task TheJumpKeeperJoinsALoneBindingBelowAGuardedStanza()
	{
		await AssertSettlesAsync(
			body: "int total = Sum(values);\nCheck(values);\n\nvar item = new ReviewItem(total);\n\nreturn item;\n",
			fixedBody: "int total = Sum(values);\nCheck(values);\n\nvar item = new ReviewItem(total);\nreturn item;\n",
			reporters: [DiagnosticDescriptors.KeepJumpWithBinding]
		);
	}

	// ReadsRuns: the displaced border of a kept group inside a read of the runs takes the gap above the group as it stands.
	[TestMethod]
	public async Task TheGuardKeeperAndTheKeptRunEachTakeTheirOwnGap()
	{
		await AssertSettlesAsync(
			body: "var item = new ReviewItem();\nint total = Sum(values);\n\nif (total > 9) return total;\nCheck(values);\n\nitem.Check();\nreturn null;\n",
			fixedBody: "var item = new ReviewItem();\n\nint total = Sum(values);\nif (total > 9) return total;\nCheck(values);\nitem.Check();\n\nreturn null;\n",

			reporters:
			[
				DiagnosticDescriptors.KeepGuardWithBinding,
				DiagnosticDescriptors.KeepRunOfStatementsTogether,
			]
		);
	}

	// ReadsOpenings: the initialization keeper reads whether its opening stands without asking the run rules again.
	[TestMethod]
	public async Task TheInitializationKeeperJoinsTheFirstCallAndTheJumpRuleSetsTheThrowApart()
	{
		await AssertSettlesAsync(
			body: "int total = 0;\n\nvar item = new ReviewItem();\n\nitem.Call();\nthrow new System.InvalidOperationException(total.ToString());\n",
			fixedBody: "int total = 0;\n\nvar item = new ReviewItem();\nitem.Call();\n\nthrow new System.InvalidOperationException(total.ToString());\n",

			reporters:
			[
				DiagnosticDescriptors.KeepInitializationWithCalls,
				DiagnosticDescriptors.SeparateJumpStatement,
			]
		);
	}

	// ReadsOpenings: the openings of a tight declaration are read without the openings of the keepers that read them.
	[TestMethod]
	public async Task AnInitializationBelowATightDeclarationKeepsTheGapAboveItsCall()
	{
		const string body =
			"int total = 0;\nvar item = new ReviewItem();\n\nitem.Call();\nthrow new System.InvalidOperationException(total.ToString());\n";

		await AssertSettlesAsync(body, fixedBody: body, reporters: []);
	}

	private static async Task AssertSettlesAsync(
		string body,
		string fixedBody,
		DiagnosticDescriptor[] reporters
	)
	{
		string source = Header + Indent(body) + Footer;

		AnalyzerRunResult reported = await RoslynTestHarness.ReportAllAsync(
			source,
			s_rules,
			s_options
		);

		Assert.AreSequenceEqual(
			[.. reporters.Select(rule => rule.Id)],
			[.. reported.Diagnostics.Select(diagnostic => diagnostic.Id)],
			SequenceOrder.InAnyOrder
		);

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(source, s_rules, s_options);
		RoslynTestHarness.AssertFixedText(Header + Indent(fixedBody) + Footer, result);
	}

	private static string Indent(string body)
	{
		return string.Concat(
					body.Split('\n').Select(line => line.Length == 0 ? "\n" : "\t\t" + line + "\n")
				)
				.TrimEnd('\n') + "\n";
	}
}
