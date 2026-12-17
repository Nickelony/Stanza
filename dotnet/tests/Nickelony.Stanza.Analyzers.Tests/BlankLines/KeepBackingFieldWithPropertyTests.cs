using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.BlankLines;

namespace Nickelony.Stanza.Analyzers.Tests.BlankLines;

[TestClass]
public sealed class KeepBackingFieldWithPropertyTests
{
	private static readonly IReadOnlyDictionary<string, ReportDiagnostic> s_on = TestRuleSets.Only(
		DiagnosticDescriptors.KeepBackingFieldWithProperty
	);

	[TestMethod]
	public async Task OnlyUsesOfTheFieldItselfBindThePair()
	{
		const string source = """
			class C
			{
				private string _name = "";

				public string Name
				{
					get => _name;
					set => SetField(ref _name, value);
				}

				private static int storage;

				public static int Count => C.storage;

				int x;

				[System.Obsolete]
				private int X { init { this.x = value; } }

				class Inner
				{
					private int x;

					public int Y { get { return x; } }
				}

				void SetField(ref string target, string x) => target = x;
			}
			""";

		const string fixedSource = """
			class C
			{
				private string _name = "";
				public string Name
				{
					get => _name;
					set => SetField(ref _name, value);
				}

				private static int storage;
				public static int Count => C.storage;

				int x;
				[System.Obsolete]
				private int X { init { this.x = value; } }

				class Inner
				{
					private int x;
					public int Y { get { return x; } }
				}

				void SetField(ref string target, string x) => target = x;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<KeepBackingFieldWithPropertyAnalyzer>(source, s_on);

		Assert.HasCount(4, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	[DataRow("class C { int x;\n\nint X => x; C() { x = 1; } }")]
	[DataRow("class C { int x;\n\nint X => x; int Y => x; }")]
	[DataRow("class C { int x;\n\nint X => x; void F(C c) { c.x++; } }")]
	[DataRow("class C { int x;\n\nint X => x; class D { int F(C c) => c.x; } }")]
	[DataRow("class C { static int x;\n\nstatic int X => x; int y = x; }")]
	[DataRow("class C { int x;\n\nint X { get { int x = 3; return x; } } }")]
	[DataRow("class C { int value;\n\nint X { set { _ = value; } } }")]
	[DataRow("class C { int x;\n\nint X => new C().x; }")]
	[DataRow("class C { int x;\n\nstring X => nameof(x); }")]
	[DataRow("class C { int x;\n\nint X => 1; }")]
	[DataRow("class C { int x;\nint X => x; }")]
	[DataRow("class C { static int x;\n\nint X => x; }")]
	[DataRow("class C { protected int x;\n\nint X => x; }")]
	[DataRow("class C { private protected int x;\n\nint X => x; }")]
	[DataRow("class C { const int x = 0;\n\nstatic int X => x; }")]
	[DataRow("class C { int x, y;\n\nint X => x; }")]
	[DataRow("partial class C { int x;\n\nint X => x; }")]
	[DataRow("class C { int x; // count\n\nint X => x; }")]
	[DataRow("class C { int x;\n\n/// <summary>Count.</summary>\nint X => x; }")]
	[DataRow("class C { int x;\n\n#region A\nint X => x;\n#endregion\n}")]
	[DataRow("class C { int x;\n\nint X => x;\n#if OTHER\nint Y => x;\n#endif\n}")]
	public async Task AnUnprovenOrTightPairKeepsItsGap(string source)
	{
		AnalyzerRunResult result =
			await RoslynTestHarness.ReportAsync<KeepBackingFieldWithPropertyAnalyzer>(source, s_on);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task APropertyWithAMissingOperandKeepsItsGap()
	{
		const string source = "class C { int x;\n\nint X => x + ; }";

		var options = new RunOptions([new KeepBackingFieldWithPropertyAnalyzer()])
		{
			DiagnosticOptions = s_on,
			RequireCompiles = false,
		};

		AnalyzerRunResult result = await RoslynTestHarness.ReportAsync(source, options);
		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	[CrossCutting]
	public async Task TheGroupTakesItsSeparationAboveTheFieldInEveryFixOrder()
	{
		const string source =
			"class C\n{\n\tint other;\n\tprivate int x;\n\n\tpublic int X\n\t{\n\t\tget => x;\n\t}\n\tpublic int Y => 2;\n}";

		const string fixedSource =
			"class C\n{\n\tint other;\n\n\tprivate int x;\n\tpublic int X\n\t{\n\t\tget => x;\n\t}\n\n\tpublic int Y => 2;\n}";

		Dictionary<string, ReportDiagnostic> rules = TestRuleSets.OnSuppressingAllOthers([
			DiagnosticDescriptors.KeepBackingFieldWithProperty,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
			DiagnosticDescriptors.SeparateDeclarationRuns,
			DiagnosticDescriptors.SeparateMemberGroups,
			DiagnosticDescriptors.SeparateModifierGroups,
			DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
			DiagnosticDescriptors.GatherRunOfLooseMembers,
			DiagnosticDescriptors.KeepRunOfMembersTogether,
		]);

		AnalyzerRunResult result = await RoslynTestHarness.ReportAllAsync(source, rules);

		Assert.AreSequenceEqual(
			["ZA0001", "ZA0065", "ZA0001"],
			[.. result.Diagnostics.OrderBy(d => d.Location.SourceSpan.Start).Select(d => d.Id)]
		);

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(
			fixedSource,
			source,
			new RunOptions(RoslynTestHarness.AllAnalyzers) { DiagnosticOptions = rules }
		);
	}

	[TestMethod]
	[CrossCutting]
	[DataRow(true)]
	[DataRow(false)]
	public async Task MemberAndModifierGroupsMoveOneBoundaryEvenFromATightPair(bool loose)
	{
		string source =
			"class C\n{\n\tprivate int other;\n\tprivate int x;\n"
			+ (loose ? "\n" : string.Empty)
			+ "\tpublic int X => x;\n\tpublic int Y => 1;\n}";

		const string fixedSource =
			"class C\n{\n\tprivate int other;\n\n\tprivate int x;\n\tpublic int X => x;\n\tpublic int Y => 1;\n}";

		Dictionary<string, ReportDiagnostic> rules = TestRuleSets.OnSuppressingAllOthers([
			DiagnosticDescriptors.KeepBackingFieldWithProperty,
			DiagnosticDescriptors.SeparateMemberGroups,
			DiagnosticDescriptors.SeparateModifierGroups,
			DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
			DiagnosticDescriptors.GatherRunOfLooseMembers,
			DiagnosticDescriptors.KeepRunOfMembersTogether,
		]);

		AnalyzerRunResult result = await RoslynTestHarness.ReportAllAsync(source, rules);
		Assert.HasCount(loose ? 2 : 1, result.Diagnostics);

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(
			fixedSource,
			source,
			new RunOptions(RoslynTestHarness.AllAnalyzers) { DiagnosticOptions = rules }
		);
	}

	[TestMethod]
	[CrossCutting]
	[DataRow(true)]
	[DataRow(false)]
	public async Task ADisabledOrSilencedKeeperHandsTheGapBack(bool silenced)
	{
		string prefix = silenced ? "#pragma warning disable ZA0065\n" : string.Empty;

		const string source = "class C\n{\n\tint x;\n\tint X\n\t{\n\t\tget => x;\n\t}\n}";
		const string fixedSource = "class C\n{\n\tint x;\n\n\tint X\n\t{\n\t\tget => x;\n\t}\n}";

		Dictionary<string, ReportDiagnostic> rules = TestRuleSets.OnSuppressingAllOthers(
			silenced
				?
				[
					DiagnosticDescriptors.KeepBackingFieldWithProperty,
					DiagnosticDescriptors.SeparateMultiLineConstructs,
				]
				: [DiagnosticDescriptors.SeparateMultiLineConstructs]
		);

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(prefix + source, rules);
		RoslynTestHarness.AssertFixedText(prefix + fixedSource, result);
	}

	[TestMethod]
	[CrossCutting]
	[DataRow("int X => x;", "ZA0054")]
	[DataRow("int X\n\t{\n\t\tget => x;\n\t}", "ZA0065")]
	public async Task OnlySingleLinePairsBelongToTheTwoUnitRule(string property, string owner)
	{
		string source = "class C\n{\n\tint x;\n\n\t" + property + "\n}";
		string fixedSource = "class C\n{\n\tint x;\n\t" + property + "\n}";

		Dictionary<string, ReportDiagnostic> rules = TestRuleSets.OnSuppressingAllOthers([
			DiagnosticDescriptors.KeepBackingFieldWithProperty,
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
		]);

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(source, rules);
		Assert.AreEqual(owner, result.Diagnostics.Single().Id);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task ClaimingEveryPairCostsInStepWithTheNumberOfMembers()
	{
		(int small, int large) = await LinearCost.AssertQueryLinearAsync(
			rule: StanzaRules.KeepBackingFieldWithProperty,

			buildSource: count =>
				"class C {\n"
				+ string.Concat(
					Enumerable.Range(0, count).Select(i => $"int x{i};\nint X{i} => x{i};\n")
				)
				+ "}",

			units: 50,
			rules: s_on,

			query: container =>
				LinearCost.CountClaims(container, StanzaRules.KeepBackingFieldWithProperty),

			// Roslyn can bind some property bodies before the query. Bind them all without filling the keeper's cache.
			prepare: container => BlankLineBackingFields.ReadGaps(container)
		);

		Assert.AreEqual(50, small);
		Assert.AreEqual(200, large);
	}
}
