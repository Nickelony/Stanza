using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Analyzers.BlankLines;
using Nickelony.Stanza.Analyzers.Documentation;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Analyzers.Tests.BlankLines;

[TestClass]
public sealed class KeepAttributeWithDeclarationTests
{
	// Two attributes that fit every target, so a fixture compiles whatever it puts them on.
	private const string Prelude =
		"[System.AttributeUsage(System.AttributeTargets.All)]\ninternal sealed class MarkAttribute : System.Attribute { }\n\n"
		+ "[System.AttributeUsage(System.AttributeTargets.All)]\ninternal sealed class TagAttribute : System.Attribute { }\n\n";

	private static IReadOnlyDictionary<string, ReportDiagnostic> GapRuleOnly { get; } =
		TestRuleSets.Only(DiagnosticDescriptors.KeepAttributeWithDeclaration);

	public static IEnumerable<object[]> Gaps { get; } =
	[
		[
			"a type",

			"""
				[Mark]

				internal sealed class Sample { }
				""",

			"""
				[Mark]
				internal sealed class Sample { }
				""",
		],

		[
			"a member",

			"""
				internal sealed class Sample
				{
					[Mark]

					private int _value;
				}
				""",

			"""
				internal sealed class Sample
				{
					[Mark]
					private int _value;
				}
				""",
		],

		[
			"two lists and the declaration",

			"""
				internal sealed class Sample
				{
					[Mark]

					[Tag]

					internal int Bind() => 1;
				}
				""",

			"""
				internal sealed class Sample
				{
					[Mark]
					[Tag]
					internal int Bind() => 1;
				}
				""",
		],

		[
			"lists with no declaration gap",

			"""
				internal sealed class Sample
				{
					[Mark]

					[Tag]
					internal int Bind() => 1;
				}
				""",

			"""
				internal sealed class Sample
				{
					[Mark]
					[Tag]
					internal int Bind() => 1;
				}
				""",
		],

		[
			"the lines of a gap that hold spaces",
			"internal sealed class Sample\n{\n\t[Mark]\n    \n\t\n\tprivate int _value;\n}",
			"internal sealed class Sample\n{\n\t[Mark]\n\tprivate int _value;\n}",
		],

		[
			"a list with a trailing comment",

			"""
				internal sealed class Sample
				{
					[Mark] // Tracks the value.

					private int _value;
				}
				""",

			"""
				internal sealed class Sample
				{
					[Mark] // Tracks the value.
					private int _value;
				}
				""",
		],

		[
			"a list with a target",

			"""
				internal sealed class Sample
				{
					[return: Mark]

					internal int Bind() => 1;
				}
				""",

			"""
				internal sealed class Sample
				{
					[return: Mark]
					internal int Bind() => 1;
				}
				""",
		],

		[
			"a property and its accessors",

			"""
				internal sealed class Sample
				{
					[Mark]

					public int Value
					{
						[Tag]

						get;

						[Mark]

						set;
					}
				}
				""",

			"""
				internal sealed class Sample
				{
					[Mark]
					public int Value
					{
						[Tag]
						get;

						[Mark]
						set;
					}
				}
				""",
		],

		[
			"an enum member",

			"""
				internal enum Level
				{
					[Mark]

					Low,

					[Tag]

					High,
				}
				""",

			"""
				internal enum Level
				{
					[Mark]
					Low,

					[Tag]
					High,
				}
				""",
		],

		[
			"a delegate and an event",

			"""
				internal sealed class Sample
				{
					[Mark]

					internal delegate void Handler();

					[Tag]

					internal event Handler? Raised;
				}
				""",

			"""
				internal sealed class Sample
				{
					[Mark]
					internal delegate void Handler();

					[Tag]
					internal event Handler? Raised;
				}
				""",
		],

		[
			"a parameter",

			"""
				internal sealed class Sample
				{
					internal int Bind(
						[Mark]

						int first,
						[Tag]

						[Mark]

						int second
					) => first + second;
				}
				""",

			"""
				internal sealed class Sample
				{
					internal int Bind(
						[Mark]
						int first,
						[Tag]
						[Mark]
						int second
					) => first + second;
				}
				""",
		],

		[
			"a type parameter",

			"""
				internal sealed class Sample<
					[Mark]

					T
				> { }
				""",

			"""
				internal sealed class Sample<
					[Mark]
					T
				> { }
				""",
		],

		[
			"a local function",

			"""
				internal sealed class Sample
				{
					internal int Bind()
					{
						[Mark]

						int Local() => 1;

						return Local();
					}
				}
				""",

			"""
				internal sealed class Sample
				{
					internal int Bind()
					{
						[Mark]
						int Local() => 1;

						return Local();
					}
				}
				""",
		],

		[
			"a lambda",

			"""
				internal sealed class Sample
				{
					internal System.Func<int, int> Bind() =>
						[Mark]

						static (x) => x;
				}
				""",

			"""
				internal sealed class Sample
				{
					internal System.Func<int, int> Bind() =>
						[Mark]
						static (x) => x;
				}
				""",
		],

		[
			"a record",

			"""
				[Mark]

				internal sealed record Coordinate(int X);
				""",

			"""
				[Mark]
				internal sealed record Coordinate(int X);
				""",
		],
	];

