using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.BlankLines;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.BlankLines;

[TestClass]
public sealed class SeparateDocumentedSiblingTests
{
	// Each row is one kind of unit, with a documentation comment directly above its second unit.
	public static IEnumerable<object[]> Containers { get; } =
	[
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
			"a documentation comment of several lines",

			"""
				class C
				{
					int first;
					/// <summary>
					/// The second field.
					/// </summary>
					int second;
				}
				""",

			"""
				class C
				{
					int first;

					/// <summary>
					/// The second field.
					/// </summary>
					int second;
				}
				""",
		],

		[
			"a method of one line",

			"""
				class C
				{
					public void First() { }
					/// <summary>Runs the second step.</summary>
					public void Second() { }
				}
				""",

			"""
				class C
				{
					public void First() { }

					/// <summary>Runs the second step.</summary>
					public void Second() { }
				}
				""",
		],

		[
			"an enum member",

			"""
				enum E
				{
					First,
					/// <summary>The second member.</summary>
					Second,
				}
				""",

			"""
				enum E
				{
					First,

					/// <summary>The second member.</summary>
					Second,
				}
				""",
		],

		[
			"a namespace member",

			"""
				namespace N
				{
					class First { }
					/// <summary>The second class.</summary>
					class Second { }
				}
				""",

			"""
				namespace N
				{
					class First { }

					/// <summary>The second class.</summary>
					class Second { }
				}
				""",
		],

