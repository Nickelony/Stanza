using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.BlankLines;

namespace Nickelony.Stanza.Analyzers.Tests.BlankLines;

[TestClass]
public sealed class KeepNarrowingAssertionWithBindingTests
{
	private static readonly IReadOnlyDictionary<string, ReportDiagnostic> s_on = TestRuleSets.Only(
		DiagnosticDescriptors.KeepNarrowingAssertionWithBinding
	);

	[TestMethod]
	[CrossCutting]
	[DataRow(
		"System.ArgumentNullException.ThrowIfNull(one);\nSystem.ArgumentNullException.ThrowIfNull(two);",
		"ZA0060"
	)]
	[DataRow(
		"Debug.Assert(one != null);\nDebug.Assert(two != null);\nif (one == two) return;",
		"ZA0060"
	)]
	[DataRow("Debug.Assert(one != null);\nif (one == two) return;", "ZA0060")]
	[DataRow(
		"System.ArgumentNullException.ThrowIfNull(one);\nDebug.Assert(two != null);\nDebug.Assert(one == two);",
		null
	)]
	[DataRow("if (one == null) return;\nSystem.ArgumentNullException.ThrowIfNull(two);", "ZA0058")]
	[DataRow(
		"Debug.Assert(one != null);\nDebug.Assert(two != null);\nDebug.Assert(one == two);\nif (one == two) return;",
		null
	)]
	public async Task TheFirstCheckOwnsBindingsEvenWhenAGuardFollows(string checks, string? owner)
	{
		const string bindings =
			"using System.Diagnostics;\n\nobject one = new();\nobject two = new();";

		string source = $"{bindings}\n\n{checks}";
		string fixedSource = owner is null ? source : $"{bindings}\n{checks}";

		Dictionary<string, ReportDiagnostic> rules = TestRuleSets.OnSuppressingAllOthers([
			DiagnosticDescriptors.SeparateDeclarationRuns,
			DiagnosticDescriptors.KeepGuardWithBinding,
			DiagnosticDescriptors.KeepNarrowingAssertionWithBinding,
		]);

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(source, rules);

		if (owner is null)
		{
			Assert.IsEmpty(result.Diagnostics);
		}
		else
		{
			Assert.HasCount(1, result.Diagnostics);
			Assert.AreEqual(owner, result.Diagnostics[0].Id);
		}

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task CheckingEveryGapInANarrowingPhaseCostsInStepWithItsLength()
	{
		(int small, int large) = await LinearCost.AssertQueryLinearAsync(
			rule: StanzaRules.KeepNarrowingAssertionWithBinding,

			buildSource: count =>
				"class C { void M() {\nobject item = new();\n"
				+ string.Concat(
					Enumerable.Repeat("System.Diagnostics.Debug.Assert(item != null);\n", count)
				)
				+ "if (item == null) return;\n} }",

			units: 50,
			rules: s_on,

			query: container =>
				LinearCost.CountClaims(container, StanzaRules.KeepNarrowingAssertionWithBinding)
		);

		Assert.AreEqual(1, small);
		Assert.AreEqual(1, large);
	}

	[TestMethod]
	public async Task AnAssertionThatNarrowsTheBoundNameJoinsTheBinding()
	{
		const string source = """
			using System.Diagnostics;
			using System.Diagnostics.CodeAnalysis;

			class C
			{
				int M(int id)
				{
					string? name = Find(id);

					Debug.Assert(name != null);
					return name.Length;
				}

				int N(int id)
				{
					object? item = Find(id);

					Debug.Assert(item is string && id > 0);
					return id;
				}

				int O(int id)
				{
					string? name = Find(id);

					NotNull(name!);
					return name.Length;
				}

				int P(int id)
				{
					string? name = Find(id);

					System.ArgumentNullException.ThrowIfNull(name);
					return name.Length;
				}

				int Q(int id)
				{
					string? name = Find(id);

					Fail(name is null);
					return name.Length;
				}

				string? Find(int id) => id > 0 ? id.ToString() : null;

				static void NotNull([NotNull] object? value) => Debug.Assert(value != null);

				static void Fail([DoesNotReturnIf(true)] bool condition) => Debug.Assert(!condition);
			}
			""";

		const string fixedSource = """
			using System.Diagnostics;
			using System.Diagnostics.CodeAnalysis;

			class C
			{
				int M(int id)
				{
					string? name = Find(id);
					Debug.Assert(name != null);
					return name.Length;
				}

				int N(int id)
				{
					object? item = Find(id);
					Debug.Assert(item is string && id > 0);
					return id;
				}

				int O(int id)
				{
					string? name = Find(id);
					NotNull(name!);
					return name.Length;
				}

				int P(int id)
				{
					string? name = Find(id);
					System.ArgumentNullException.ThrowIfNull(name);
					return name.Length;
				}

				int Q(int id)
				{
					string? name = Find(id);
					Fail(name is null);
					return name.Length;
				}

				string? Find(int id) => id > 0 ? id.ToString() : null;

				static void NotNull([NotNull] object? value) => Debug.Assert(value != null);

				static void Fail([DoesNotReturnIf(true)] bool condition) => Debug.Assert(!condition);
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<KeepNarrowingAssertionWithBindingAnalyzer>(
				source,
				s_on
			);

		Assert.HasCount(5, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AnAssertionThatChecksAValueOrAnotherNameKeepsTheBlankLine()
	{
		const string source = """
			using System.Diagnostics;

			class C
			{
				int M(int id)
				{
					int total = Count(id);

					Assert.AreEqual(3, total);
					return total;
				}

				int N(int id)
				{
					string? name = Find(id);

					Debug.Assert(id > 0);
					return id;
				}

				int O(int id)
				{
					string? name = Find(id);

					Debug.Assert(name == null);
					return id;
				}

				int Count(int id) => id;

				string? Find(int id) => id > 0 ? id.ToString() : null;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<KeepNarrowingAssertionWithBindingAnalyzer>(
				source,
				s_on
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task AnAssertionThatLeadsARunOfAssertionsOrHasACommentKeepsTheBlankLine()
	{
		const string source = """
			using System.Diagnostics;

			class C
			{
				void M(int id)
				{
					string? name = Find(id);

					Debug.Assert(name != null);
					Assert.AreEqual(3, name.Length);
				}

				int N(int id)
				{
					string? name = Find(id);

					Debug.Assert(name != null);
					Debug.Assert(name.Length > 0);
					return name.Length;
				}

				int O(int id)
				{
					string? name = Find(id);

					// The lookup never misses here.
					Debug.Assert(name != null);
					return name.Length;
				}

				string? Find(int id) => id > 0 ? id.ToString() : null;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<KeepNarrowingAssertionWithBindingAnalyzer>(
				source,
				s_on
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task TheRuleWinsTheGapOverTheDeclarationAndAssertionRulesAndSettles()
	{
		const string source = """
			using System.Diagnostics;

			class C
			{
				int M(int id)
				{
					int first = id + 1;
					string? name = Find(first);

					Debug.Assert(name is not null);
					return name.Length;
				}

				string? Find(int id) => id > 0 ? id.ToString() : null;
			}
			""";

		const string fixedSource = """
			using System.Diagnostics;

			class C
			{
				int M(int id)
				{
					int first = id + 1;

					string? name = Find(first);
					Debug.Assert(name is not null);
					return name.Length;
				}

				string? Find(int id) => id > 0 ? id.ToString() : null;
			}
			""";

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			DiagnosticDescriptors.KeepNarrowingAssertionWithBinding,
			DiagnosticDescriptors.SeparateDeclarationRuns,
			DiagnosticDescriptors.SeparateAssertionRuns
		);

		AnalyzerRunResult result = await RoslynTestHarness.RunIterativelyAsync(source, rules);

		RoslynTestHarness.AssertFixedText(fixedSource, result);

		AnalyzerRunResult settled = await RoslynTestHarness.ReportAllAsync(fixedSource, rules);

		Assert.IsEmpty(settled.Diagnostics);
	}

	[TestMethod]
	public async Task AMultilineAssertionDoesNotJoinThroughCheckedGeometry()
	{
		const string source = """
			using System.Diagnostics;
			class C
			{
				void M()
				{
					object? value = Load();

					Debug.Assert(
						value is not null);
					Use(value);
				}
				object? Load() => null;
				void Use(object? value) { }
			}
			""";

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			DiagnosticDescriptors.KeepNarrowingAssertionWithBinding,
			DiagnosticDescriptors.SeparateNarrowingAssertionStanza,
			DiagnosticDescriptors.SeparateMultiLineConstructs
		);

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<KeepNarrowingAssertionWithBindingAnalyzer>(
				source,
				rules
			);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	[CrossCutting]
	public async Task APragmaOverTheAssertionReleasesItsGapToTheMultiLineRule()
	{
		const string source = """
			class C
			{
				void M(string? input)
				{
			#pragma warning disable ZA0060
					string? text = string.Concat(
						input,
						"x");
					System.Diagnostics.Debug.Assert(text != null);
					System.GC.KeepAlive(text);
			#pragma warning restore ZA0060
				}
			}
			""";

		const string fixedSource = """
			class C
			{
				void M(string? input)
				{
			#pragma warning disable ZA0060
					string? text = string.Concat(
						input,
						"x");

					System.Diagnostics.Debug.Assert(text != null);
					System.GC.KeepAlive(text);
			#pragma warning restore ZA0060
				}
			}
			""";

		Dictionary<string, ReportDiagnostic> rules = TestRuleSets.OnSuppressingAllOthers([
			DiagnosticDescriptors.KeepNarrowingAssertionWithBinding,
			DiagnosticDescriptors.SeparateMultiLineConstructs,
		]);

		await RoslynTestHarness.AssertSettlesInEveryFixOrderAsync(
			fixedSource,
			source,
			new RunOptions(RoslynTestHarness.AllAnalyzers) { DiagnosticOptions = rules }
		);
	}
}