	public static IEnumerable<object[]> LeftAlone { get; } =
	[
		[
			"no blank line",

			"""
				[Mark]
				[Tag]
				internal sealed class Sample { }
				""",
		],

		[
			"lists on one line",

			"""
				[Mark, Tag]
				internal sealed class Sample { }
				""",
		],

		[
			"a line comment in the gap",

			"""
				[Mark]

				// The sample type.
				internal sealed class Sample { }
				""",
		],

		[
			"a line comment between the lists",

			"""
				[Mark]
				// The tag.

				[Tag]
				internal sealed class Sample { }
				""",
		],

		[
			"a comment and a blank line below it",

			"""
				[Mark]
				// The sample type.

				internal sealed class Sample { }
				""",
		],

		[
			"a block comment in the gap",

			"""
				[Mark]

				/* The sample type. */
				internal sealed class Sample { }
				""",
		],

		[
			"a documentation comment after the list",

			"""
				[Mark]

				/// <summary>The sample type.</summary>
				internal sealed class Sample { }
				""",
		],

		[
			"a directive in the gap",

			"""
				[Mark]

				#if DEBUG
				[Tag]
				#endif

				internal sealed class Sample { }
				""",
		],

		[
			"a pragma in the gap",

			"""
				[Mark]

				#pragma warning disable CS0169
				internal sealed class Sample { }
				""",
		],

		[
			"a region in the gap",

			"""
				internal sealed class Sample
				{
					[Mark]

					#region Fields
					private int _value;
					#endregion
				}
				""",
		],

		[
			"lists on the line of their declaration",

			"""
				[Mark] internal sealed class Sample
				{
					[Mark] internal int Bind() => 1;

					[Mark] [Tag] internal int Next() => 2;

					internal int Sum([Mark] int first, [Tag] int second) => first + second;
				}
				""",
		],
	];

