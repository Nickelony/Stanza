using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.BlankLines;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.BlankLines;

[TestClass]
public sealed class SeparateCommentedSiblingTests
{
	// Each row is one kind of container, with a comment directly above its second unit.
	public static IEnumerable<object[]> Containers { get; } =
	[
		[
			"statements",

			"""
				class C
				{
					void M()
					{
						Prepare();
						// Run the step.
						Run();
					}

					void Prepare() { }

					void Run() { }
				}
				""",

			"""
				class C
				{
					void M()
					{
						Prepare();

						// Run the step.
						Run();
					}

					void Prepare() { }

					void Run() { }
				}
				""",
		],

		[
			"members",

			"""
				class C
				{
					int first;
					// The second field.
					int second;
				}
				""",

			"""
				class C
				{
					int first;

					// The second field.
					int second;
				}
				""",
		],

		[
			"namespace members",

			"""
				namespace N
				{
					class First { }
					// The second type.
					class Second { }
				}
				""",

			"""
				namespace N
				{
					class First { }

					// The second type.
					class Second { }
				}
				""",
		],

		[
			"enum members",

			"""
				enum Mode
				{
					Off,
					// Not used yet.
					On,
				}
				""",

			"""
				enum Mode
				{
					Off,

					// Not used yet.
					On,
				}
				""",
		],

		[
			"initializer members with commented-out code",

			"""
				using System.Collections.Generic;

				class C
				{
					Dictionary<string, int> map = new Dictionary<string, int>
					{
						["a"] = 1,
						// ["b"] = 2,
						["c"] = 3,
					};
				}
				""",

			"""
				using System.Collections.Generic;

				class C
				{
					Dictionary<string, int> map = new Dictionary<string, int>
					{
						["a"] = 1,

						// ["b"] = 2,
						["c"] = 3,
					};
				}
				""",
		],

		[
			"collection elements",

			"""
				class C
				{
					int[] numbers = new[]
					{
						1,
						// Skip two.
						3,
					};
				}
				""",

			"""
				class C
				{
					int[] numbers = new[]
					{
						1,

						// Skip two.
						3,
					};
				}
				""",
		],

		[
			"arguments",

			"""
				class C
				{
					void M()
					{
						Call(
							1,
							// The second argument.
							2
						);
					}

					void Call(int first, int second) { }
				}
				""",

			"""
				class C
				{
					void M()
					{
						Call(
							1,

							// The second argument.
							2
						);
					}

					void Call(int first, int second) { }
				}
				""",
		],

		[
			"parameters",

			"""
				class C
				{
					void M(
						int first,
						// The second parameter.
						int second
					) { }
				}
				""",

			"""
				class C
				{
					void M(
						int first,

						// The second parameter.
						int second
					) { }
				}
				""",
		],

		[
			"tuple elements",

			"""
				class C
				{
					void M()
					{
						var pair = (
							1,
							// The second element.
							2
						);
					}
				}
				""",

			"""
				class C
				{
					void M()
					{
						var pair = (
							1,

							// The second element.
							2
						);
					}
				}
				""",
		],

		[
			"tuple type elements",

			"""
				class C
				{
					(
						int First,
						// The second element.
						int Second
					) Pair;
				}
				""",

			"""
				class C
				{
					(
						int First,

						// The second element.
						int Second
					) Pair;
				}
				""",
		],

		[
			"switch sections",

			"""
				class C
				{
					void M(int value)
					{
						switch (value)
						{
							case 1: return;
							// The other value.
							case 2: return;
						}
					}
				}
				""",

			"""
				class C
				{
					void M(int value)
					{
						switch (value)
						{
							case 1: return;

							// The other value.
							case 2: return;
						}
					}
				}
				""",
		],

		[
			"switch expression arms",

			"""
				class C
				{
					string M(int value)
					{
						return value switch
						{
							1 => "one",
							// The other value.
							_ => "other",
						};
					}
				}
				""",

			"""
				class C
				{
					string M(int value)
					{
						return value switch
						{
							1 => "one",

							// The other value.
							_ => "other",
						};
					}
				}
				""",
		],

		[
			"accessors",

			"""
				class C
				{
					int _value;

					int Value
					{
						get { return _value; }
						// The setter.
						set { _value = value; }
					}
				}
				""",

			"""
				class C
				{
					int _value;

					int Value
					{
						get { return _value; }

						// The setter.
						set { _value = value; }
					}
				}
				""",
		],

		[
			"declarators",

			"""
				class C
				{
					void M()
					{
						int first = 1,
							// The second one.
							second = 2;
					}
				}
				""",

			"""
				class C
				{
					void M()
					{
						int first = 1,

							// The second one.
							second = 2;
					}
				}
				""",
		],

		[
			"import directives",

			"""
				using System;
				// The text helpers.
				using System.Text;

				class C { }
				""",

			"""
				using System;

				// The text helpers.
				using System.Text;

				class C { }
				""",
		],

		[
			"a delimited comment",

			"""
				class C
				{
					void M()
					{
						Prepare();
						/* Run the step. */
						Run();
					}

					void Prepare() { }

					void Run() { }
				}
				""",

			"""
				class C
				{
					void M()
					{
						Prepare();

						/* Run the step. */
						Run();
					}

					void Prepare() { }

					void Run() { }
				}
				""",
		],

		[
			"a run of comments",

			"""
				class C
				{
					void M()
					{
						Prepare();
						// Run the step,
						// which takes a while.
						Run();
					}

					void Prepare() { }

					void Run() { }
				}
				""",

			"""
				class C
				{
					void M()
					{
						Prepare();

						// Run the step,
						// which takes a while.
						Run();
					}

					void Prepare() { }

					void Run() { }
				}
				""",
		],

		[
			"a comment after a trailing comment",

			"""
				class C
				{
					void M()
					{
						Prepare(); // Prepared.
						// Run the step.
						Run();
					}

					void Prepare() { }

					void Run() { }
				}
				""",

			"""
				class C
				{
					void M()
					{
						Prepare(); // Prepared.

						// Run the step.
						Run();
					}

					void Prepare() { }

					void Run() { }
				}
				""",
		],

		[
			"a comment after the separator comment of a list",

			"""
				class C
				{
					void M()
					{
						Call(
							1, // The first argument.
							// The second argument.
							2
						);
					}

					void Call(int first, int second) { }
				}
				""",

			"""
				class C
				{
					void M()
					{
						Call(
							1, // The first argument.

							// The second argument.
							2
						);
					}

					void Call(int first, int second) { }
				}
				""",
		],
	];