		[
			"a file member",

			"""
				class First { }
				/// <summary>The second class.</summary>
				class Second { }
				""",

			"""
				class First { }

				/// <summary>The second class.</summary>
				class Second { }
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
			"an attribute on the line of the member",

			"""
				class C
				{
					int first;
					/// <summary>The second field.</summary>
					[System.Obsolete] int second;
				}
				""",

			"""
				class C
				{
					int first;

					/// <summary>The second field.</summary>
					[System.Obsolete] int second;
				}
				""",
		],

		[
			"a member below a single-line member that has an attribute on its line",

			"""
				class C
				{
					[System.Obsolete] int first;
					/// <summary>The second field.</summary>
					int second;
				}
				""",

			"""
				class C
				{
					[System.Obsolete] int first;

					/// <summary>The second field.</summary>
					int second;
				}
				""",
		],

		[
			"a documentation comment with no tag",

			"""
				class C
				{
					int first;
					/// The second field.
					int second;
				}
				""",

			"""
				class C
				{
					int first;

					/// The second field.
					int second;
				}
				""",
		],

		// The compiler warns about a documentation comment on a local function, but ZA0905 keeps it with its function.
		[
			"a local function",

			"""
				class C
				{
					void M()
					{
						int first = 1;
						/// <summary>Doubles the value.</summary>
						int Twice(int value) => value * 2;
					}
				}
				""",

			"""
				class C
				{
					void M()
					{
						int first = 1;

						/// <summary>Doubles the value.</summary>
						int Twice(int value) => value * 2;
					}
				}
				""",
		],
	];

	// Each row is a unit that C# documents not, so a documentation comment above it is a plain comment, and ZA0016's.
	public static IEnumerable<object[]> UndocumentedUnits { get; } =
	[
		[
			"an import directive",

			"""
				using System;
				/// <summary>A comment above an import.</summary>
				using System.Text;
				""",

			"""
				using System;

				/// <summary>A comment above an import.</summary>
				using System.Text;
				""",
		],

		[
			"a statement",

			"""
				class C
				{
					void M()
					{
						int first = 1;
						/// <summary>A comment above a statement.</summary>
						Run();
					}

					void Run() { }
				}
				""",

			"""
				class C
				{
					void M()
					{
						int first = 1;

						/// <summary>A comment above a statement.</summary>
						Run();
					}

					void Run() { }
				}
				""",
		],
	];

	// Each row is a gap this rule leaves alone.
	public static IEnumerable<object[]> QuietGaps { get; } =
	[
		[
			"a blank line above the documentation comment",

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
			"a blank line between the documentation comment and the unit",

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
			"the first member of a body",

			"""
				class C
				{
					/// <summary>The first field.</summary>
					int first;
				}
				""",
		],

		[
			"the first member of a file",

			"""
				/// <summary>The first class.</summary>
				class First { }
				""",
		],

		[
			"a plain comment",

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
			"a delimited plain comment",

			"""
				class C
				{
					int first;
					/* The second field. */
					int second;
				}
				""",
		],

		[
			"a four-slash comment",

			"""
				class C
				{
					int first;
					//// The second field.
					int second;
				}
				""",
		],

		[
			"a documentation comment above an attribute on its own line",

			"""
				class C
				{
					int first;
					/// <summary>The second field.</summary>
					[System.Obsolete]
					int second;
				}
				""",
		],

		[
			"a documented member below an attributed one",

			"""
				class C
				{
					[System.Obsolete]
					int first;
					/// <summary>The second field.</summary>
					int second;
				}
				""",
		],

		[
			"a documented member of several lines",

			"""
				class C
				{
					int first;
					/// <summary>The method.</summary>
					void Second()
					{
						Run();
					}

					void Run() { }
				}
				""",
		],

		[
			"a documentation comment on the line of the unit",

			"""
				class C
				{
					int first;
					/** <summary>The second field.</summary> */ int second;
				}
				""",
		],

		[
			"a directive in the gap",

			"""
				class C
				{
					int first;
				#pragma warning disable CS0169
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
					int first;
					int second;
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
	public async Task ABlankLineGoesAboveTheDocumentationCommentOfASingleLineSibling(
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
	public async Task AGapThatIsNotAMissingBlankLineAboveADocumentationCommentIsLeftAlone(
		string name,
		string source
	)
	{
		AnalyzerRunResult result = await RunAsync(source);
		Assert.IsEmpty(result.Diagnostics, name);
	}

	// C# documents only declarations, so the position decides, not the tags of the comment.
	[TestMethod]
	[DynamicData(
		nameof(UndocumentedUnits),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task ThisRuleLeavesADocumentationCommentAboveAnUndocumentedUnitToZA0016(
		string name,
		string source,
		string fixedSource
	)
	{
		AnalyzerRunResult quiet = await RunAsync(source);

		Assert.IsEmpty(quiet.Diagnostics, name);

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.SeparateCommentedSibling,
				DiagnosticDescriptors.SeparateDocumentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics, name);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateCommentedSibling.Id,
			result.Diagnostics[0].Id,
			name
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result, name);
	}

	// A unit's node and its first token read alike, a top-level local function's global statement among them.
	[TestMethod]
	[DataRow("int Twice(int value) => value * 2;", true)]
	[DataRow("Run();", false)]
	[DataRow("class C { }", true)]
	[DataRow("using System;", false)]
	public void ANodeAndItsFirstTokenAreDocumentedAlike(string unit, bool documented)
	{
		SyntaxNode node = CSharpSyntaxTree.ParseText(unit).GetRoot().ChildNodes().First();

		Assert.AreEqual(documented, StanzaSyntax.IsDocumentable(node), unit);
		Assert.AreEqual(documented, StanzaSyntax.IsDocumentable(node.GetFirstToken()), unit);
	}

	[TestMethod]
	public async Task EachDocumentedSiblingOfARunIsReportedAndFixed()
	{
		const string source = """
			class C
			{
				int first;
				/// <summary>The second field.</summary>
				int second;
				/// <summary>The third field.</summary>
				int third;
				/// <summary>The fourth field.</summary>
				int fourth;
			}
			""";

		const string fixedSource = """
			class C
			{
				int first;

				/// <summary>The second field.</summary>
				int second;

				/// <summary>The third field.</summary>
				int third;

				/// <summary>The fourth field.</summary>
				int fourth;
			}
			""";

		AnalyzerRunResult result = await RunAsync(source);

		Assert.HasCount(3, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task ABlankLineIsWrittenWithTheLineEndingOfTheFile()
	{
		string source = """
			class C
			{
				int first;
				/// <summary>The second field.</summary>
				int second;
			}
			""".ReplaceLineEndings("\r\n");

		string fixedSource = """
			class C
			{
				int first;

				/// <summary>The second field.</summary>
				int second;
			}
			""".ReplaceLineEndings("\r\n");

		AnalyzerRunResult result = await RunAsync(source);

		Assert.HasCount(1, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task TheReportStandsOnTheFirstTokenOfTheDocumentedSibling()
	{
		const string source = """
			class C
			{
				int first;
				/// <summary>The second field.</summary>
				int second;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.ReportAsync<SeparateDocumentedSiblingAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.SeparateDocumentedSibling)
			);

		Assert.HasCount(1, result.Diagnostics);
		Assert.AreEqual(4, result.Diagnostics[0].Location.GetLineSpan().StartLinePosition.Line);

		Assert.AreEqual(
			"int first;",
			source.Substring(result.Diagnostics[0].AdditionalLocations[0].SourceSpan.Start, 10)
		);
	}

	// A build that writes no documentation file parses a documentation comment as a plain one, and it counts as one all the same.
	[TestMethod]
	[DataRow(DocumentationMode.Parse)]
	[DataRow(DocumentationMode.None)]
	public async Task ADocumentationCommentCountsWhetherOrNotTheBuildParsesIt(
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
				/** <summary>The third field.</summary> */
				int third;
			}
			""";

		const string fixedSource = """
			class C
			{
				int first;

				/// <summary>The second field.</summary>
				int second;

				/** <summary>The third field.</summary> */
				int third;
			}
			""";

		AnalyzerRunResult result = await RunAsync(source);

		Assert.HasCount(2, result.Diagnostics);
		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// The comment decides the rule: a plain comment is ZA0016's, and a documentation comment is this rule's.
	[TestMethod]
	public async Task EachCommentRuleReportsOnlyItsOwnKindOfComment()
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

	// A run of comments that holds a documentation comment is one documentation comment, because it travels with its unit as one.
	[TestMethod]
	public async Task APlainCommentAboveADocumentationCommentBelongsToThisRule()
	{
		const string source = """
			class C
			{
				int first;
				// Remember this.
				/// <summary>The second field.</summary>
				int second;
			}
			""";

		const string fixedSource = """
			class C
			{
				int first;

				// Remember this.
				/// <summary>The second field.</summary>
				int second;
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.SeparateCommentedSibling,
				DiagnosticDescriptors.SeparateDocumentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateDocumentedSibling.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// The plain-comment rule has nothing to say about a documentation comment, whether this rule is on or off.
	[TestMethod]
	public async Task TheCommentedSiblingRuleLeavesADocumentationCommentToThisRule()
	{
		const string source = """
			class C
			{
				int first;
				/// <summary>The second field.</summary>
				int second;
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.WithOneOff(
				on: [DiagnosticDescriptors.SeparateCommentedSibling],
				off: DiagnosticDescriptors.SeparateDocumentedSibling
			)
		);

		Assert.IsEmpty(result.Diagnostics);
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
					/// <summary>Runs the step.</summary>
					void Run() { }
				}
			}
			""";

		const string fixedSource = """
			class C
			{
				void M()
				{
					int first = 1;
					int second = 2;

					/// <summary>Runs the step.</summary>
					void Run() { }
				}
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.SeparateDeclarationRuns,
				DiagnosticDescriptors.SeparateDocumentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateDocumentedSibling.Id,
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
					/// <summary>Runs the step.</summary>
					void Run() { }
				}
			}
			""";

		const string fixedSource = """
			class C
			{
				void M()
				{
					int first = 1;
					int second = 2;

					/// <summary>Runs the step.</summary>
					void Run() { }
				}
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.WithOneOff(
				on: [DiagnosticDescriptors.SeparateDeclarationRuns],
				off: DiagnosticDescriptors.SeparateDocumentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);
		Assert.AreEqual(DiagnosticDescriptors.SeparateDeclarationRuns.Id, result.Diagnostics[0].Id);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task TheMemberGroupRuleLeavesTheGapAboveADocumentedMemberToThisRule()
	{
		const string source = """
			class C
			{
				public void First() { }
				public void Second() { }
				/// <summary>The property.</summary>
				public int Third { get; set; }
			}
			""";

		const string fixedSource = """
			class C
			{
				public void First() { }
				public void Second() { }

				/// <summary>The property.</summary>
				public int Third { get; set; }
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.SeparateMemberGroups,
				DiagnosticDescriptors.SeparateDocumentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateDocumentedSibling.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// The documentation comment ends the run of the grouping rule, so no run reaches across it.
	[TestMethod]
	public async Task ADocumentationCommentEndsTheRunOfAGroupingRule()
	{
		const string source = """
			class C
			{
				int first;
				int second;

				/// <summary>The third field.</summary>
				int third;
				int fourth;
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.SeparateMemberGroups,
				DiagnosticDescriptors.SeparateDocumentedSibling
			)
		);

		Assert.IsEmpty(result.Diagnostics);
	}

	[TestMethod]
	public async Task AnImportRuleThatWantsTheSameBlankLineSettlesOnOne()
	{
		const string source = """
			using System;
			/// <summary>Says hello.</summary>
			void Hello() { }
			""";

		const string fixedSource = """
			using System;

			/// <summary>Says hello.</summary>
			void Hello() { }
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.SeparateImportSection,
				DiagnosticDescriptors.SeparateDocumentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateDocumentedSibling.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// The multi-line rule owns a gap beside a multi-line unit, so a documented method of several lines is its business.
	[TestMethod]
	public async Task TheMultiLineRuleOwnsTheGapAboveADocumentedMultiLineMember()
	{
		const string source = """
			class C
			{
				int first;
				/// <summary>The method.</summary>
				void Second()
				{
					Run();
				}

				void Run() { }
			}
			""";

		const string fixedSource = """
			class C
			{
				int first;

				/// <summary>The method.</summary>
				void Second()
				{
					Run();
				}

				void Run() { }
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.SeparateMultiLineConstructs,
				DiagnosticDescriptors.SeparateDocumentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateMultiLineConstructs.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// The attribute rule leaves a gap that holds a comment as written, so it never touches a line this rule judges.
	[TestMethod]
	public async Task TheAttributeRuleLeavesTheGapBelowTheCommentAlone()
	{
		const string source = """
			class C
			{
				int first;

				/// <summary>The second field.</summary>
				[System.Obsolete]

				int second;
			}
			""";

		const string fixedSource = """
			class C
			{
				int first;

				/// <summary>The second field.</summary>
				[System.Obsolete]
				int second;
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.KeepAttributeWithDeclaration,
				DiagnosticDescriptors.SeparateDocumentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.KeepAttributeWithDeclaration.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// The file header holds plain comments only, and no unit stands above the first one, so neither rule judges this file.
	[TestMethod]
	public async Task TheFileHeaderRuleAndThisRuleLeaveADocumentedFirstUnitAlone()
	{
		const string source = """
			/// <summary>The only class.</summary>
			class First { }
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.SeparateFileHeader,
				DiagnosticDescriptors.SeparateDocumentedSibling
			)
		);

		Assert.IsEmpty(result.Diagnostics);
	}

	// Each row is a delimited list whose second element a documentation comment leads, and the single-line tight rule of that list,
	// with the list tight and then with the blank line above the comment.
	// C# documents only declarations, so each comment is a plain one.
	public static IEnumerable<object[]> DocumentedListElements { get; } =
	[
		[
			"an initializer member",
			DiagnosticDescriptors.KeepSingleLineInitializerMembersTogether,

			"""
				class C
				{
					int First { get; set; }
					int Second { get; set; }

					C Make()
					{
						return new C
						{
							First = 1,
							/// <summary>The second value.</summary>
							Second = 2,
						};
					}
				}
				""",

			"""
				class C
				{
					int First { get; set; }
					int Second { get; set; }

					C Make()
					{
						return new C
						{
							First = 1,

							/// <summary>The second value.</summary>
							Second = 2,
						};
					}
				}
				""",
		],

		[
			"a collection element",
			DiagnosticDescriptors.KeepSingleLineCollectionElementsTogether,

			"""
				class C
				{
					int[] numbers =
					[
						1,
						/// <summary>Skip two.</summary>
						2,
					];
				}
				""",

			"""
				class C
				{
					int[] numbers =
					[
						1,

						/// <summary>Skip two.</summary>
						2,
					];
				}
				""",
		],

		[
			"an argument",
			DiagnosticDescriptors.KeepSingleLineArgumentsTogether,

			"""
				class C
				{
					void M()
					{
						Add(
							1,
							/// <summary>The second value.</summary>
							2
						);
					}

					void Add(int first, int second) { }
				}
				""",

			"""
				class C
				{
					void M()
					{
						Add(
							1,

							/// <summary>The second value.</summary>
							2
						);
					}

					void Add(int first, int second) { }
				}
				""",
		],

		[
			"a switch expression arm",
			DiagnosticDescriptors.KeepSingleLineSwitchExpressionArmsTogether,

			"""
				class C
				{
					int Map(int value)
					{
						return value switch
						{
							1 => 10,
							/// <summary>Anything else.</summary>
							_ => 0,
						};
					}
				}
				""",

			"""
				class C
				{
					int Map(int value)
					{
						return value switch
						{
							1 => 10,

							/// <summary>Anything else.</summary>
							_ => 0,
						};
					}
				}
				""",
		],
	];

	// A documentation comment on a list element is a plain comment, so the tight rule owns the gap above it beside this rule.
	[TestMethod]
	[DynamicData(
		nameof(DocumentedListElements),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task ThisRuleLeavesADocumentationCommentInAListToTheTightRule(
		string name,
		DiagnosticDescriptor tight,
		string fixedSource,
		string source
	)
	{
		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			tight,
			DiagnosticDescriptors.SeparateDocumentedSibling
		);

		AnalyzerRunResult quiet = await RoslynTestHarness.RunAllAsync(fixedSource, rules);

		Assert.IsEmpty(quiet.Diagnostics, name);

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(source, rules);

		Assert.HasCount(1, result.Diagnostics, name);
		Assert.AreEqual(tight.Id, result.Diagnostics[0].Id, name);

		RoslynTestHarness.AssertFixedText(fixedSource, result, name);
	}

	// The scope key is ZA0016's alone, so either value leaves this rule judging a declaration.
	[TestMethod]
	[DataRow("all")]
	[DataRow("blocks")]
	public async Task EitherScopeLeavesThisRuleSeparatingADocumentedMember(string scope)
	{
		const string source = """
			class C
			{
				int first;
				/// <summary>The second field.</summary>
				int second;
			}
			""";

		const string fixedSource = """
			class C
			{
				int first;

				/// <summary>The second field.</summary>
				int second;
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<SeparateDocumentedSiblingAnalyzer>(
				source,
				TestRuleSets.Only(DiagnosticDescriptors.SeparateDocumentedSibling),
				Scope(scope)
			);

		Assert.HasCount(1, result.Diagnostics, scope);
		RoslynTestHarness.AssertFixedText(fixedSource, result, scope);
	}

	// A pragma that silences this rule hands the gap back to the grouping rule, as it does for ZA0016.
	[TestMethod]
	public async Task APragmaOverThisRuleHandsTheReportBackToAGroupingRule()
	{
		string source = $$"""
			class C
			{
				void M()
				{
			#pragma warning disable {{DiagnosticDescriptors.SeparateDocumentedSibling.Id}}
					int first = 1;
					int second = 2;
					/// <summary>A comment above a statement.</summary>
					Run();
			#pragma warning restore {{DiagnosticDescriptors.SeparateDocumentedSibling.Id}}
				}

				void Run() { }
			}
			""";

		string fixedSource = $$"""
			class C
			{
				void M()
				{
			#pragma warning disable {{DiagnosticDescriptors.SeparateDocumentedSibling.Id}}
					int first = 1;
					int second = 2;

					/// <summary>A comment above a statement.</summary>
					Run();
			#pragma warning restore {{DiagnosticDescriptors.SeparateDocumentedSibling.Id}}
				}

				void Run() { }
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.SeparateDeclarationRuns,
				DiagnosticDescriptors.SeparateDocumentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);
		Assert.AreEqual(DiagnosticDescriptors.SeparateDeclarationRuns.Id, result.Diagnostics[0].Id);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	// A pragma over the plain-comment rule has no say over a documentation comment.
	[TestMethod]
	public async Task APragmaOverTheCommentedSiblingRuleLeavesADocumentationCommentToThisRule()
	{
		string source = $$"""
			class C
			{
			#pragma warning disable {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
				int first;
				/// <summary>The second field.</summary>
				int second;
			#pragma warning restore {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
			}
			""";

		string fixedSource = $$"""
			class C
			{
			#pragma warning disable {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
				int first;

				/// <summary>The second field.</summary>
				int second;
			#pragma warning restore {{DiagnosticDescriptors.SeparateCommentedSibling.Id}}
			}
			""";

		AnalyzerRunResult result = await RoslynTestHarness.RunAllAsync(
			source,

			TestRuleSets.Only(
				DiagnosticDescriptors.SeparateCommentedSibling,
				DiagnosticDescriptors.SeparateDocumentedSibling
			)
		);

		Assert.HasCount(1, result.Diagnostics);

		Assert.AreEqual(
			DiagnosticDescriptors.SeparateDocumentedSibling.Id,
			result.Diagnostics[0].Id
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	private static Task<AnalyzerRunResult> RunAsync(string source)
	{
		return RoslynTestHarness.RunAsync<SeparateDocumentedSiblingAnalyzer>(
			source,
			TestRuleSets.Only(DiagnosticDescriptors.SeparateDocumentedSibling)
		);
	}

	private static Dictionary<string, string> Scope(string value) =>
		new(StringComparer.Ordinal) { ["stanza_commented_sibling_scope"] = value };
}