	[TestMethod]
	[DynamicData(
		nameof(Gaps),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task TheBlankLinesAreRemoved(string name, string source, string fixedSource)
	{
		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<KeepAttributeWithDeclarationAnalyzer>(
				Prelude + source,
				GapRuleOnly
			);

		Assert.IsNotEmpty(result.Diagnostics, name);
		RoslynTestHarness.AssertFixedText(Prelude + fixedSource, result, name);
	}

	[TestMethod]
	[DynamicData(
		nameof(LeftAlone),
		DynamicDataDisplayName = nameof(RowNames.GetRowName),
		DynamicDataDisplayNameDeclaringType = typeof(RowNames)
	)]
	public async Task TheGapIsLeftAsWritten(string name, string source)
	{
		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<KeepAttributeWithDeclarationAnalyzer>(
				Prelude + source,
				GapRuleOnly
			);

		Assert.IsEmpty(result.Diagnostics, name);
		RoslynTestHarness.AssertFixedText(Prelude + source, result, name);
	}

	[TestMethod]
	public async Task AnAssemblyAttributeIsNoAttributeOfADeclaration()
	{
		const string source = """
			[assembly: System.CLSCompliant(true)]

			[assembly: System.Reflection.AssemblyTitle("Sample")]

			internal sealed class Sample { }
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<KeepAttributeWithDeclarationAnalyzer>(
				source,
				GapRuleOnly
			);

		Assert.IsEmpty(result.Diagnostics);
		RoslynTestHarness.AssertFixedText(source, result);
	}

	// A list with no declaration below it does not compile, but an editor runs the rule while the code is being written.
	[TestMethod]
	[DataRow("a member", "class Sample\n{\n\tprivate int _value;\n\n\t[Mark]\n\n}\n")]
	[DataRow("an enum member", "enum Sample\n{\n\tA,\n\n\t[Mark]\n\n}\n")]
	[DataRow(
		"an accessor",
		"class Sample\n{\n\tint P\n\t{\n\t\tget => 1;\n\n\t\t[Mark]\n\n\t}\n}\n"
	)]
	[DataRow(
		"a statement",
		"class Sample\n{\n\tvoid M()\n\t{\n\t\tint x = 0;\n\n\t\t[Mark]\n\n\t}\n}\n"
	)]
	[DataRow("a parameter", "class Sample\n{\n\tvoid M([Mark]\n\n) { }\n}\n")]
	[DataRow("a type parameter", "class Sample<[Mark]\n\n> { }\n")]
	[DataRow(
		"a switch label",
		"class Sample\n{\n\tvoid M(int i)\n\t{\n\t\tswitch (i)\n\t\t{\n\t\t\tcase 1:\n\t\t\t\t[Mark]\n\n\t\t\tcase 2:\n\t\t\t\tbreak;\n\t\t}\n\t}\n}\n"
	)]
	[DataRow(
		"an else",
		"class Sample\n{\n\tvoid M(bool b)\n\t{\n\t\tif (b)\n\t\t\t[Mark]\n\n\t\telse { }\n\t}\n}\n"
	)]
	[DataRow(
		"a catch",
		"class Sample\n{\n\tvoid M()\n\t{\n\t\ttry { }\n\t\t[Mark]\n\n\t\tcatch { }\n\t}\n}\n"
	)]
	[DataRow(
		"a default label",
		"class Sample\n{\n\tvoid M(int i)\n\t{\n\t\tswitch (i)\n\t\t{\n\t\t\tcase 1:\n\t\t\t\t[Mark]\n\n\t\t\tdefault:\n\t\t\t\tbreak;\n\t\t}\n\t}\n}\n"
	)]
	[DataRow(
		"an empty statement",
		"class Sample\n{\n\tvoid M()\n\t{\n\t\t[Mark]\n\n\t\t;\n\t}\n}\n"
	)]
	public async Task AListWithNoDeclarationYetIsLeftAlone(string name, string source)
	{
		ImmutableArray<Diagnostic> diagnostics = await RoslynTestHarness.RunWithoutCompilingAsync(
			source,
			GapRuleOnly
		);

		Assert.IsEmpty(
			diagnostics.Where(static diagnostic =>
				diagnostic.Id == DiagnosticDescriptors.KeepAttributeWithDeclaration.Id
			),

			name
		);
	}

	[TestMethod]
	public async Task EachBlankLineIsReportedOnTheListAboveIt()
	{
		const string source = """
			internal sealed class Sample
			{
				[System.Obsolete]

				[System.Diagnostics.Conditional("DEBUG")]

				internal void Bind() { }
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.ReportAsync<KeepAttributeWithDeclarationAnalyzer>(
				source,
				GapRuleOnly
			);

		Assert.HasCount(2, result.Diagnostics);
		Assert.AreEqual(2, result.Diagnostics[0].Location.GetLineSpan().StartLinePosition.Line);
		Assert.AreEqual(4, result.Diagnostics[1].Location.GetLineSpan().StartLinePosition.Line);
	}

	[TestMethod]
	public async Task AFixAllPassRemovesEveryGap()
	{
		const string source = """
			internal sealed class Sample
			{
				[System.Obsolete]

				internal void Bind() { }

				[System.Obsolete]

				[System.Diagnostics.Conditional("DEBUG")]

				internal void Read() { }
			}
			""";

		const string fixedSource = """
			internal sealed class Sample
			{
				[System.Obsolete]
				internal void Bind() { }

				[System.Obsolete]
				[System.Diagnostics.Conditional("DEBUG")]
				internal void Read() { }
			}
			""";

		AnalyzerRunResult result =
			await RoslynTestHarness.RunAsync<KeepAttributeWithDeclarationAnalyzer>(
				source,
				GapRuleOnly
			);

		RoslynTestHarness.AssertFixedText(fixedSource, result);

		await RoslynTestHarness.AssertFixAllPerIdSettlesAsync(
			fixedSource,
			source,

			new RunOptions([new KeepAttributeWithDeclarationAnalyzer()])
			{
				DiagnosticOptions = GapRuleOnly,
			}
		);
	}

	[TestMethod]
	public async Task TheDocumentationCommentRuleOwnsTheGapAboveTheFirstList()
	{
		const string source = """
			internal sealed class Sample
			{
				/// <summary>Binds the value.</summary>

				[System.Obsolete]

				[System.Diagnostics.Conditional("DEBUG")]

				internal void Bind() { }
			}
			""";

		const string fixedSource = """
			internal sealed class Sample
			{
				/// <summary>Binds the value.</summary>
				[System.Obsolete]
				[System.Diagnostics.Conditional("DEBUG")]
				internal void Bind() { }
			}
			""";

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			DiagnosticDescriptors.KeepAttributeWithDeclaration,
			DiagnosticDescriptors.KeepDocumentationCommentWithDeclaration
		);

		AnalyzerRunResult reported = await RoslynTestHarness.ReportAsync(
			source,

			new RunOptions([
				new KeepAttributeWithDeclarationAnalyzer(),
				new KeepDocumentationCommentWithDeclarationAnalyzer(),
			])
			{
				DiagnosticOptions = rules,
			}
		);

		Assert.AreEqual(
			1,

			reported.Diagnostics.Count(diagnostic =>
				diagnostic.Id == DiagnosticDescriptors.KeepDocumentationCommentWithDeclaration.Id
			)
		);

		Assert.AreEqual(
			2,

			reported.Diagnostics.Count(diagnostic =>
				diagnostic.Id == DiagnosticDescriptors.KeepAttributeWithDeclaration.Id
			)
		);

		foreach (bool bottom in new[] { false, true })
		{
			AnalyzerRunResult result = await RoslynTestHarness.RunIterativelyAsync(
				source,

				new RunOptions([
					new KeepAttributeWithDeclarationAnalyzer(),
					new KeepDocumentationCommentWithDeclarationAnalyzer(),
				])
				{
					DiagnosticOptions = rules,
					FixesBottomFirst = bottom,
				}
			);

			RoslynTestHarness.AssertFixedText(fixedSource, result);
		}

		await RoslynTestHarness.AssertFixAllPerIdSettlesAsync(
			fixedSource,
			source,

			new RunOptions([
				new KeepAttributeWithDeclarationAnalyzer(),
				new KeepDocumentationCommentWithDeclarationAnalyzer(),
			])
			{
				DiagnosticOptions = rules,
			}
		);
	}

	[TestMethod]
	public async Task TheFileHeaderRuleOwnsTheGapAboveAnAssemblyAttribute()
	{
		const string source = """
			// Copyright (c) Acme.
			[assembly: System.CLSCompliant(true)]

			[assembly: System.Reflection.AssemblyTitle("Sample")]

			internal sealed class Sample { }
			""";

		const string fixedSource = """
			// Copyright (c) Acme.

			[assembly: System.CLSCompliant(true)]

			[assembly: System.Reflection.AssemblyTitle("Sample")]

			internal sealed class Sample { }
			""";

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			DiagnosticDescriptors.KeepAttributeWithDeclaration,
			DiagnosticDescriptors.SeparateFileHeader
		);

		foreach (bool bottom in new[] { false, true })
		{
			AnalyzerRunResult result = await RoslynTestHarness.RunIterativelyAsync(
				source,

				new RunOptions([
					new KeepAttributeWithDeclarationAnalyzer(),
					new SeparateFileHeaderAnalyzer(),
				])
				{
					DiagnosticOptions = rules,
					FixesBottomFirst = bottom,
				}
			);

			RoslynTestHarness.AssertFixedText(fixedSource, result);
		}
	}

	[TestMethod]
	public async Task TheFileHeaderRuleAndTheAttributeRuleAgreeAboveAType()
	{
		const string source = """
			// Copyright (c) Acme.

			[System.Obsolete]

			internal sealed class Sample { }
			""";

		const string fixedSource = """
			// Copyright (c) Acme.

			[System.Obsolete]
			internal sealed class Sample { }
			""";

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			DiagnosticDescriptors.KeepAttributeWithDeclaration,
			DiagnosticDescriptors.SeparateFileHeader
		);

		AnalyzerRunResult result = await RoslynTestHarness.RunIterativelyAsync(
			source,

			new RunOptions([
				new KeepAttributeWithDeclarationAnalyzer(),
				new SeparateFileHeaderAnalyzer(),
			])
			{
				DiagnosticOptions = rules,
			}
		);

		RoslynTestHarness.AssertFixedText(fixedSource, result);
	}