	// Each row is a gap the rule has to leave as written.
	public static IEnumerable<object[]> QuietGaps { get; } =
	[
		[
			"the first statement of a block",

			"""
				class C
				{
					void M()
					{
						// Prepare first.
						Prepare();
					}

					void Prepare() { }
				}
				""",
		],

		[
			"the first statement after a case label",

			"""
				class C
				{
					void M(int value)
					{
						switch (value)
						{
							case 1:
								// Prepare first.
								Prepare();
								break;
						}
					}

					void Prepare() { }
				}
				""",
		],

		[
			"the first member of a type",

			"""
				class C
				{
					// The first field.
					int first;
				}
				""",
		],

		[
			"the first initializer member",

			"""
				class C
				{
					object item = new
					{
						// The first member.
						First = 1,
						Second = 2,
					};
				}
				""",
		],

		[
			"a file header above the first import directive",

			"""
				// The header of this file.
				using System;

				class C { }
				""",
		],

		[
			"a gap that already has a blank line above the comment",

			"""
				class C
				{
					void M()
					{
						Prepare();

						// Run the step.
						Run();
					}

					void Prepare() { }

					void Run() { }
				}
				""",
		],

		[
			"a directive in the gap",

			"""
				class C
				{
					void M()
					{
						Prepare();
				#if DEBUG
						// Run the step.
						Run();
				#endif
					}

					void Prepare() { }

					void Run() { }
				}
				""",
		],

		[
			"a region marker in the gap",

			"""
				class C
				{
					int first;
				#region Second
					// The second field.
					int second;
				#endregion
				}
				""",
		],

		[
			"a multi-line unit before the comment",

			"""
				class C
				{
					void M()
					{
						Call(
							1);
						// Run the step.
						Run();
					}

					void Call(int value) { }

					void Run() { }
				}
				""",
		],

		[
			"a multi-line unit after the comment",

			"""
				class C
				{
					void M()
					{
						Run();
						// Call the step.
						Call(
							1);
					}

					void Call(int value) { }

					void Run() { }
				}
				""",
		],

		[
			"a comment that trails the previous unit",

			"""
				class C
				{
					void M()
					{
						Prepare(); // Prepared.
						Run();
					}

					void Prepare() { }

					void Run() { }
				}
				""",
		],

		[
			"a comment that trails the separator of the previous unit",

			"""
				class C
				{
					void M()
					{
						Call(
							1, // The first argument.
							2
						);
					}

					void Call(int first, int second) { }
				}
				""",
		],

		[
			"a comment with a blank line between it and the unit",

			"""
				class C
				{
					void M()
					{
						Prepare();
						// Not about the step below.

						Run();
					}

					void Prepare() { }

					void Run() { }
				}
				""",
		],

		[
			"a comment on the line of the unit",

			"""
				class C
				{
					void M()
					{
						Prepare();
						/* Run the step. */ Run();
					}

					void Prepare() { }

					void Run() { }
				}
				""",
		],

		[
			"a documentation comment",

			"""
				class C
				{
					int first;
					/// <summary>The second field.</summary>
					int second;
				}
				""",
		],

		[
			"a delimited documentation comment",

			"""
				class C
				{
					int first;
					/** <summary>The second field.</summary> */
					int second;
				}
				""",
		],

		[
			"a documentation comment above a plain comment",

			"""
				class C
				{
					int first;
					/// <summary>The second field.</summary>
					// Not a summary.
					int second;
				}
				""",
		],

		[
			"a documentation comment with a blank line between it and the unit",

			"""
				class C
				{
					int first;
					/// <summary>The second field.</summary>

					int second;
				}
				""",
		],

		[
			"siblings with no comment",

			"""
				class C
				{
					void M()
					{
						Prepare();
						Run();
					}

					void Prepare() { }

					void Run() { }
				}
				""",
		],
	];