	[TestMethod]
	public async Task EveryAnalyzerAgreesOnTheGapInEitherFixOrder()
	{
		const string source = """
			internal sealed class Sample
			{
				private int _first;

				/// <summary>Binds the value.</summary>

				[System.Obsolete]

				[System.Diagnostics.Conditional("DEBUG")]

				internal void Bind() { }

				private int _second;
			}
			""";

		const string fixedSource = """
			internal sealed class Sample
			{
				private int _first;

				/// <summary>Binds the value.</summary>
				[System.Obsolete]
				[System.Diagnostics.Conditional("DEBUG")]
				internal void Bind() { }

				private int _second;
			}
			""";

		IReadOnlyDictionary<string, ReportDiagnostic> rules = TestRuleSets.Only(
			DiagnosticDescriptors.KeepAttributeWithDeclaration,
			DiagnosticDescriptors.KeepDocumentationCommentWithDeclaration
		);

		foreach (bool bottom in new[] { false, true })
		{
			AnalyzerRunResult result = await RoslynTestHarness.RunIterativelyAsync(
				source,

				new RunOptions(RoslynTestHarness.AllAnalyzers)
				{
					DiagnosticOptions = rules,
					FixesBottomFirst = bottom,
				}
			);

			RoslynTestHarness.AssertFixedText(fixedSource, result);
		}
	}
}