	[TestMethod]
	[DynamicData(
		nameof(Containers),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task ABlankLineGoesAboveTheCommentOfASingleLineSibling(
		string name,
		string source,
		string fixedSource
	)
	{
		AnalyzerRunResult result = await RunAsync(source);

		Assert.HasCount(1, result.Diagnostics, name);
		RoslynTestHarness.AssertFixedText(fixedSource, result, name);
	}

	[TestMethod]
	[DynamicData(
		nameof(QuietGaps),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task AGapThatIsNotAMissingBlankLineAboveACommentIsLeftAlone(
		string name,
		string source
	)
	{
		AnalyzerRunResult result = await RunAsync(source);
		Assert.IsEmpty(result.Diagnostics, name);
	}

	[TestMethod]
	public async Task EachCommentedSiblingOfAContainerIsReportedAndFixed()
	{
		const string source = """
			class C
			{
				void M()
				{
					Prepare();
					// Run the step.
					Run();
					// Finish the step.
					Finish();
				}

				void Prepare() { }

				void Run() { }

				void Finish() { }
			}
			""";

		const string fixedSource = """
			class C
			{
				void M()
				{
					Prepare();

					// Run the step.
					Run();

					// Finish the step.
					Finish();
				}

				void Prepare() { }

				void Run() { }

				void Finish() { }
			}
			""";

		AnalyzerRunResult result = await RunAsync(source);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task TheReportStandsOnTheFirstTokenOfTheCommentedSibling()
	{
		const string source = """
			class C
			{
				void M()
				{
					Prepare();
					// Run the step.
					Run();
				}

				void Prepare() { }

				void Run() { }
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.ReportAsync<SeparateCommentedSiblingAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.SeparateCommentedSibling)
			);

		Assert.HasCount(1, result.Diagnostics);
		Assert.AreEqual(6, result.Diagnostics[0].Location.GetLineSpan().StartLinePosition.Line);

		Assert.AreEqual(
			"Prepare();",
			source.Substring(result.Diagnostics[0].AdditionalLocations[0].SourceSpan.Start, 10)
		);
	}

	// A grouping rule that asks for the same blank line reports the gap too, and either fix writes it once.
	[TestMethod]
	public async Task AGroupingRuleThatWantsTheSameBlankLineSettlesOnOne()
	{
		const string source = """
			class C
			{
				void M()
				{
					int first = 1;
					int second = 2;
					// Run the step.
					Run();
				}

				void Run() { }
			}
			""";

		const string fixedSource = """
			class C
			{
				void M()
				{
					int first = 1;
					int second = 2;

					// Run the step.
					Run();
				}

				void Run() { }
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.SeparateDeclarationRuns,
				DiagnosticDescriptors.SeparateCommentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateCommentedSibling.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AGroupingRuleReportsTheGapAsBeforeWhereThisRuleIsOff()
	{
		const string source = """
			class C
			{
				void M()
				{
					int first = 1;
					int second = 2;
					// Run the step.
					Run();
				}

				void Run() { }
			}
			""";

		const string fixedSource = """
			class C
			{
				void M()
				{
					int first = 1;
					int second = 2;

					// Run the step.
					Run();
				}

				void Run() { }
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateDeclarationRuns)
		);

		Assert.HasCount(1, result.Diagnostics);
		Assert.AreEqual(DiagnosticDescriptors.SeparateDeclarationRuns.Id, result.Diagnostics[0].Id);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task AnImportRuleThatWantsTheSameBlankLineSettlesOnOne()
	{
		const string source = """
			using System;
			// Say hello.
			Helpers.DoThing();
			""";

		const string fixedSource = """
			using System;

			// Say hello.
			Helpers.DoThing();
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.SeparateImportSection,
				DiagnosticDescriptors.SeparateCommentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateCommentedSibling.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// Each row is a grouping rule that asks for the blank line above a commented sibling,
	// with the rule that would write the same line turned off, so only the rule in the row defers.
	public static IEnumerable<object?[]> DeferringRules { get; } =
	[
		[
			DiagnosticDescriptors.SeparateMemberGroups,
			null,

			"""
				class C
				{
					public void First() { }
					public void Second() { }
					// The property.
					public int Third { get; set; }
				}
				""",

			"""
				class C
				{
					public void First() { }
					public void Second() { }

					// The property.
					public int Third { get; set; }
				}
				""",
		],

		[
			DiagnosticDescriptors.SeparateModifierGroups,
			null,

			"""
				class C
				{
					public static void First() { }
					public static void Second() { }
					// The instance method.
					public void Third() { }
				}
				""",

			"""
				class C
				{
					public static void First() { }
					public static void Second() { }

					// The instance method.
					public void Third() { }
				}
				""",
		],

		[
			DiagnosticDescriptors.SeparateSameTypeDeclarationRuns,
			DiagnosticDescriptors.SeparateDeclarationRuns,

			"""
				class C
				{
					void M()
					{
						int first = 1;
						int second = 2;
						// The text.
						string third = "x";
					}
				}
				""",

			"""
				class C
				{
					void M()
					{
						int first = 1;
						int second = 2;

						// The text.
						string third = "x";
					}
				}
				""",
		],

		[
			DiagnosticDescriptors.SeparateImportGroups,
			null,

			"""
				using System;
				// The static imports.
				using static System.Math;

				class C { }
				""",

			"""
				using System;

				// The static imports.
				using static System.Math;

				class C { }
				""",
		],
	];

	[TestMethod]
	[DynamicData(
		nameof(DeferringRules),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task EachGroupingRuleLeavesTheGapAboveACommentedSiblingToThisRule(
		DiagnosticDescriptor grouping,
		DiagnosticDescriptor? turnedOff,
		string source,
		string fixedSource
	)
	{
		Dictionary<string, ReportDiagnostic> rules = new(
			TestRuleSets.Only(grouping, DiagnosticDescriptors.SeparateCommentedSibling),
			StringComparer.Ordinal
		);

		if (turnedOff is not null)
			rules[turnedOff.Id] = ReportDiagnostic.Suppress;

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(source, rules);

		Assert.HasCount(1, result.Diagnostics, grouping.Id);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateCommentedSibling.Id,
			result.Diagnostics[0].Id,
			grouping.Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result, grouping.Id);
	}

	// The rule takes the gap above a comment in a delimited list unless the scope says `blocks`, and an unknown value reads as `all`.
	[TestMethod]
	[DataRow("all")]
	[DataRow("unknown")]
	public async Task ThisRuleSeparatesACommentedListElementWhereTheTightRuleIsOn(string scope)
	{
		const string source = """
			class C
			{
				int[] numbers = new[]
				{
					1,
					// Skip two.
					2,
				};
			}
			""";

		const string fixedSource = """
			class C
			{
				int[] numbers = new[]
				{
					1,

					// Skip two.
					2,
				};
			}
			""";

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether,
			DiagnosticDescriptors.SeparateCommentedSibling
		);

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(source, rules, Scope(scope));

		Assert.HasCount(scope == "unknown" ? 2 : 1, result.Diagnostics, scope);

		Assert.HasCount(
			1,

			result.Diagnostics.Where(diagnostic =>
				diagnostic.Id == DiagnosticDescriptors.SeparateCommentedSibling.Id
			),

			scope
		);

		if (scope == "unknown")
		{
			Diagnostic warning = Assert.ContainsSingle(
				result.Diagnostics.Where(diagnostic =>
					diagnostic.Id == DiagnosticDescriptors.UseValidStanzaValue.Id
				)
			);

			Assert.Contains(
				"'stanza_commented_sibling_scope' set to 'unknown'",
				warning.GetMessage(CultureInfo.InvariantCulture)
			);
		}

		RoslynTestHarness.AssertFixedText(fixedSource, result, scope);

		AnalyzerRunResult all = await RoslynTestHarness.RunFixAllAsync(source, rules, Scope(scope));

		RoslynTestHarness.AssertFixedText(fixedSource, all, scope);
	}

	// C# documents only declarations, so a documentation comment on a list element is a plain comment, and this rule's under `all`.
	[TestMethod]
	[DynamicData(
		nameof(SeparateDocumentedSiblingTests.DocumentedListElements),
		typeof(SeparateDocumentedSiblingTests),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task ThisRuleSeparatesADocumentationCommentInAListWhereTheTightRuleIsOn(
		string name,
		DiagnosticDescriptor tight,
		string source,
		string fixedSource
	)
	{
		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			tight,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling
		);

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(source, rules, Scope("all"));

		Assert.HasCount(1, result.Diagnostics, name);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateCommentedSibling.Id,
			result.Diagnostics[0].Id,
			name
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result, name);

		AnalyzerRunResult quiet = await RoslynTestHarness.RunAllAsync(
			fixedSource,
			rules,
			Scope("all")
		);

		Assert.IsEmpty(quiet.Diagnostics, name);
	}

	// Under `blocks` this rule leaves the list, so the tight rule removes the blank line above a documentation comment there.
	[TestMethod]
	[DynamicData(
		nameof(SeparateDocumentedSiblingTests.DocumentedListElements),
		typeof(SeparateDocumentedSiblingTests),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task UnderBlocksTheTightRuleRemovesTheBlankLineAboveADocumentationCommentInAList(
		string name,
		DiagnosticDescriptor tight,
		string fixedSource,
		string source
	)
	{
		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			tight,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling
		);

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,
			rules,
			Scope("blocks")
		);

		Assert.HasCount(1, result.Diagnostics, name);
		Assert.AreEqual(tight.Id, result.Diagnostics[0].Id, name);

		RoslynTestHarness.AssertFixedText(fixedSource, result, name);

		AnalyzerRunResult quiet = await RoslynTestHarness.RunAllAsync(
			fixedSource,
			rules,
			Scope("blocks")
		);

		Assert.IsEmpty(quiet.Diagnostics, name);
	}

	// Each row is a list whose multi-line element stands above a documentation comment with a blank line below it.
	public static IEnumerable<object[]> ListElementsBelowADetachedDocumentationComment { get; } =
	[
		[
			"an initializer member",
			DiagnosticDescriptors.SeparateMultiLineInitializerMembers,

			"""
				class C
				{
					int First { get; set; }
					int Second { get; set; }

					C Make()
					{
						return new C
						{
							First = Max(
								1,
								2
							),
							/// <summary>The second value.</summary>

							Second = 2,
						};
					}

					static int Max(int first, int second) => first;
				}
				""",
		],

		[
			"a collection element",
			DiagnosticDescriptors.SeparateMultiLineCollectionElements,

			"""
				class C
				{
					static int[] numbers =
					[
						Max(
							1,
							2
						),
						/// <summary>Skip two.</summary>

						2,
					];

					static int Max(int first, int second) => first;
				}
				""",
		],

		[
			"an argument",
			DiagnosticDescriptors.SeparateMultiLineArguments,

			"""
				class C
				{
					void M()
					{
						Add(
							Max(
								1,
								2
							),
							/// <summary>The second value.</summary>

							2
						);
					}

					void Add(int first, int second) { }

					static int Max(int first, int second) => first;
				}
				""",
		],

		[
			"a switch expression arm",
			DiagnosticDescriptors.SeparateMultiLineSwitchExpressionArms,

			"""
				class C
				{
					int Map(int value)
					{
						return value switch
						{
							0 => Max(
								1,
								2
							),
							/// <summary>The rest.</summary>

							_ => 3,
						};
					}

					static int Max(int first, int second) => first;
				}
				""",
		],
	];

	// C# documents only declarations, so a documentation comment in a list is a plain one,
	// and the blank line below it parts it from the element as it parts a `//`, which leaves the gap separated.
	[TestMethod]
	[DynamicData(
		nameof(ListElementsBelowADetachedDocumentationComment),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task ADocumentationCommentInAListReachesNoFurtherThanALineCommentAcrossABlankLine(
		string name,
		DiagnosticDescriptor separating,
		string source
	)
	{
		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			separating,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling
		);

		string plain = source.Replace("/// ", "// ", StringComparison.Ordinal);

		AnalyzerRunResult plainResult = await RoslynTestHarness.RunAllAsync(
			plain,
			rules,
			Scope("all")
		);

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(source, rules, Scope("all"));

		Assert.IsEmpty(plainResult.Diagnostics, name);
		Assert.IsEmpty(result.Diagnostics, name);
	}

	[TestMethod]
	public async Task TheTightRuleLeavesTheBlankLineAboveACommentedListElementToThisRule()
	{
		const string source = """
			class C
			{
				int[] numbers = new[]
				{
					1,

					// Skip two.
					2,

					3,
				};
			}
			""";

		const string fixedSource = """
			class C
			{
				int[] numbers = new[]
				{
					1,

					// Skip two.
					2,
					3,
				};
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether,
				DiagnosticDescriptors.SeparateCommentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task UnderBlocksTheTightRuleRemovesTheBlankLineAboveACommentedListElement()
	{
		const string source = """
			class C
			{
				int[] numbers = new[]
				{
					1,

					// Skip two.
					2,
				};
			}
			""";

		const string fixedSource = """
			class C
			{
				int[] numbers = new[]
				{
					1,
					// Skip two.
					2,
				};
			}
			""";

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether,
			DiagnosticDescriptors.SeparateCommentedSibling
		);

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,
			rules,
			Scope("blocks")
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);

		AnalyzerRunResult all = await RoslynTestHarness.RunFixAllAsync(
			source,
			rules,
			Scope("blocks")
		);

		RoslynTestHarness.AssertFixedText(fixedSource, all);
	}

	[TestMethod]
	public async Task UnderBlocksThisRuleLeavesAListAloneWhereTheTightRuleIsOff()
	{
		const string source = """
			class C
			{
				int[] numbers = new[]
				{
					1,
					// Skip two.
					2,
				};
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.WithOneOff(
				on: [DiagnosticDescriptors.SeparateCommentedSibling],
				off: DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether
			),

			Scope("blocks")
		);

		Assert.IsEmpty(result.Diagnostics);
		RoslynTestHarness.AssertFixedText(source, result);
	}

	[TestMethod]
	public async Task UnderBlocksThisRuleStillSeparatesACommentedStatement()
	{
		const string source = """
			class C
			{
				void M()
				{
					Prepare();
					Wait();
					// Run the step.
					Run();
				}

				void Prepare() { }

				void Wait() { }

				void Run() { }
			}
			""";

		const string fixedSource = """
			class C
			{
				void M()
				{
					Prepare();
					Wait();

					// Run the step.
					Run();
				}

				void Prepare() { }

				void Wait() { }

				void Run() { }
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateCommentedSibling),
			Scope("blocks")
		);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task APragmaOverTheTightRuleLeavesTheListGapToThisRule()
	{
		string source = $$"""
			class C
			{
				int[] numbers = new[]
				{
			#pragma warning disable {{DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether.Id}}
					1,
					// Skip two.
					2,
			#pragma warning restore {{DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether.Id}}
				};
			}
			""";

		string fixedSource = $$"""
			class C
			{
				int[] numbers = new[]
				{
			#pragma warning disable {{DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether.Id}}
					1,

					// Skip two.
					2,
			#pragma warning restore {{DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether.Id}}
				};
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether,
				DiagnosticDescriptors.SeparateCommentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateCommentedSibling.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// Under `blocks` the rule judges no list, so a pragma over the tight rule leaves the gap to neither rule.
	[TestMethod]
	public async Task UnderBlocksAPragmaOverTheTightRuleLeavesTheListAsWritten()
	{
		string source = $$"""
			class C
			{
				int[] numbers = new[]
				{
			#pragma warning disable {{DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether.Id}}
					1,
					// Skip two.
					2,

					// Skip three.
					3,
			#pragma warning restore {{DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether.Id}}
				};
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether,
				DiagnosticDescriptors.SeparateCommentedSibling
			),

			Scope("blocks")
		);

		Assert.IsEmpty(result.Diagnostics);
		RoslynTestHarness.AssertFixedText(source, result);
	}

	[TestMethod]
	public async Task ATightRuleOfAnotherListLeavesTheListAloneToThisRule()
	{
		const string source = """
			class C
			{
				int[] numbers = new[]
				{
					1,
					// Skip two.
					2,
				};
			}
			""";

		const string fixedSource = """
			class C
			{
				int[] numbers = new[]
				{
					1,

					// Skip two.
					2,
				};
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.WithOneOff(
				on:
				[
					DiagnosticDescriptors.KeepSingleLineArgumentsTogether,
					DiagnosticDescriptors.SeparateCommentedSibling,
				],

				off: DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether
			)
		);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// The two-unit rule keeps a gap that holds a comment, so the blank line this rule writes there stays under either scope.
	[TestMethod]
	[DataRow("all")]
	[DataRow("blocks")]
	public async Task ThisRuleSeparatesTheCommentOfAContainerOfTwoUnitsWhereTheTwoUnitRuleIsOn(
		string scope
	)
	{
		const string source = """
			class C
			{
				void M()
				{
					Prepare();
					// Run the step.
					Run();
				}

				void Prepare() { }

				void Run() { }
			}
			""";

		const string fixedSource = """
			class C
			{
				void M()
				{
					Prepare();

					// Run the step.
					Run();
				}

				void Prepare() { }

				void Run() { }
			}
			""";

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
			DiagnosticDescriptors.SeparateCommentedSibling
		);

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(source, rules, Scope(scope));

		Assert.HasCount(1, result.Diagnostics, scope);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateCommentedSibling.Id,
			result.Diagnostics[0].Id,
			scope
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result, scope);

		AnalyzerRunResult all = await RoslynTestHarness.RunFixAllAsync(source, rules, Scope(scope));

		RoslynTestHarness.AssertFixedText(fixedSource, all, scope);
	}

	[TestMethod]
	public async Task TheTwoUnitRuleLeavesAContainerOfThreeUnitsToThisRule()
	{
		const string source = """
			class C
			{
				void M()
				{
					Prepare();
					Wait();
					// Run the step.
					Run();
				}

				void Prepare() { }

				void Wait() { }

				void Run() { }
			}
			""";

		const string fixedSource = """
			class C
			{
				void M()
				{
					Prepare();
					Wait();

					// Run the step.
					Run();
				}

				void Prepare() { }

				void Wait() { }

				void Run() { }
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.KeepTwoUnitsOfContainerTogether,
				DiagnosticDescriptors.SeparateCommentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateCommentedSibling.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// A documentation comment there is this rule's too, so a pragma over this rule hands its gap back as well.
	[TestMethod]
	[DataRow("// Skip two.")]
	[DataRow("/// <summary>Skip two.</summary>")]
	public async Task APragmaOverThisRuleHandsTheListGapBackToTheTightRule(string comment)
	{
		string source = $$"""
			class C
			{
				int[] numbers = new[]
				{
			#pragma warning disable {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
					1,

					{{comment}}
					2,
			#pragma warning restore {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
				};
			}
			""";

		string fixedSource = $$"""
			class C
			{
				int[] numbers = new[]
				{
			#pragma warning disable {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
					1,
					{{comment}}
					2,
			#pragma warning restore {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
				};
			}
			""";

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether,
			DiagnosticDescriptors.SeparateCommentedSibling,
			DiagnosticDescriptors.SeparateDocumentedSibling
		);

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(source, rules);

		Assert.HasCount(1, result.Diagnostics, comment);

		Assert.AreEqual(
			DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether.Id,
			result.Diagnostics[0].Id,
			comment
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result, comment);

		AnalyzerRunResult all = await RoslynTestHarness.RunFixAllAsync(source, rules);

		RoslynTestHarness.AssertFixedText(fixedSource, all, comment);
	}

	[TestMethod]
	public async Task APragmaOverThisRuleHandsTheReportBackToAGroupingRule()
	{
		string source = $$"""
			class C
			{
				void M()
				{
			#pragma warning disable {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
					int first = 1;
					int second = 2;
					// Run the step.
					Run();
			#pragma warning restore {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
				}

				void Run() { }
			}
			""";

		string fixedSource = $$"""
			class C
			{
				void M()
				{
			#pragma warning disable {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
					int first = 1;
					int second = 2;

					// Run the step.
					Run();
			#pragma warning restore {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
				}

				void Run() { }
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.SeparateDeclarationRuns,
				DiagnosticDescriptors.SeparateCommentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);
		Assert.AreEqual(DiagnosticDescriptors.SeparateDeclarationRuns.Id, result.Diagnostics[0].Id);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// Where the pragma silences this rule, the comment ends no run, so the declarations on both sides of it form one.
	[TestMethod]
	public async Task APragmaOverThisRuleLeavesTheRunOfAGroupingRuleAcrossTheComment()
	{
		string source = $$"""
			class C
			{
				void M()
				{
			#pragma warning disable {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
					int first = 1;
					// Note.
					int second = 2;
					Build(1);
			#pragma warning restore {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
				}

				int Build(int value) => value;
			}
			""";

		string fixedSource = $$"""
			class C
			{
				void M()
				{
			#pragma warning disable {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
					int first = 1;
					// Note.
					int second = 2;

					Build(1);
			#pragma warning restore {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
				}

				int Build(int value) => value;
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.SeparateDeclarationRuns,
				DiagnosticDescriptors.SeparateCommentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);
		Assert.AreEqual(DiagnosticDescriptors.SeparateDeclarationRuns.Id, result.Diagnostics[0].Id);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// Each row is an import rule that asks for the blank line above a commented sibling, under a pragma over this rule.
	public static IEnumerable<object[]> PragmaImportRules { get; } =
	[
		[
			DiagnosticDescriptors.SeparateImportSection,

			$$"""
				#pragma warning disable {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
				using System;
				// Say hello.
				Helpers.DoThing();
				#pragma warning restore {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
				""",

			$$"""
				#pragma warning disable {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
				using System;

				// Say hello.
				Helpers.DoThing();
				#pragma warning restore {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
				""",
		],

		[
			DiagnosticDescriptors.SeparateImportGroups,

			$$"""
				#pragma warning disable {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
				using System;
				// The static imports.
				using static System.Math;
				#pragma warning restore {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}

				class C { }
				""",

			$$"""
				#pragma warning disable {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
				using System;

				// The static imports.
				using static System.Math;
				#pragma warning restore {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}

				class C { }
				""",
		],
	];

	[TestMethod]
	[DynamicData(
		nameof(PragmaImportRules),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task APragmaOverThisRuleHandsTheReportBackToAnImportRule(
		DiagnosticDescriptor importRule,
		string source,
		string fixedSource
	)
	{
		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,
			TestRuleSets.Only(importRule, DiagnosticDescriptors.SeparateCommentedSibling)
		);

		Assert.HasCount(1, result.Diagnostics, importRule.Id);
		Assert.AreEqual(importRule.Id, result.Diagnostics[0].Id);

		RoslynTestHarness.AssertFixedText(fixedSource, result, importRule.Id);
	}

	// A build that writes no documentation file parses a documentation comment as a plain one, and it is still no business of this rule.
	[TestMethod]
	[DataRow(DocumentationMode.Parse)]
	[DataRow(DocumentationMode.None)]
	public async Task ADocumentationCommentIsLeftToTheDocumentedSiblingRuleWhetherOrNotTheBuildParsesIt(
		DocumentationMode mode
	)
	{
		using IDisposable parse = RoslynTestHarness.AtDocumentationMode(mode);

		const string source = """
			class C
			{
				int first;
				/// <summary>The second field.</summary>
				int second;
			}
			""";

		AnalyzerRunResult result = await RunAsync(source);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task OnlyTheDocumentedSiblingRuleReportsTheGapAboveADocumentationComment()
	{
		const string source = """
			class C
			{
				int first;
				// The second field.
				int second;
				/// <summary>The third field.</summary>
				int third;
			}
			""";

		const string fixedSource = """
			class C
			{
				int first;

				// The second field.
				int second;

				/// <summary>The third field.</summary>
				int third;
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.SeparateCommentedSibling,
				DiagnosticDescriptors.SeparateDocumentedSibling
			)
		);

		Assert.HasCount(2, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateCommentedSibling.Id,
			result.Diagnostics[0].Id
		);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateDocumentedSibling.Id,
			result.Diagnostics[1].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	private static Task<AnalyzerRunResult> RunAsync(string source)
	{
		return RoslynTestHarness.RunAsync<SeparateCommentedSiblingAnalyzer>(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateCommentedSibling)
		);
	}

	private static Dictionary<string, string> Scope(string value) =>
		new(StringComparer.Ordinal) { ["stanza_commented_sibling_scope"] = value };
}
